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
    // Only the dedicated staging player or an explicitly pinned Editor can use remote alpha routes.
    // Development roster registration has its own, unchanged local-only gate.
    public static class AlphaBattleAccess
    {
        public static bool Allows(string endpoint)
        {
#if UNITY_ANDROID && MYDEFENSE_ANDROID_STAGING && !UNITY_EDITOR
            return Evaluate(endpoint, RuntimeEnvironmentConfig.EnvironmentName, false, RuntimeEnvironmentConfig.ApiBaseUrl);
#else
#if UNITY_EDITOR
            if (RuntimeEnvironmentConfig.IsEditorStaging)
                return Evaluate(endpoint, RuntimeEnvironmentConfig.EnvironmentName, false, RuntimeEnvironmentConfig.ApiBaseUrl);
#endif
            return Evaluate(endpoint, RuntimeEnvironmentConfig.EnvironmentName, Application.isEditor || Debug.isDebugBuild, null);
#endif
        }

#if UNITY_EDITOR
        public static Fusion.Photon.Realtime.FusionAppSettings EditorStagingSettings(Fusion.Photon.Realtime.FusionAppSettings source)
        {
            if (!RuntimeEnvironmentConfig.IsEditorStaging || source == null
                || !Guid.TryParseExact(RuntimeEnvironmentConfig.PhotonFusionAppId, "D", out var id) || id == Guid.Empty)
                throw new InvalidOperationException("Editor staging Photon settings are unavailable.");
            var copy = source.GetCopy();
            copy.AppIdFusion = id.ToString("D");
            return copy;
        }
#endif

        public static bool Evaluate(string endpoint, string environment, bool development, string pinnedStagingApi)
        {
            if (pinnedStagingApi != null)
            {
                if (environment != "staging" || endpoint != pinnedStagingApi) return false;
                try { return endpoint == RuntimeEnvironmentConfig.RequireStagingApi(endpoint); }
                catch (ArgumentException) { return false; }
            }
            return development && BattleSessionRosterRegistrar.IsLocalOrDev(environment)
                && Uri.TryCreate(endpoint, UriKind.Absolute, out var uri) && uri.IsLoopback;
        }
    }

    // In-memory transfer only. Never store a JWT, trust a nickname, or forward a peer's credentials.
    internal sealed class AlphaBattleTicket
    {
        internal readonly string Map, Session, RequestId, Username;
        internal readonly long UserId;
        internal readonly bool Host, Resume;
        private readonly AuthAccountScope _account;
        internal bool IsCurrent => _account.IsCurrent(NetworkManager.Instance?.BaseUrl);

        private AlphaBattleTicket(AuthSession auth, string map, string session, bool host, string request, bool resume)
        {
            _account = new AuthAccountScope(auth, auth.ApiBaseUrl);
            Map = map;
            Session = session;
            RequestId = request;
            Host = host;
            Resume = resume;
            Username = auth.User.username;
            UserId = auth.User.userId;
        }

        internal static bool ValidIds(string map, string room, string request) =>
            PlanetContentCatalog.CanonicalMapIds.Contains(map) && room?.Length == 33 && room[0] == 'A'
            && Guid.TryParseExact(room.Substring(1), "N", out var session) && session != Guid.Empty
            && request?.Length == 36 && Guid.TryParseExact(request, "D", out var id) && id != Guid.Empty;

        internal static bool TryCreate(string map, string room, bool host, string request, out AlphaBattleTicket ticket, bool resume = false)
        {
            ticket = null;
            var auth = AuthSession.Instance;
#if UNITY_EDITOR
            if (RuntimeEnvironmentConfig.IsEditorStaging && auth?.User?.isGuest != true) return false;
#endif
            if (auth == null || !auth.IsAuthenticated || !AlphaBattleAccess.Allows(auth.ApiBaseUrl)
                || !ValidIds(map, room, request) || string.IsNullOrWhiteSpace(auth.User.username)) return false;
            if (host && resume) return false;
            ticket = new AlphaBattleTicket(auth, map, room, host, request, resume);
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
            public bool registered, canReconnect, settled, clientAbandoned;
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
        private bool _cancel, _leaving, _configured, _hostReadySent;
        private double _deadline;
        private double _hostLease;
        private bool LeaseLost => Ticket.Host && Time.realtimeSinceStartupAsDouble >= _hostLease;
        internal bool ClientAbandoned => _match?.clientAbandoned == true;
        private string CancelLabel => Ticket.Resume ? "복귀 중단" : "매칭 취소";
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
#if UNITY_EDITOR
            if (RuntimeEnvironmentConfig.IsEditorStaging)
                args.CustomPhotonAppSettings = AlphaBattleAccess.EditorStagingSettings(Fusion.Photon.Realtime.PhotonAppSettings.Global?.AppSettings);
#endif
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
            _overlay.Show(CancelLabel, "연결을 정리하고 있습니다.");
        }

        internal static bool CanResume(bool registered, bool canReconnect, bool settled, bool abandoned)
            => registered && canReconnect && !settled && !abandoned;

        private IEnumerator Run()
        {
            _overlay.Show(Ticket.Resume ? "전투 복귀 중" : "매칭 확인 중", "참가자와 행성을 확인하고 있습니다.", CancelLabel, Cancel);
            yield return Ticket.Send("", null, response => _match = Parse<Match>(response));
            if (_authority == null || !Matches(_match) || _match.status != "MATCHED"
                || (Ticket.Resume ? !CanResume(_match.registered, _match.canReconnect, _match.settled, _match.clientAbandoned)
                    : _match.registered || _match.settled || _match.clientAbandoned)
                || string.IsNullOrWhiteSpace(_match.hostPlayerId) || string.IsNullOrWhiteSpace(_match.clientPlayerId)
                || _match.hostPlayerId == _match.clientPlayerId)
            {
                yield return Abort("매칭 정보를 확인하지 못했습니다.");
                yield break;
            }

            for (int attempt = 0; Preparing && attempt < 10; attempt++)
            {
                _overlay.Show("전투 연결 중", Ticket.Host ? "동료의 접속을 기다립니다." : "호스트의 방에 접속하고 있습니다.", CancelLabel, Cancel);
                Task start = Ticket.Host ? _lifecycle.StartHostAsync(Ticket.Session, Ticket.Username)
                    : _lifecycle.StartClientAsync(Ticket.Session, Ticket.Username);
                while (!start.IsCompleted)
                {
                    if (!Preparing) _connection.Cancel();
                    yield return null;
                }
                if (start.IsFaulted) { Debug.LogException(start.Exception); break; }
                if (_lifecycle == null || Connected || Ticket.Host || (_lifecycle.LastStartFailure != ShutdownReason.GameNotFound
                    && !(Ticket.Resume && _lifecycle.LastStartFailure == ShutdownReason.GameIsFull))) break;
                yield return new WaitForSecondsRealtime(1.5f);
            }
            if (Connected && Preparing)
            {
                _overlay.Show("전투 준비 중", "두 플레이어와 유닛 정보를 확인하고 있습니다.", CancelLabel, Cancel);
                var lastWait = EntryWait.None;
                double reportAfter = Time.realtimeSinceStartupAsDouble + 5;
                while (Preparing && Connected && LastError == null)
                {
                    var wait = PendingEntry();
                    if (wait == EntryWait.None) break;
                    if (wait != lastWait && Time.realtimeSinceStartupAsDouble >= reportAfter)
                    {
                        Debug.Log($"[AlphaEntry] host={Ticket.Host} waiting={wait}{DescribeReplication(wait)}");
                        lastWait = wait;
                        reportAfter = Time.realtimeSinceStartupAsDouble + 5;
                    }
                    yield return null;
                }
                if (Preparing && Connected && LastError == null)
                    yield return ConfirmEntry();
            }
            if (!IsRegistered)
            {
                yield return Abort(LastError ?? "전투 연결이 완료되지 않았습니다.");
                if (!IsRegistered) yield break;
            }

            _overlay.Hide();
            if (Ticket.Host)
            {
                _hostLease = Time.realtimeSinceStartupAsDouble + 120;
                StartCoroutine(Heartbeat());
            }
            while (Connected && Ticket.IsCurrent && _authority != null && _authority.IsSpawnedForAccess)
            {
                if (_authority.MatchState == MatchState.CLEARED || _authority.MatchState == MatchState.FAILED)
                {
                    yield return Finish(_authority.MatchState);
                    yield break;
                }
                if (LeaseLost) break;
                _overlay.WarnNoUnits(_authority.GetNoUnitWarningSeconds());
                yield return null;
            }
            Recover();
        }

        private void Recover()
        {
            IsRegistered = false;
            // Never keep the peer playing in an orphaned room while waiting for
            // the Host to acknowledge a lost server lease.
            if (Ticket.Host)
            {
                Leave("RECOVER");
                return;
            }
            _overlay.Show("전투 연결 종료", "로비에서 전투 상태를 다시 확인해 주세요.", "로비로", () => Leave("RECOVER"));
        }

        private IEnumerator Heartbeat()
        {
            while (IsRegistered && !_leaving && Connected && Ticket.IsCurrent && !LeaseLost
                && _settlement != null && !_settlement.IsSubmitted)
            {
                double sent = Time.realtimeSinceStartupAsDouble;
                AuthHttpResult result = null;
                yield return Ticket.Send("/heartbeat", "{}", r => result = r);
                if (_leaving || !IsRegistered || !Connected || !Ticket.IsCurrent) yield break;
                if (result?.Status == 401 || result?.Status == 403 || result?.Status == 404 || result?.Status == 409)
                {
                    _hostLease = 0;
                    yield break;
                }
                var reply = Parse<Match>(result);
                if (Matches(reply) && reply.status == "MATCHED" && reply.registered && reply.clientPlayerId == _match.clientPlayerId)
                {
                    if (reply.settled) yield break;
                    _hostLease = sent + 120;
                    if (reply.clientAbandoned) BlockClient();
                }
                yield return new WaitForSecondsRealtime(Mathf.Max(0, (float)(sent + 10 - Time.realtimeSinceStartupAsDouble)));
            }
        }

        private void BlockClient()
        {
            if (ClientAbandoned) return;
            _match.clientAbandoned = true;
            var roster = _lifecycle.PlayerRoster;
            roster.BlockAlphaClient();
            if (roster.TryGetByUserIdForSlot(2, out var client))
                _lifecycle.Runner.Disconnect(client.PlayerRef, null);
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

        private enum EntryWait
        {
            None, Spawn, Runner, Authority, PlayerRefs, LocalSlot, Connection, Players, Map, Scene, Snapshots
        }

        private bool ReadyToRegister() => PendingEntry() == EntryWait.None;

        // Log only comparisons, never the roster, room or raw replicated data. Do not
        // dereference network properties until this runner owns a valid spawned object.
        private string DescribeReplication(EntryWait wait)
        {
            if (wait == EntryWait.Spawn || wait == EntryWait.Runner || wait == EntryWait.Authority)
                return string.Empty;
            var first = _authority.Player1Ref;
            var second = _authority.Player2Ref;
            var map = _authority.AuthoritativeMapId;
            bool mapMatches = map.Length == Ticket.Map.Length && map.Equals(Ticket.Map);
            bool initialGold = _authority.Player1InitialInGameGold == BattleWaveStateAuthority.DefaultInitialInGameGold
                && _authority.Player2InitialInGameGold == BattleWaveStateAuthority.DefaultInitialInGameGold;
            return $" validRefs={first.IsRealPlayer}/{second.IsRealPlayer} sameRef={first == second}"
                + $" localMatch={(Ticket.Host ? first : second) == _lifecycle.Runner.LocalPlayer}"
                + $" connected={_authority.Player1ConnectionState == PlayerConnectionState.CONNECTED}"
                + $"/{_authority.Player2ConnectionState == PlayerConnectionState.CONNECTED}"
                + $" mapMatch={mapMatches} initialGoldMatch={initialGold} configured={_configured}";
        }

        private EntryWait PendingEntry()
        {
            if (_authority == null || !_authority.IsSpawnedForAccess || _authority.Object == null || !_authority.Object.IsValid)
                return EntryWait.Spawn;
            if (_authority.Runner != _lifecycle.Runner) return EntryWait.Runner;
            if (_authority.IsAuthoritative != Ticket.Host) return EntryWait.Authority;
            var players = PendingPlayers(Ticket.Host, _lifecycle.Runner.LocalPlayer, _authority.Player1Ref, _authority.Player2Ref,
                _authority.Player1ConnectionState, _authority.Player2ConnectionState);
            if (players != EntryWait.None) return players;
            if (_authority.Player1UserId.ToString() != _match.hostPlayerId || _authority.Player2UserId.ToString() != _match.clientPlayerId)
                return EntryWait.Players;
            if (_authority.AuthoritativeMapId.ToString() != Ticket.Map) return EntryWait.Map;
            if (!_configured) return EntryWait.Scene;
            return Ticket.Host && !_authority.BothEntrySnapshotsReady ? EntryWait.Snapshots : EntryWait.None;
        }

        private static EntryWait PendingPlayers(bool host, PlayerRef local, PlayerRef first, PlayerRef second,
            PlayerConnectionState firstState, PlayerConnectionState secondState)
        {
            if (!first.IsRealPlayer || !second.IsRealPlayer || first == second) return EntryWait.PlayerRefs;
            if ((host ? first : second) != local) return EntryWait.LocalSlot;
            return firstState != PlayerConnectionState.CONNECTED || secondState != PlayerConnectionState.CONNECTED
                ? EntryWait.Connection : EntryWait.None;
        }

        internal static bool ValidReady(BattleSessionRosterRegisterResponse r, string session) =>
            r != null && r.battleSessionId == session
            && ((r.status == "WAITING" && r.playerCount == 1) || (r.status == "REGISTERED" && r.playerCount == 2));

        private IEnumerator ConfirmEntry()
        {
            _settlement = _lifecycle.GetComponent<BattleSettlementCoordinator>();
            if (_settlement == null || !_settlement.IsConfigured)
            {
                Debug.LogWarning($"[AlphaEntry] host={Ticket.Host} settlement not configured");
                yield break;
            }
            var json = JsonUtility.ToJson(_ready);
            if (Ticket.Resume) _overlay.Show("전투 복귀 중", "기존 전투를 확인하고 있습니다. 추가 하트 소모 없음");
            else _overlay.Show("전투 시작 확인 중", "양쪽 준비가 끝나면 하트 1개가 사용됩니다.");
            int failures = 0;
            bool waitingForPeer = false;
            while (Preparing && Connected && ReadyToRegister())
            {
                IsRequestInFlight = true;
                _hostReadySent = Ticket.Host && !Ticket.Resume;
                AuthHttpResult result = null;
                yield return Ticket.Send("/ready", json, r => result = r);
                IsRequestInFlight = false;
                var response = Parse<BattleSessionRosterRegisterResponse>(result);
                if (Ticket.Resume && (response?.status == "WAITING" || !Connected || !ReadyToRegister())) yield break;
                if (!ValidReady(response, Ticket.Session))
                {
                    Debug.LogWarning($"[AlphaEntry] host={Ticket.Host} invalid ready response HTTP={result?.Status ?? 0}");
                    if (++failures >= 3 || (result != null && result.Status >= 400 && result.Status < 500
                        && result.Status != 408 && result.Status != 429))
                    {
                        LastError = "시작을 승인받지 못했습니다. 하트와 매칭 상태를 확인하세요.";
                        yield break;
                    }
                }
                else if (response.status == "REGISTERED")
                {
                    Debug.Log($"[AlphaEntry] host={Ticket.Host} registered");
                    IsRegistered = true;
                    if (Connected && Ticket.IsCurrent) Registered?.Invoke();
                    yield break;
                }
                else if (!waitingForPeer)
                {
                    Debug.Log($"[AlphaEntry] host={Ticket.Host} waiting=PeerReady");
                    waitingForPeer = true;
                }
                yield return new WaitForSecondsRealtime(1f);
            }
        }

        private bool CanReconcileHost => _hostReadySent && !IsRegistered && !_cancel && !_leaving
            && Connected && Ticket.IsCurrent && _settlement != null && _settlement.IsConfigured
            && _authority != null && _authority.IsSpawnedForAccess && _authority.IsAuthoritative
            && _authority.Runner == _lifecycle.Runner && _authority.AuthoritativeMapId.ToString() == Ticket.Map
            && _authority.Player1Ref.IsRealPlayer && _authority.Player1Ref == _lifecycle.Runner.LocalPlayer
            && _authority.Player1ConnectionState == PlayerConnectionState.CONNECTED
            && _authority.Player1UserId.ToString() == _match.hostPlayerId
            && _authority.Player2UserId.ToString() == _match.clientPlayerId && _authority.BothEntrySnapshotsReady;

        // P2 can disconnect after the server accepted both votes but before the next
        // Host poll. Only observe a committed registration; never cast another vote here.
        private IEnumerator ReconcileHost()
        {
            Match reply = null;
            yield return Ticket.Send("", null, r => reply = Parse<Match>(r));
            if (!CanReconcileHost || !Matches(reply) || reply.status != "MATCHED" || !reply.registered
                || reply.settled || reply.hostPlayerId != _match.hostPlayerId || reply.clientPlayerId != _match.clientPlayerId)
                yield break;
            if (reply.clientAbandoned) BlockClient();
            LastError = null;
            IsRegistered = true;
            Registered?.Invoke();
        }

        private IEnumerator Abort(string reason)
        {
            if (Ticket.Resume || _match?.registered == true)
            {
                Recover();
                yield break;
            }
            if (CanReconcileHost)
            {
                _overlay.Show("전투 시작 확인 중", "서버에서 입장 상태를 확인하고 있습니다.");
                yield return ReconcileHost();
                if (IsRegistered) yield break;
            }
            _overlay.Show("매칭 종료 중", reason);
            AuthHttpResult response = null;
            yield return Ticket.Send("/cancel", "{}", result => response = result);
            // The second vote can also race the gap between the status read and cancellation.
            if (response?.Status == 409 && CanReconcileHost)
            {
                yield return ReconcileHost();
                if (IsRegistered) yield break;
            }
            Match answer = Parse<Match>(response);
            bool cancelled = Matches(answer) && (answer.status == "CANCELLED" || answer.status == "EXPIRED");
            if (cancelled && _cancel) Leave("CANCELLED");
            else _overlay.Show(cancelled ? "매칭 취소" : "매칭 상태 확인 필요",
                cancelled ? reason + "\n하트는 차감되지 않았습니다." : "로비에서 입장과 정산 상태를 확인해 주세요.",
                "로비로", () => Leave(cancelled ? "CANCELLED" : "RECOVER"));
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
                && Connected && Ticket.IsCurrent && !LeaseLost;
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
            // Unconfirmed results and recovery keep their registration until the lobby checks /active.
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
