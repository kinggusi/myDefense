using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MyDefense.Auth;
using MyDefense.Battle;
using MyDefense.Battle.Runtime;
using MyDefense.Shared.Contracts;
using UnityEngine;
using UnityEngine.UI;
using static MyDefense.Lobby.AlphaLobbyContract;

namespace MyDefense.Lobby
{
    public static class AlphaLobbyContract
    {
        [Serializable] public sealed class Planet { public string mapId; public int order, bestWave; public bool unlocked; }
        [Serializable] public sealed class Progress { public long userId; public Planet[] planets; public int maxWave; }
        [Serializable] public sealed class Request { public string requestId, mapId, mode, code; }
        [Serializable] public sealed class Match
        {
            public long userId;
            public string requestId, mapId, status, code, role, hostPlayerId, clientPlayerId, battleSessionId;
        }
        [Serializable] public sealed class Receipt
        {
            public long userId;
            public string battleSessionId, status, mapId, result;
            public int finalWave;
            public BattleSettlementReward[] rewards;
        }
        static readonly string[] Names = { "해왕성", "천왕성", "토성", "목성", "화성", "지구", "금성", "수성", "태양" };
        public static string Name(string map) => Names[PlanetContentCatalog.CanonicalMapIds.ToList().IndexOf(map)];
        public static bool Valid(Progress progress, long user)
        {
            var ids = PlanetContentCatalog.CanonicalMapIds;
            if (user <= 0 || progress == null || progress.userId != user || progress.maxWave < 1
                || progress.planets?.Length != ids.Count) return false;
            for (int i = 0; i < ids.Count; i++)
            {
                var row = progress.planets[i];
                if (row == null || row.order != i + 1 || row.mapId != ids[i]
                    || row.bestWave < 0 || row.bestWave > progress.maxWave) return false;
            }
            return true;
        }

        public static bool ValidCode(string code) => code?.Length == 6 && code.All(c => c >= '0' && c <= '9');
        public static bool Matches(Match m, Request r, AuthUser user)
        {
            if (r == null || m == null || user == null || user.userId <= 0 || user.userId != m.userId
                || string.IsNullOrWhiteSpace(user.username) || m.requestId != r.requestId || m.mapId != r.mapId
                || !AlphaBattleTicket.ValidIds(m.mapId, m.battleSessionId, m.requestId)) return false;
            if (r.mode == "AUTO" ? m.code != "" : !ValidCode(m.code)) return false;
            if (r.mode == "CREATE" && m.role != "HOST" || r.mode == "JOIN" && (m.role != "CLIENT" || m.code != r.code)
                || r.mode != "JOIN" && r.mode != "CREATE" && r.mode != "AUTO") return false;
            if (m.role != "HOST" && m.role != "CLIENT"
                || user.username != (m.role == "HOST" ? m.hostPlayerId : m.clientPlayerId)) return false;
            if (m.status == "CANCELLED" || m.status == "EXPIRED") return true;
            if (m.status == "WAITING") return m.role == "HOST" && string.IsNullOrEmpty(m.clientPlayerId);
            return m.status == "MATCHED" && !string.IsNullOrWhiteSpace(m.hostPlayerId)
                && !string.IsNullOrWhiteSpace(m.clientPlayerId) && m.clientPlayerId != m.hostPlayerId;
        }

        public static bool Approved(Receipt r, long user, string session, string map)
        {
            if (user <= 0 || r == null || r.userId != user || r.battleSessionId != session || r.mapId != map
                || r.status != "ACCEPTED" || r.finalWave < 0 || r.rewards == null
                || r.result != "VICTORY" && r.result != "DEFEAT" && r.result != "ABORTED") return false;
            var keys = new HashSet<string>();
            return r.rewards.All(item => item != null && item.userId == user && !string.IsNullOrWhiteSpace(item.rewardKey)
                && keys.Add(item.rewardKey) && !string.IsNullOrWhiteSpace(item.rewardType)
                && item.gold >= 0 && item.diamond >= 0 && item.universalPiece >= 0);
        }
    }

