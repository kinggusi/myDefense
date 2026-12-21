#if DEVELOPMENT_BUILD && MYDEFENSE_ALPHA_SMOKE && UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using MyDefense.Auth;
using MyDefense.Battle;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MyDefense.FeatureTesting
{
    // Explicit test builds only. Optional partial defeat uses the existing authority
    // fixture after real kills. The driver never constructs a receipt or a reward.
    public sealed class AlphaLoopSmoke : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (!Environment.GetCommandLineArgs().Contains("-alphaLoopSmoke")
                || RuntimeEnvironmentConfig.EnvironmentName != "dev"
                || !(Environment.GetEnvironmentVariable("MYDEFENSE_AUTH_PROFILE") ?? "").StartsWith("alpha-smoke-", StringComparison.Ordinal)
                || !Uri.TryCreate(RuntimeEnvironmentConfig.ApiBaseUrl, UriKind.Absolute, out var url)
                || !url.IsLoopback || url.Port!=18379 || SceneManager.GetActiveScene().name != "SampleScene") return;
            var host = new GameObject(nameof(AlphaLoopSmoke));
            DontDestroyOnLoad(host);
            host.AddComponent<AlphaLoopSmoke>();
        }

        private static bool Press(Button b)
        {
            if (!b || !b.isActiveAndEnabled || !b.IsInteractable()) return false;
            Debug.Log("[AlphaSmoke] press " + b.name);
            b.onClick.Invoke();
            return true;
        }
        private static Button FindButton(string id) => FindObjectsByType<Button>(FindObjectsSortMode.None).FirstOrDefault(b=>b.name==id);

        private static void Capture(string path)
        {
            var camera = new GameObject("SmokeCamera").AddComponent<Camera>();
            camera.enabled = false;
            camera.orthographic = true;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            camera.transform.position = new Vector3(0, 0, -10);
            var rt = RenderTexture.GetTemporary(Screen.width, Screen.height, 24);
            var previous = RenderTexture.active;
            var texture = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            var canvases = FindObjectsByType<Canvas>(FindObjectsSortMode.None)
                .Where(c => c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay)
                .Select(c => (canvas:c, old:c.worldCamera)).ToArray();
            try
            {
                camera.targetTexture = rt;
                foreach (var item in canvases)
                {
                    item.canvas.renderMode = RenderMode.ScreenSpaceCamera;
                    item.canvas.worldCamera = camera;
                }
                Canvas.ForceUpdateCanvases();
                camera.Render();
                RenderTexture.active = rt;
                texture.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                System.IO.File.WriteAllBytes(path, texture.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = previous;
                camera.targetTexture = null;
                foreach (var item in canvases)
                {
                    item.canvas.worldCamera = item.old;
                    item.canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                }
                Canvas.ForceUpdateCanvases();
                RenderTexture.ReleaseTemporary(rt);
                Destroy(texture);
                Destroy(camera.gameObject);
            }
        }

        private IEnumerator Start()
        {
            var start = Time.realtimeSinceStartup;
            bool guest = false, queue = false, entered = false, wave = false, leaving = false;
            bool partialDefeat = Environment.GetCommandLineArgs().Contains("-alphaPartialDefeat");
            bool drop = Environment.GetCommandLineArgs().Contains("-alphaDrop");
            bool resume = Environment.GetCommandLineArgs().Contains("-alphaResume");
            bool restored = false, warned = false;
            string invite = Environment.GetEnvironmentVariable("MYDEFENSE_SMOKE_INVITE");
            bool create = invite == "CREATE";
            bool join = MyDefense.Lobby.AlphaLobbyContract.ValidCode(invite);
            bool shared = false;
            string prefix = create ? "host-" : "guest-";
            bool triggered = false;
            int summons = 0;
            float nextSummon = 0;
            int observedWave = 0;
            var wait = new WaitForSecondsRealtime(.4f);
            float logTime = 0;
            while (Time.realtimeSinceStartup - start < 235)
            {
                yield return wait;
                var scene = SceneManager.GetActiveScene().name;
                if (Time.realtimeSinceStartup > logTime)
                {
                    Debug.Log("[AlphaSmoke] " + scene + " " + string.Join(",",FindObjectsByType<Button>(FindObjectsSortMode.None)
                        .Where(b=>b.IsInteractable()).Select(b=>b.name).Distinct().Take(12)));
                    logTime = Time.realtimeSinceStartup + 10;
                }
                if (scene == "Battle")
                {
                    if (!entered) { entered = true; Debug.Log("[AlphaSmoke] Battle"); }
                    var authority = FindFirstObjectByType<BattleWaveStateAuthority>();
                    if (authority && authority.IsSpawnedForAccess && authority.CurrentWave > 0)
                    {
                        if (observedWave != authority.CurrentWave)
                        {
                            wave = true;
                            observedWave = authority.CurrentWave;
                            Debug.Log("[AlphaSmoke] wave " + observedWave);
                        }
                        if (!warned && authority.GetNoUnitWarningSeconds() > 0)
                        {
                            warned = true;
                            Debug.Log("[AlphaSmoke] empty warning " + authority.GetNoUnitWarningSeconds());
                        }
                        if ((drop || resume) && !restored && authority.Alpha?.IsRegistered == true && !authority.HasStateAuthority)
                        {
                            if (drop && summons == 0 && Press(FindButton("Kidnap"))) summons++;
                            if (!authority.IsBoardOccupied(2, 0)) continue;
                            Debug.Log($"[AlphaSmoke] slot2 alien={authority.GetBoardAlienId(2, 0)} spent={authority.GetInGameGoldSpentForPlayerSlot(2)}");
                            if (drop) { Application.Quit(0); yield break; }
                            restored = true;
                        }
                        if (partialDefeat && (!resume || restored) && !triggered && authority.MatchState == MyDefense.Shared.Contracts.MatchState.RUNNING)
                        {
                            if (summons < 5 && Time.realtimeSinceStartup >= nextSummon && Press(FindButton("Kidnap")))
                            {
                                summons++;
                                nextSummon = Time.realtimeSinceStartup + 1.5f;
                            }
                            if (authority.HasStateAuthority && observedWave >= 2
                                && authority.IsBoardOccupied(2, 1)
                                && authority.TryForceDevelopmentPartialSettlementFailure(out _))
                            {
                                triggered = true;
                                Debug.Log("[AlphaSmoke] development partial defeat after wave 1");
                            }
                        }
                    }
                    var primary = FindButton("Primary");
                    if (!leaving && primary && primary.IsInteractable())
                    {
                        var label = primary.GetComponentInChildren<Text>()?.text;
                        if (label == "결과 확인" || label == "로비로") leaving = Press(primary);
                        else if (label == "정산 재시도") { Debug.LogError("[AlphaSmoke] settlement failed"); break; }
                    }
                    continue;
                }
                if (scene != "SampleScene") continue;
                if (entered)
                {
                    if (!wave) break;
                    if (GameObject.Find("AlphaBattleResultAccepted") != null)
                    {
                        Debug.Log("[AlphaSmoke] PASS: wave, return, approved receipt");
                        if (create || join)
                        {
                            Capture(prefix + "result.png");
                            yield return wait;
                            Press(FindButton("AlphaResultClose"));
                            yield return wait;
                            Capture(prefix + "returned.png");
                        }
                        yield return new WaitForSecondsRealtime(.8f);
                        Application.Quit(0);
                        yield break;
                    }
                    continue;
                }
                var login = FindFirstObjectByType<AuthStartupView>();
                if (login) { if (!guest) guest = Press(login.startButton); continue; }
                if (!AuthSession.Instance || !AuthSession.Instance.IsAuthenticated || !AuthSession.Instance.User.isGuest) continue;
                if (resume)
                {
                    if (!queue) queue = Press(FindButton("AlphaResume"));
                    continue;
                }
                if (!create && !join)
                {
                    if (!queue) queue = Press(FindButton("MidnightBattleUnavailable"));
                    continue;
                }
                if (!queue && FindButton("AlphaFriendMatch")?.IsInteractable() == true)
                {
                    Capture(prefix + "main.png");
                    yield return wait;
                    if (!Press(FindButton("AlphaNextPlanet"))) break;
                    yield return wait;
                    Capture(prefix + "next.png");
                    yield return wait;
                    if (!Press(FindButton("AlphaPreviousPlanet")) || !Press(FindButton("AlphaFriendMatch"))) break;
                    yield return wait;
                    Capture(prefix + "invite.png");
                    yield return wait;
                    if (join) GameObject.Find("AlphaInviteCode").GetComponent<InputField>().text = invite;
                    queue = Press(FindButton(create ? "AlphaCreate" : "AlphaJoin"));
                    if (!queue) break;
                }
                if (create && queue && !shared)
                {
                    var detail = GameObject.Find("AlphaBattleModal/SafeArea/Panel/Detail")?.GetComponent<Text>();
                    string code = detail?.text?.Split('\n')[0].Split(' ').Last();
                    if (!MyDefense.Lobby.AlphaLobbyContract.ValidCode(code)) continue;
                    // Test-only local handoff for an isolated pair, not the player log.
                    System.IO.File.WriteAllText("smoke-invite.txt", code);
                    shared = true;
                }
            }
            Debug.LogError("[AlphaSmoke] incomplete");
            Application.Quit(2);
        }
    }
}
#endif
