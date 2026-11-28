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
    public static class BalanceLabSceneBuilder
    {
        [MenuItem("MyDefense/Balance Lab/실험실 생성 또는 갱신")]
        public static void Generate()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
                throw new InvalidOperationException("Play/Compile 종료 후 실행하세요.");
            var old = SceneManager.GetActiveScene();
            var targetOpen = SceneManager.GetSceneByPath(DevelopmentBalanceLab.ScenePath);
            if (targetOpen.IsValid() && targetOpen.isLoaded) throw new InvalidOperationException("실험실 Scene을 닫고 갱신하세요. 미저장 변경은 덮어쓰지 않습니다.");
            var source = SceneManager.GetSceneByPath(BattleShowroomScenes.Combat);
            bool opened = !source.IsValid() || !source.isLoaded;
            Scene target = default;
            if (opened) source = EditorSceneManager.OpenScene(BattleShowroomScenes.Combat, OpenSceneMode.Additive);
            try
            {
                if (source.isDirty) throw new InvalidOperationException("원본 Combat 쇼룸에 미저장 변경이 있습니다.");
                var roots = source.GetRootGameObjects();
                var combat = roots.SelectMany(r => r.GetComponentsInChildren<BattleShowroomCombat>(true)).Single();
                var combatData = new SerializedObject(combat);
                var template = combatData.FindProperty("_sessionTemplate").objectReferenceValue as GameObject;
                var probe = combatData.FindProperty("_probe").objectReferenceValue as BattleShowroomCombatProbe;
                if (template == null || probe == null) throw new InvalidOperationException("원본 쇼룸 세션/Probe가 누락되었습니다.");
                var probeData = new SerializedObject(probe);
                var alien = probeData.FindProperty("_alienUnit").objectReferenceValue as GameObject;
                var slotProperty = probeData.FindProperty("_boardSlots");
                var slots = Enumerable.Range(0, slotProperty.arraySize).Select(i => slotProperty.GetArrayElementAtIndex(i).vector3Value).ToArray();
                var executorData = new SerializedObject(template.GetComponent<BattleWaveExecutor>());
                var monster = executorData.FindProperty("_monsterPrefab").objectReferenceValue as GameObject;
                if (alien == null || monster == null || slots.Length != 24) throw new InvalidOperationException("실제 Prefab/24칸 참조를 확인하세요.");
                target = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
                foreach (GameObject root in roots)
                {
                    if (root == template || root.GetComponentInChildren<BattleShowroomCombat>(true) != null) continue;
                    var clone = UnityEngine.Object.Instantiate(root); clone.name = root.name;
                    SceneManager.MoveGameObjectToScene(clone, target);
                }
                var templateCopy = UnityEngine.Object.Instantiate(template); templateCopy.name = "Balance Lab Session Template";
                SceneManager.MoveGameObjectToScene(templateCopy, target);
                var lab = new GameObject("Balance Lab").AddComponent<DevelopmentBalanceLab>();
                SceneManager.MoveGameObjectToScene(lab.gameObject, target);
                lab.ConfigureForEditor(templateCopy, alien, monster, slots);
                UnitPresentationRegistrationWindow.EnsureFolder("Assets/Scenes/Tests/Battle");
                if (!EditorSceneManager.SaveScene(target, DevelopmentBalanceLab.ScenePath)) throw new InvalidOperationException("실험실 Scene 저장 실패");
            }
            finally
            {
                if (old.IsValid() && old.isLoaded) SceneManager.SetActiveScene(old);
                if (target.IsValid() && target.isLoaded) EditorSceneManager.CloseScene(target, true);
                if (opened && source.IsValid() && source.isLoaded) EditorSceneManager.CloseScene(source, true);
            }
        }
        [MenuItem("MyDefense/Balance Lab/실험실 열기")]
        public static void Open()
        {
            if (EditorApplication.isPlaying) { BattleShowroomScenes.OpenInPlayMode(DevelopmentBalanceLab.ScenePath); return; }
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) EditorSceneManager.OpenScene(DevelopmentBalanceLab.ScenePath);
        }
    }
    public sealed class BalanceLabBuildGuard : IProcessSceneWithReport
    {
        public int callbackOrder => 0;
        public void OnProcessScene(Scene scene, BuildReport report)
        {
            if (report != null && scene.path == DevelopmentBalanceLab.ScenePath && (report.summary.options & BuildOptions.Development) == 0)
                throw new BuildFailedException("Balance Lab is development-only and cannot ship in production.");
        }
    }
}
#endif