    // One instance per SampleScene. The account survives scene changes; these controls and requests do not.
    public sealed class LobbyBattleFlow : MonoBehaviour
    {
        const string MatchesPath = "/alpha/matches";
        LobbyManager lobby;
        AuthSession auth;
        AuthAccountScope scope;
        Text planet, progress, notice;
        Button previous, next, play, friend;
        LobbyBattleView view;
        Progress data;
        int index;
        bool busy, cancel;
        string preferred;
        string pendingLeave;
        bool Current => scope?.IsCurrent(NetworkManager.Instance?.BaseUrl) == true && lobby != null
            && auth.User.username == lobby.CurrentUsername;

        public void Bind(LobbyManager manager, Canvas canvas, Text nameLabel, Text record, Text hint,
            Button back, Button forward, Button start, Button invite)
        {
            lobby = manager;
            view = new LobbyBattleView(canvas);
            planet = nameLabel; progress = record; notice = hint;
            previous = back; next = forward; play = start; friend = invite;
            previous.onClick.AddListener(() => Change(-1));
            next.onClick.AddListener(() => Change(1));
            play.onClick.AddListener(() => Queue("AUTO", ""));
            friend.onClick.AddListener(() =>
            {
                if (!CanPlay) return;
                view.Invite(planet.text, Queue);
            });
        }

        IEnumerator Start()
        {
            while (GetComponent<AuthStartupController>() != null) yield return null;
            auth = AuthSession.Instance;
            scope = new AuthAccountScope(auth, NetworkManager.Instance?.BaseUrl);
            if (!Current || !(Application.isEditor || Debug.isDebugBuild)
                || !BattleSessionRosterRegistrar.IsLocalOrDev(RuntimeEnvironmentConfig.EnvironmentName)
                || !Uri.TryCreate(auth.ApiBaseUrl, UriKind.Absolute, out var url) || !url.IsLoopback)
            {
                progress.text = "협동 전투 준비 중";
                notice.text = "튜토리얼에서 전투를 연습해 보세요.";
                scope = null;
                yield break;
            }
            if (BattleAutoSessionStarter.TryTakeLobbyReturn(out string request, out string session, out preferred, out string status))
            {
                if (status == "RESULT" || status == "PENDING")
                {
                    yield return ReadResult(request, session, preferred);
                    yield break;
                }
                view.Message("매칭 취소", "전투에 입장하지 않았습니다.");
            }
            yield return Refresh();
        }

        void OnDestroy() => view?.Close();
        static T Parse<T>(AuthHttpResult result) where T : class
        {
            if (result == null || !result.Success) return null;
            try { return JsonUtility.FromJson<T>(result.Body); }
            catch (ArgumentException) { return null; }
        }
        IEnumerator Send(string path, string json, Action<AuthHttpResult> receive)
        {
            if (!Current) yield break;
            yield return auth.SendAccount(path, json == null ? "GET" : "POST", json, null, receive);
        }
        bool CanPlay => Current && !busy && data != null && data.planets[index].unlocked;
        void Change(int direction)
        {
            if (busy || data == null || !Current) return;
            index = (index + direction + data.planets.Length) % data.planets.Length;
            Render();
        }
        void Render()
        {
            previous.interactable = next.interactable = !busy && Current && data != null;
            play.interactable = friend.interactable = CanPlay;
            if (data == null) return;
            var selected = data.planets[index];
            planet.text = Name(selected.mapId);
            progress.text = selected.unlocked ? $"최고 기록   {selected.bestWave} / {data.maxWave}" : "미해금";
            notice.text = selected.unlocked ? "자동 매칭  ·  두 명이 준비되면 하트 1 소모" : "이전 행성을 클리어하면 열립니다.";
        }
        IEnumerator Refresh()
        {
            busy = true;
            Render();
            AuthHttpResult result = null;
            yield return Send("/planet-progressions?username=" + Uri.EscapeDataString(auth.User.username), null, r => result = r);
            if (!Current) yield break;
            data = Parse<Progress>(result);
            if (!Valid(data, auth.User.userId))
            {
                data = null; busy = false; Render();
                progress.text = "행성 정보 확인 필요";
                notice.text = "전투 시작을 눌러 다시 조회하세요.";
                play.interactable = true;
                yield break;
            }
            index = Math.Max(0, Array.FindIndex(data.planets, p => p.mapId == preferred));
            busy = false;
            Render();
        }

