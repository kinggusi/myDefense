using System;
using System.Collections;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Fusion;
using MyDefense.Auth;
using MyDefense.Shared.Contracts;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MyDefense.Battle.Runtime
{
    // In-memory transfer only. Never store a JWT, trust a nickname, or forward a peer's credentials.
    internal sealed class AlphaBattleTicket
    {
        internal readonly string Map, Session, RequestId, Username;
        internal readonly long UserId;
        internal readonly bool Host;
        private readonly AuthAccountScope _account;
        internal bool IsCurrent => _account.IsCurrent(NetworkManager.Instance?.BaseUrl);

        private AlphaBattleTicket(AuthSession auth, string map, string session, bool host, string request)
        {
            _account = new AuthAccountScope(auth, auth.ApiBaseUrl);
            Map = map;
            Session = session;
            RequestId = request;
            Host = host;
            Username = auth.User.username;
            UserId = auth.User.userId;
        }

        internal static bool ValidIds(string map, string room, string request) =>
            PlanetContentCatalog.CanonicalMapIds.Contains(map) && room?.Length == 33 && room[0] == 'A'
            && Guid.TryParseExact(room.Substring(1), "N", out var session) && session != Guid.Empty
            && request?.Length == 36 && Guid.TryParseExact(request, "D", out var id) && id != Guid.Empty;

        internal static bool TryCreate(string map, string room, bool host, string request, out AlphaBattleTicket ticket)
        {
            ticket = null;
            var auth = AuthSession.Instance;
            if (!(Application.isEditor || Debug.isDebugBuild) || !BattleSessionRosterRegistrar.IsLocalOrDev(RuntimeEnvironmentConfig.EnvironmentName)
                || auth == null || !auth.IsAuthenticated || !Uri.TryCreate(auth.ApiBaseUrl, UriKind.Absolute, out var endpoint)
                || !endpoint.IsLoopback || !ValidIds(map, room, request) || string.IsNullOrWhiteSpace(auth.User.username)) return false;
            ticket = new AlphaBattleTicket(auth, map, room, host, request);
            return ticket.IsCurrent;
        }

        internal IEnumerator Send(string suffix, string body, Action<AuthHttpResult> callback)
        {
            if (!IsCurrent) { callback(new AuthHttpResult { Status = 401 }); yield break; }
            yield return AuthSession.Instance.SendAccount("/alpha/matches/" + RequestId + suffix,
                body == null ? "GET" : "POST", body, null, callback);
        }
    }

    // Separate from the Fusion scene object: shutdown/disconnect may destroy that object before the user returns.
    internal sealed class AlphaBattleSession : MonoBehaviour, IBattleSessionRosterRegistration
    {
        [Serializable] private sealed class Match
        {
            public string requestId, battleSessionId, mapId, status, role, hostPlayerId, clientPlayerId;
            public long userId;
        }

        internal AlphaBattleTicket Ticket { get; private set; }
        private BattleRunnerLifecycle _lifecycle;
        private BattleWaveStateAuthority _authority;
        private BattleSettlementCoordinator _settlement;
        private BattleSessionRosterRegisterRequest _ready;
        private Match _match;
        private Action<string> _onReturn;
        private readonly CancellationTokenSource _connection = new();
        private AlphaBattleOverlay _overlay;
        private bool _cancel, _leaving, _configured;
        private double _deadline;
        public bool IsRegistered { get; private set; }
        public bool IsRequestInFlight { get; private set; }
        public string LastError { get; private set; }
        public event Action Registered;

        internal void Begin(AlphaBattleTicket ticket, BattleRunnerLifecycle lifecycle, Action<string> onReturn)
        {
            DontDestroyOnLoad(gameObject);
            Ticket = ticket;
            _onReturn = onReturn;
            _lifecycle = lifecycle;
            _overlay = new AlphaBattleOverlay(transform);
            _deadline = Time.realtimeSinceStartupAsDouble + 90;
            if (lifecycle != null)
            {
                _authority = lifecycle.GetComponent<BattleWaveStateAuthority>();
                lifecycle.Alpha = this;
            }
            StartCoroutine(Run());
        }

        private void OnDestroy()
        {
            _connection.Cancel();
            _connection.Dispose();
        }

        internal void PrepareRoom(BattlePlayerRoster roster, ref StartGameArgs args)
        {
            roster.ReserveAlphaSlots(_match.hostPlayerId, _match.clientPlayerId);
            args.PlayerCount = 2;
            args.IsVisible = false;
            args.EnableClientSessionCreation = false;
            args.StartGameCancellationToken = _connection.Token;
        }

        private static T Parse<T>(AuthHttpResult result) where T : class
        {
            if (result == null || !result.Success) return null;
            try { return JsonUtility.FromJson<T>(result.Body); }
            catch (ArgumentException) { return null; }
        }

        private bool Matches(Match response) => response != null && response.requestId == Ticket.RequestId
            && response.userId == Ticket.UserId && response.battleSessionId == Ticket.Session && response.mapId == Ticket.Map
            && response.role == (Ticket.Host ? "HOST" : "CLIENT")
            && Ticket.Username == (Ticket.Host ? response.hostPlayerId : response.clientPlayerId);

        private bool Connected => _lifecycle != null && _lifecycle.Runner != null && _lifecycle.Runner.IsRunning
            && _lifecycle.Runner.IsServer == Ticket.Host && _lifecycle.Runner.SessionInfo.Name == Ticket.Session;
        private bool Preparing => !_cancel && Ticket.IsCurrent && Time.realtimeSinceStartupAsDouble < _deadline;

        private void Cancel()
        {
            if (IsRegistered || IsRequestInFlight || _leaving) return;
            _cancel = true;
            _connection.Cancel();
            _overlay.Show("매칭 취소 중", "서버에서 취소를 확인하고 있습니다.");
        }

        private IEnumerator Run()
        {
            _overlay.Show("매칭 확인 중", "참가자와 행성을 확인하고 있습니다.", "매칭 취소", Cancel);
            yield return Ticket.Send("", null, response => _match = Parse<Match>(response));
            if (_authority == null || !Matches(_match) || _match.status != "MATCHED"
                || string.IsNullOrWhiteSpace(_match.hostPlayerId) || string.IsNullOrWhiteSpace(_match.clientPlayerId)
                || _match.hostPlayerId == _match.clientPlayerId)
            {
                yield return Abort("매칭 정보를 확인하지 못했습니다.");
                yield break;
            }

            for (int attempt = 0; Preparing && attempt < 10; attempt++)
            {
                _overlay.Show("전투 연결 중", Ticket.Host ? "동료의 접속을 기다립니다." : "호스트의 방에 접속하고 있습니다.", "매칭 취소", Cancel);
                Task start = Ticket.Host ? _lifecycle.StartHostAsync(Ticket.Session, Ticket.Username)
                    : _lifecycle.StartClientAsync(Ticket.Session, Ticket.Username);
                while (!start.IsCompleted)
                {
                    if (!Preparing) _connection.Cancel();
                    yield return null;
                }
                if (start.IsFaulted) { Debug.LogException(start.Exception); break; }
                if (_lifecycle == null || Connected || Ticket.Host || _lifecycle.LastStartFailure != ShutdownReason.GameNotFound) break;
                yield return new WaitForSecondsRealtime(1.5f);
            }
            if (Connected && Preparing)
            {
                _overlay.Show("전투 준비 중", "두 플레이어와 유닛 정보를 확인하고 있습니다.", "매칭 취소", Cancel);
                while (Preparing && Connected && LastError == null && !ReadyToRegister()) yield return null;
                if (Preparing && Connected && LastError == null)
                    yield return ConfirmEntry();
            }
            if (!IsRegistered)
            {
                yield return Abort(LastError ?? "전투 연결이 완료되지 않았습니다.");
                yield break;
            }

            _overlay.Hide();
            while (Connected && Ticket.IsCurrent && _authority != null && _authority.IsSpawnedForAccess)
            {
                if (_authority.MatchState == MatchState.CLEARED || _authority.MatchState == MatchState.FAILED)
                {
                    yield return Finish(_authority.MatchState);
                    yield break;
                }
                yield return null;
            }
            _overlay.Show("전투 연결 종료", "로비에서 정산 상태를 확인해 주세요.", "로비로", () => Leave("PENDING"));
        }

        public void Configure(BattleSessionContext session, IBattlePlayerIdentityProvider identities)
        {
            if (_match == null || session.BattleSessionId != Ticket.Session || session.MapId != Ticket.Map
                || !identities.TryGetPlayerId(LaneType.Player1Lane, out var first) || first != _match.hostPlayerId
                || !identities.TryGetPlayerId(LaneType.Player2Lane, out var second) || second != _match.clientPlayerId)
            {
                LastError = "전투 참가자 또는 행성이 일치하지 않습니다.";
                return;
            }
            _ready = BattleSessionRosterRegistrar.BuildRequest(session, first, second);
        }

        public void EnsureRegistered() => _configured = _ready != null;
        public bool RetryRegistration() => false; // Only the timed, idempotent loop below may submit.

        private bool ReadyToRegister()
        {
            if (!_configured || _authority == null || !_authority.IsSpawnedForAccess || _authority.Runner != _lifecycle.Runner
                || _authority.IsAuthoritative != Ticket.Host || _authority.AuthoritativeMapId.ToString() != Ticket.Map
                || _authority.Player1UserId.ToString() != _match.hostPlayerId || _authority.Player2UserId.ToString() != _match.clientPlayerId
                || !_authority.Player1Ref.IsRealPlayer || !_authority.Player2Ref.IsRealPlayer
                || _authority.GetNetworkedPlayerSlot(_lifecycle.Runner.LocalPlayer) != (Ticket.Host ? 1 : 2)) return false;
            return !Ticket.Host || _authority.BothEntrySnapshotsReady;
        }

        internal static bool ValidReady(BattleSessionRosterRegisterResponse r, string session) =>
            r != null && r.battleSessionId == session
            && ((r.status == "WAITING" && r.playerCount == 1) || (r.status == "REGISTERED" && r.playerCount == 2));

        private IEnumerator ConfirmEntry()
        {
            _settlement = _lifecycle.GetComponent<BattleSettlementCoordinator>();
            if (_settlement == null || !_settlement.IsConfigured) yield break;
            var json = JsonUtility.ToJson(_ready);
            _overlay.Show("전투 시작 확인 중", "양쪽 준비가 끝나면 하트 1개가 사용됩니다.");
            int failures = 0;
            while (Preparing && Connected && ReadyToRegister())
            {
                IsRequestInFlight = true;
                AuthHttpResult result = null;
                yield return Ticket.Send("/ready", json, r => result = r);
                IsRequestInFlight = false;
                var response = Parse<BattleSessionRosterRegisterResponse>(result);
                if (!ValidReady(response, Ticket.Session))
                {
                    if (++failures >= 3 || (result != null && result.Status >= 400 && result.Status < 500
                        && result.Status != 408 && result.Status != 429))
                    {
                        LastError = "시작을 승인받지 못했습니다. 하트와 매칭 상태를 확인하세요.";
                        yield break;
                    }
                }
                else if (response.status == "REGISTERED")
                {
                    IsRegistered = true;
                    if (Connected && Ticket.IsCurrent) Registered?.Invoke();
                    yield break;
                }
                yield return new WaitForSecondsRealtime(1f);
            }
        }

        private IEnumerator Abort(string reason)
        {
            _overlay.Show("매칭 종료 중", reason);
            Match answer = null;
            yield return Ticket.Send("/cancel", "{}", result => answer = Parse<Match>(result));
            bool cancelled = Matches(answer) && (answer.status == "CANCELLED" || answer.status == "EXPIRED");
            if (cancelled && _cancel) Leave("CANCELLED");
            else _overlay.Show(cancelled ? "매칭 취소" : "매칭 상태 확인 필요",
                cancelled ? reason + "\n하트는 차감되지 않았습니다." : "로비에서 입장과 정산 상태를 확인해 주세요.",
                "로비로", () => Leave(cancelled ? "CANCELLED" : "PENDING"));
        }

        private IEnumerator Finish(MatchState state)
        {
            string title = state == MatchState.CLEARED ? "전투 클리어" : "전투 종료";
            if (!Ticket.Host)
            {
                _overlay.Show(title, "로비에서 나의 보상을 확인하세요.", "결과 확인", () => Leave("RESULT"));
                yield break;
            }
            bool CanSettle() => !_leaving && _settlement != null && _settlement.isActiveAndEnabled
                && _settlement.IsConfigured && _authority != null && _authority.IsSpawnedForAccess
                && Connected && Ticket.IsCurrent;
            while (CanSettle() && !_settlement.IsSubmitted)
            {
                _overlay.Show(title, "서버에 전투 결과를 기록하고 있습니다.");
                double timeout = Time.realtimeSinceStartupAsDouble + 40;
                while (CanSettle() && _settlement.IsRequestInFlight && Time.realtimeSinceStartupAsDouble < timeout)
                    yield return null;
                // A lost response may still have committed. Never resubmit while the original is outstanding.
                if (!CanSettle() || _settlement.IsSubmitted || _settlement.IsRequestInFlight || !_settlement.HasPendingSettlement) break;
                bool retry = false;
                _overlay.Show("정산 확인 필요", "정산을 재시도하거나 로비에서 상태를 확인하세요.",
                    "정산 재시도", () => retry = true, "로비로", () => Leave("PENDING"));
                while (!retry && CanSettle()) yield return null;
                if (!CanSettle() || !_settlement.RetryPendingSettlement()) break;
            }
            if (_leaving) yield break;
            if (_settlement != null && _settlement.IsSubmitted)
                _overlay.Show(title, "정산이 완료되었습니다.", "결과 확인", () => Leave("RESULT"));
            else _overlay.Show(title, "로비에서 정산을 확인하세요.", "로비로", () => Leave("PENDING"));
        }

        private void Leave(string status)
        {
            if (_leaving) return;
            _leaving = true;
            StartCoroutine(ReturnToLobby(status));
        }

        private IEnumerator ReturnToLobby(string status)
        {
            _overlay.Show("로비로 이동 중", "전투 연결을 종료합니다.");
            if (status == "PENDING") yield return Ticket.Send("/leave", "{}", _ => { });
            if (_lifecycle != null)
            {
                Task stop = _lifecycle.StopAsync();
                while (!stop.IsCompleted) yield return null;
                if (stop.IsFaulted) Debug.LogException(stop.Exception);
            }
            _onReturn(status);
            SceneManager.LoadSceneAsync("SampleScene", LoadSceneMode.Single);
            Destroy(gameObject);
        }
    }
}
