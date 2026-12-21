using System;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;
using MyDefense.Battle.Runtime;

namespace MyDefense.Battle
{
    /// <summary>
    /// Production Battle entry point. Both peers may use auto mode: the first
    /// process becomes Host and subsequent processes fall back to Client.
    /// Role/session/user can be supplied through RuntimeEnvironmentConfig.
    /// </summary>
    public sealed class BattleAutoSessionStarter : MonoBehaviour
    {
        [SerializeField] private bool _startOnEnable = true;
        [SerializeField] private string _defaultSessionName = "MyDefense-Dev";

        private BattleRunnerLifecycle _lifecycle;
        private Task _startTask;
        private static AlphaBattleTicket _pending, _returned;
        private static AlphaBattleSession _active;
        private static string _returnStatus;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetLobbyTransfer()
        {
            _pending = _returned = null;
            _active = null;
            _returnStatus = null;
        }

        public static bool TryEnterFromLobby(string mapId, string battleSessionId, bool host, string requestId, out string error)
            => TryLoadBattle(mapId, battleSessionId, host, requestId, false, out error);

        public static bool TryResumeFromLobby(string mapId, string battleSessionId, string requestId, out string error)
            => TryLoadBattle(mapId, battleSessionId, false, requestId, true, out error);

        private static bool TryLoadBattle(string mapId, string battleSessionId, bool host, string requestId, bool resume, out string error)
        {
            error = "이미 전투로 이동 중입니다.";
            if (_pending != null || _active != null || _returned != null) return false;
            error = "로컬 개발 계정과 매칭 정보를 확인해 주세요.";
            if (!AlphaBattleTicket.TryCreate(mapId, battleSessionId, host, requestId, out var ticket, resume)) return false;
            error = "전투 또는 로비 씬을 불러올 수 없습니다.";
            if (!Application.CanStreamedLevelBeLoaded("Battle") || !Application.CanStreamedLevelBeLoaded("SampleScene")
                || SceneManager.GetActiveScene().name != "SampleScene") return false;
            _pending = ticket;
            try
            {
                if (SceneManager.LoadSceneAsync("Battle", LoadSceneMode.Single) != null)
                {
                    error = null;
                    return true;
                }
            }
            catch (Exception) { /* Leave the matching ticket with the lobby for cancellation. */ }
            _pending = null;
            return false;
        }

        public static bool TryTakeLobbyReturn(out string requestId, out string battleSessionId, out string mapId, out string status)
        {
            requestId = battleSessionId = mapId = status = null;
            var ticket = _returned;
            if (ticket == null || SceneManager.GetActiveScene().name != "SampleScene") return false;
            _returned = null;
            if (!ticket.IsCurrent) return false;
            requestId = ticket.RequestId;
            battleSessionId = ticket.Session;
            mapId = ticket.Map;
            status = _returnStatus;
            return true;
        }

        private void OnEnable()
        {
            if (_pending != null && gameObject.scene.name == "Battle")
            {
                var ticket = _pending;
                _pending = null;
                _active = new GameObject("AlphaBattleSession").AddComponent<AlphaBattleSession>();
                _active.Begin(ticket, GetComponent<BattleRunnerLifecycle>(), status =>
                {
                    _returned = ticket;
                    _returnStatus = status;
                    _active = null;
                });
                return;
            }
            if (_active != null || _returned != null) return;
            if (_startOnEnable)
                _startTask = StartSessionAsync();
        }

        private async Task StartSessionAsync()
        {
            _lifecycle = GetComponent<BattleRunnerLifecycle>()
                ?? FindFirstObjectByType<BattleRunnerLifecycle>();
            if (_lifecycle == null || _lifecycle.State != BattleRunnerLifecycleState.STOPPED)
                return;

            string sessionName = string.IsNullOrWhiteSpace(RuntimeEnvironmentConfig.FusionSessionName)
                ? _defaultSessionName
                : RuntimeEnvironmentConfig.FusionSessionName;
            string userId = RuntimeEnvironmentConfig.FusionUserId;
            if (string.IsNullOrWhiteSpace(userId))
                userId = $"peer-{System.Diagnostics.Process.GetCurrentProcess().Id}";

            string role = RuntimeEnvironmentConfig.FusionRole;
            switch (role)
            {
                case "host":
                    await _lifecycle.StartHostAsync(sessionName, userId);
                    break;
                case "client":
                    await _lifecycle.StartClientAsync(sessionName, userId);
                    break;
                default:
                    await _lifecycle.StartHostOrClientAsync(sessionName, userId);
                    break;
            }

            if (_lifecycle.State == BattleRunnerLifecycleState.RUNNING)
                Debug.Log($"[Fusion] 자동 세션 입장 완료: role={role}, session={sessionName}, user={userId}");
            else
                Debug.LogError($"[Fusion] 자동 세션 입장 실패: {_lifecycle.LastError}");
        }
    }
}