        void Queue(string mode, string code)
        {
            if (!Current || busy) return;
            if (data == null) { StartCoroutine(Refresh()); return; }
            if (!CanPlay || (mode == "JOIN" && !ValidCode(code))) return;
            var request = new Request { mapId = data.planets[index].mapId, requestId = Guid.NewGuid().ToString("D"),
                mode = mode, code = code };
            StartCoroutine(FindMatch(request));
        }

        IEnumerator FindMatch(Request request)
        {
            busy = true; cancel = false; Render();
            if (pendingLeave != null)
            {
                view.Loading("매칭 준비", "이전 전투의 연결을 정리하고 있습니다.");
                yield return ReleaseQueue();
                if (!Current) yield break;
                if (pendingLeave != null)
                {
                    Finish("이전 매칭 종료를 확인하지 못했습니다. 잠시 후 다시 시도해 주세요.");
                    yield break;
                }
            }
            var waiting = view.Waiting(planet.text, () => cancel = true);
            var path = MatchesPath + "/" + request.requestId;
            var until = Time.realtimeSinceStartupAsDouble + 180;
            string room = null, error = null;
            while (Current && !cancel && Time.realtimeSinceStartupAsDouble < until)
            {
                AuthHttpResult result = null;
                yield return Send(room == null ? MatchesPath : path,
                    room == null ? JsonUtility.ToJson(request) : null, r => result = r);
                if (!Current) yield break;
                if (cancel) break;
                var match = Parse<Match>(result);
                if (!Matches(match, request, auth.User) || room != null && room != match.battleSessionId)
                {
                    if (result != null && (result.Status == 400 || result.Status == 403 || result.Status == 404 || result.Status == 409))
                    {
                        Finish(result.Status == 409 ? "이미 진행 중인 매칭이 있습니다." :
                            result.Status == 403 ? "행성 해금 및 계정 상태를 확인해 주세요." :
                            request.mode == "JOIN" ? "같은 행성을 선택하고 초대 코드를 확인해 주세요." : "매칭 정보를 확인할 수 없습니다.");
                        yield break;
                    }
                    error = "매칭 응답을 확인할 수 없습니다.";
                    break;
                }
                room = match.battleSessionId;
                if (match.status == "CANCELLED" || match.status == "EXPIRED")
                {
                    Finish(match.status == "EXPIRED" ? "대기 시간이 끝났습니다." : "매칭이 취소되었습니다.");
                    yield break;
                }
                if (match.status == "MATCHED")
                {
                    if (BattleAutoSessionStarter.TryEnterFromLobby(request.mapId, room, match.role == "HOST", request.requestId, out error))
                    {
                        view.Loading("전투 준비 중", planet.text + "  ·  동료를 찾았습니다.");
                        yield break;
                    }
                    break;
                }
                waiting.text = request.mode == "CREATE"
                    ? $"초대 코드   {match.code}\n같은 행성에서 코드를 입력해 주세요."
                    : "함께할 동료를 찾고 있습니다.";
                float poll = Time.unscaledTime + 1.5f;
                while (!cancel && Time.unscaledTime < poll) yield return null;
            }
            if (Current) yield return Cancel(request, error ?? (cancel ? null : "대기 시간이 끝났습니다."));
        }

