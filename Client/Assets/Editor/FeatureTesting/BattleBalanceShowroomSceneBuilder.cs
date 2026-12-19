#if UNITY_EDITOR
using System;
using System.Linq;
using MyDefense.Battle;
using MyDefense.Battle.Showroom;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MyDefenseGame.Editor.FeatureTesting
{
    public static class BattleBalanceShowroomSceneBuilder
    {
        [MenuItem("MyDefense/Balance Lab/실전형 쇼룸 생성 또는 갱신")]
        public static void Generate()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) throw new InvalidOperationException("Play/Compile을 종료하세요.");
            if (SceneManager.GetSceneByPath(BattleBalanceShowroom.ScenePath).isLoaded) throw new InvalidOperationException("갱신할 쇼룸 씬을 닫아주세요.");
            Scene old = SceneManager.GetActiveScene(), target = default;
            Scene battle = SceneManager.GetSceneByPath("Assets/Scenes/Battle.unity"), combat = SceneManager.GetSceneByPath(BattleShowroomScenes.Combat);
            bool openedBattle = !battle.isLoaded, openedCombat = !combat.isLoaded;
            if (openedBattle) battle = EditorSceneManager.OpenScene("Assets/Scenes/Battle.unity", OpenSceneMode.Additive);
            if (openedCombat) combat = EditorSceneManager.OpenScene(BattleShowroomScenes.Combat, OpenSceneMode.Additive);
            try
            {
                if (battle.isDirty || combat.isDirty) throw new InvalidOperationException("원본 씬에 미저장 변경이 있습니다. 덮어쓰지 않습니다.");
                var combatController = combat.GetRootGameObjects().SelectMany(x => x.GetComponentsInChildren<BattleShowroomCombat>(true)).Single();
                var template = new SerializedObject(combatController).FindProperty("_sessionTemplate").objectReferenceValue as GameObject;
                if (template == null) throw new InvalidOperationException("실제 Battle 세션 템플릿이 없습니다.");
                target = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
                SceneManager.SetActiveScene(target);
                foreach (var root in battle.GetRootGameObjects())
                {
                    if (root.name != "Main Camera" && root.name != "Directional Light" && root.name != "Lab_Ground"
                        && root.name != "GridManager" && root.name != "EnemyGridParent" && root.name != "EventSystem") continue;
                    var clone = UnityEngine.Object.Instantiate(root); clone.name = root.name;
                    if (clone.name == "Main Camera")
                        foreach (var behavior in clone.GetComponents<MonoBehaviour>())
                            if (!(behavior is UnityEngine.EventSystems.PhysicsRaycaster)) UnityEngine.Object.DestroyImmediate(behavior);
                }
                var paths = combat.GetRootGameObjects().SingleOrDefault(x => x.name == "Battle Waypoints");
                if (paths == null) throw new InvalidOperationException("실제 Battle 이동 경로가 없습니다.");
                UnityEngine.Object.Instantiate(paths).name = paths.name;
                var copy = UnityEngine.Object.Instantiate(template); copy.name = "Balance Showroom Session Template"; copy.SetActive(false);
                var executor = new SerializedObject(copy.GetComponent<BattleWaveExecutor>());
                executor.FindProperty("_autoStartOnPlay").boolValue = false;
                executor.FindProperty("_continuousWaves").boolValue = false;
                executor.ApplyModifiedPropertiesWithoutUndo();
                var monster = executor.FindProperty("_monsterPrefab").objectReferenceValue as GameObject;
                var font = AssetDatabase.LoadAssetAtPath<Font>("Assets/Art/Battle/UI/Fonts/NotoSansKR-Medium.otf");
                var alien = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Units/AlienUnit.prefab");
                if (monster == null || font == null || alien == null) throw new InvalidOperationException("실제 유닛/몬스터 또는 한글 Font가 없습니다.");
                new GameObject("Battle Balance Showroom").AddComponent<BattleBalanceShowroom>().ConfigureForEditor(copy, monster, alien, font);
                if (!EditorSceneManager.SaveScene(target, BattleBalanceShowroom.ScenePath)) throw new InvalidOperationException("쇼룸 씬 저장 실패");
            }
            finally
            {
                if (old.IsValid() && old.isLoaded) SceneManager.SetActiveScene(old);
                if (target.IsValid() && target.isLoaded) EditorSceneManager.CloseScene(target, true);
                if (openedCombat && combat.isLoaded) EditorSceneManager.CloseScene(combat, true);
                if (openedBattle && battle.isLoaded) EditorSceneManager.CloseScene(battle, true);
            }
        }
        [MenuItem("MyDefense/Balance Lab/실전형 쇼룸 열기")]
        public static void Open()
        {
            if (EditorApplication.isPlaying) { BattleShowroomScenes.OpenInPlayMode(BattleBalanceShowroom.ScenePath); return; }
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(BattleBalanceShowroom.ScenePath) == null) Generate();
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) EditorSceneManager.OpenScene(BattleBalanceShowroom.ScenePath);
        }
    }
    public sealed class BattleBalanceShowroomBuildGuard : IProcessSceneWithReport
    {
        public int callbackOrder => 0;
        public void OnProcessScene(Scene scene, BuildReport report)
        {
            if (scene.path == BattleBalanceShowroom.ScenePath && report != null && (report.summary.options & BuildOptions.Development) == 0)
                throw new BuildFailedException("실전형 밸런스 쇼룸은 production 빌드에 포함할 수 없습니다.");
        }
    }
}
#endif