        IEnumerator Cancel(Request request, string error)
        {
            view.Loading("매칭 종료", "대기 상태를 확인하고 있습니다.");
            AuthHttpResult result = null;
            yield return Send(MatchesPath + "/" + request.requestId + "/cancel", "{}", r => result = r);
            if (!Current) yield break;
            var response = Parse<Match>(result);
            if (result?.Status == 404 || Matches(response, request, auth.User)
                && (response.status == "CANCELLED" || response.status == "EXPIRED"))
                Finish(error);
            else view.Retry("취소 확인 필요", "아직 취소가 확인되지 않았습니다.",
                () => StartCoroutine(Cancel(request, error)), () => Finish("취소 미확인 · 매칭은 대기 만료 후 다시 가능합니다."));
        }

        void Finish(string reason)
        {
            busy = false; Render();
            if (reason == null) view.Close();
            else view.Message("매칭 안내", reason);
        }

        IEnumerator ReleaseQueue()
        {
            string request = pendingLeave;
            for (int attempt = 0; attempt < 2 && Current && request == pendingLeave; attempt++)
            {
                AuthHttpResult result = null;
                yield return Send(MatchesPath + "/" + request + "/leave", "{}", r => result = r);
                if (!Current || request != pendingLeave) yield break;
                // An expired ticket no longer owns a queue slot.
                if (result?.Success == true || result?.Status == 404)
                {
                    pendingLeave = null;
                    yield break;
                }
                if (attempt == 0) yield return new WaitForSecondsRealtime(1);
            }
        }

        IEnumerator ReadResult(string request, string session, string map)
        {
            busy = true; Render();
            view.Loading("전투 결과", "내 보상을 확인하고 있습니다.");
            // Either peer can return before Host settlement. Release only our queue reservation.
            pendingLeave = request;
            yield return ReleaseQueue();
            for (int attempt = 0; attempt < 4 && Current; attempt++)
            {
                AuthHttpResult result = null;
                yield return Send("/battle/settlements/me?battleSessionId=" + Uri.EscapeDataString(session), null, r => result = r);
                if (!Current) yield break;
                var receipt = Parse<Receipt>(result);
                bool approved = Approved(receipt, auth.User.userId, session, map);
                bool mine = receipt != null && receipt.userId == auth.User.userId && receipt.mapId == map
                    && receipt.battleSessionId == session;
                if (approved || mine && receipt.status == "REFUNDED")
                {
                    // Never add rewards locally. The first lobby load may predate the settlement.
                    bool done = false, updated = false;
                    lobby.LoadLobbyData(ok => { updated = ok; done = true; });
                    double deadline = Time.realtimeSinceStartupAsDouble + 25;
                    while (Current && !done && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
                    if (!Current) yield break;
                    yield return Refresh();
                    if (!Current) yield break;
                    if (approved) view.Result(receipt, updated);
                    else view.Message("입장 취소", "전투 입장에 사용한 하트가 반환되었습니다.");
                    yield break;
                }
                if (!mine || receipt.status != "PENDING") break;
                if (attempt < 3) yield return new WaitForSecondsRealtime(2);
            }
            if (!Current) yield break;
            view.Retry("정산 확인 중", pendingLeave == null
                ? "아직 확정된 결과가 없습니다.\n잠시 후 다시 확인해 주세요."
                : "매칭 종료 및 정산 상태를 확인하지 못했습니다.",
                () => StartCoroutine(ReadResult(request, session, map)),
                () => { view.Close(); StartCoroutine(Refresh()); });
        }

        void LateUpdate()
        {
            if (scope != null && !Current)
            {
                StopAllCoroutines();
                view.Close();
                previous.interactable = next.interactable = friend.interactable = play.interactable = false;
                progress.text = "계정 확인 필요";
                notice.text = "다시 로그인해 주세요.";
                pendingLeave = null;
                scope = null;
                return;
            }
            view?.Fit();
        }
    }
}
