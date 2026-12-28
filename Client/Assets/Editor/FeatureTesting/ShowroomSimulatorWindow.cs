using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MyDefense.Battle.Presentation;
using MyDefense.Battle.Showroom;
using UnityEditor;
using UnityEngine;

namespace MyDefenseGame.Editor
{
    public sealed class ShowroomSimulatorWindow : EditorWindow
    {
        const string Menu = "MyDefense/Balance Lab/성장 시뮬레이터";
        static readonly int[] Counts = {1,10,50,100};
        static readonly int[] Speeds = {1,2,4};
        static readonly string[] Tabs = {"전투 설정", "결과 분석", "실패 보드"};
        [SerializeField] ShowroomBatchOptions options = new();
        [SerializeField] int tab, target = 70;
        Vector2 scroll;
        readonly List<ShowroomTrialReport> history = new();
        ShowroomTrialReport selected;
        string message;
        [MenuItem(Menu)]
        public static void Open()
        {
            var w = GetWindow<ShowroomSimulatorWindow>("성장 시뮬레이터");
            w.minSize = new Vector2(435,425);
            w.Show();
        }

        void OnEnable()
        {
            Reload();
            EditorApplication.playModeStateChanged += OnPlay;
        }
        void OnDisable() => EditorApplication.playModeStateChanged -= OnPlay;
        void OnPlay(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredEditMode) Reload();
        }
        void OnInspectorUpdate()
        {
            if (ShowroomGrowthTrial.BatchRunning || running) Repaint();
            if (running && !ShowroomGrowthTrial.BatchRunning)
            {
                running = false;
                Reload();
                if (history.Count > 0 && tab == 0) tab = 1;
            }
        }
        bool running;
        void Reload()
        {
            history.Clear();
            history.AddRange(ShowroomTrialReport.History());
            selected = history.FirstOrDefault();
        }
        static string Map(string id)
        {
            var i = Array.IndexOf(BattleBalanceShowroomSettings.Maps,id);
            return i < 0 ? id : BattleBalanceShowroomSettings.MapNames[i];
        }
        static string Level(int value) => value == 0 ? "계정" : $"Lv.{value}";
        static void Heading(string title)
        {
            GUILayout.Space(7);
            EditorGUILayout.LabelField(title, EditorStyles.boldLabel);
        }
        static string Percent(float rate) => rate.ToString("P1");
        static void Bar(string text,float share)
        {
            var rect = EditorGUILayout.GetControlRect(false,20);
            EditorGUI.DrawRect(rect,new Color(.08f,.12f,.16f));
            var fill = rect; fill.width *= Mathf.Clamp01(share);
            EditorGUI.DrawRect(fill,new Color(.02f,.38f,.45f));
            GUI.Label(rect,"  " + text,EditorStyles.whiteLabel);
        }

        void OnGUI()
        {
            var sim = Application.isPlaying ? FindFirstObjectByType<BattleBalanceShowroom>() : null;
            bool ready = sim && sim.gameObject.scene.path == BattleBalanceShowroom.ScenePath && sim.Free
                && !sim.TrialFetching && !sim.GrowthTrialActive && !ShowroomGrowthTrial.Running;
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                GUILayout.Label("BALANCE   /   성장 실험",EditorStyles.boldLabel);
                GUILayout.FlexibleSpace();
                using (new EditorGUI.DisabledScope(ShowroomGrowthTrial.BatchRunning))
                    if (GUILayout.Button("기록 새로고침",EditorStyles.toolbarButton)) Reload();
                if (GUILayout.Button("저장 폴더",EditorStyles.toolbarButton))
                {
                    Directory.CreateDirectory(ShowroomTrialReport.Root);
                    EditorUtility.RevealInFinder(ShowroomTrialReport.Root);
                }
            }
            if (ShowroomGrowthTrial.BatchRunning)
            {
                running = true;
                EditorGUILayout.HelpBox(ShowroomGrowthTrial.BatchStatus,MessageType.Info);
                if (GUILayout.Button("반복 중단  ·  완료한 판은 유지",GUILayout.Height(28))) ShowroomGrowthTrial.StopBatch();
            }
            else if (!string.IsNullOrEmpty(ShowroomGrowthTrial.BatchStatus))
                EditorGUILayout.HelpBox(ShowroomGrowthTrial.BatchStatus,MessageType.None);
            if (!string.IsNullOrEmpty(message)) EditorGUILayout.HelpBox(message,MessageType.Warning);
            int next = GUILayout.Toolbar(tab,Tabs,GUILayout.Height(27));
            if (tab != next) { tab = next; scroll = default; message = null; }
            using (var view = new EditorGUILayout.ScrollViewScope(scroll))
            {
                scroll = view.scrollPosition;
                if (tab == 0) Setup(sim,ready);
                else if (history.Count == 0) EditorGUILayout.HelpBox("완료한 전투가 없습니다. 전투 설정에서 시작하세요.",MessageType.Info);
                else
                {
                    int index = Mathf.Max(0,history.IndexOf(selected));
                    selected = history[EditorGUILayout.Popup(index,history.Select(Label).ToArray())];
                    if (tab == 1) Analysis();
                    else Failures(ready);
                }
            }
        }
        static string Label(ShowroomTrialReport h) =>
            $"{Map(h.map)}  {Level(h.levels[0])} + {Level(h.levels[1])}  ·  {h.rounds.Count}판  ·  {h.id.Substring(0,Math.Min(h.id.Length,15))} UTC";

        void Setup(BattleBalanceShowroom sim, bool ready)
        {
            Heading("01    플레이어 조건");
            if (sim && sim.Settings != null)
            {
                var s = sim.Settings;
                EditorGUILayout.LabelField($"{Map(s.mapId)}  ·  2인 로컬 모의 전투  ·  시작 500 G");
                if (s.useGrowthProfiles)
                {
                    for (int p=1; p<=2; p++)
                    {
                        var profile = s.Growth(p);
                        EditorGUILayout.LabelField($"P{p}     {(profile.IsAccount ? "계정별 레벨" : Level(profile.level))}     /     신화 해금 {profile.unlockedMythicIds.Length}종");
                    }
                }
            }
            bool canStart = ready && sim.Settings.useGrowthProfiles && !sim.Settings.realRules;
            if (!canStart && !ShowroomGrowthTrial.BatchRunning)
                EditorGUILayout.HelpBox("실전형 쇼룸 Play → 자유 실험에서 성장 조건을 켜고 P1·P2를 설정하세요. 실제 레벨 수치 조회에는 로컬 서버가 필요합니다.",MessageType.Info);

            using (new EditorGUI.DisabledScope(ShowroomGrowthTrial.BatchRunning))
            {
                Heading("02    자동 플레이");
                options.runs = EditorGUILayout.IntPopup("반복",options.runs,new[]{"1판 · 점검","10판","50판","100판"},Counts);
                options.speed = EditorGUILayout.IntPopup("배속",options.speed,new[]{"1× 기준","2× 실험","4× 실험"},Speeds);
                options.compact = EditorGUILayout.Popup("웨이브 구성",options.compact ? 1 : 0,new[]{"정식 원본","단축안"}) == 1;
                options.resonance = EditorGUILayout.IntSlider("신화 공명 상한",options.resonance,0,5);
                options.autoInject = EditorGUILayout.Toggle("인젝터 사용",options.autoInject);
                options.autoFreeReroll = EditorGUILayout.ToggleLeft("신화 후보 3종 모두 미해금 시 무료 리롤 사용",options.autoFreeReroll);
                options.preserveEarlyDamage = EditorGUILayout.ToggleLeft("W10까지 화력 보존 · 빈칸이 있으면 노말·에픽 합성 보류",options.preserveEarlyDamage);
                options.autoMutate = EditorGUILayout.Toggle("순수 신화 변이 · 300 G",options.autoMutate);
                EditorGUILayout.HelpBox("W1부터 패배 또는 W80까지 자동 납치·합성합니다. 실제 전투 규칙상 같은 조건에서 납치 결과가 반복될 수 있습니다. 배속별 기록은 분리하며 계정 보상은 없습니다.",MessageType.None);
                using (new EditorGUI.DisabledScope(!canStart))
                {
                    var color = GUI.backgroundColor;
                    GUI.backgroundColor = new Color(.45f,1f,.95f);
                    bool start = GUILayout.Button($"{options.runs}판 시작   /   {options.speed}×",GUILayout.Height(36));
                    GUI.backgroundColor = color;
                    if (start && EditorUtility.DisplayDialog("성장 시뮬레이터",$"현재 임시 보드와 측정을 초기화하고 {options.runs}판을 진행할까요? 장시간 걸릴 수 있습니다.","시작","취소"))
                        StartTrial(sim);
                }
            }
        }

        void StartTrial(BattleBalanceShowroom sim)
        {
            try
            {
                message = null;
                var report = ShowroomTrialReport.Begin(sim.Settings,options);
                ShowroomGrowthTrial.StartBatch(options, result => {
                    report.Record(result);
                    if (!this) return;
                    history.RemoveAll(h => h.id == report.id);
                    history.Insert(0,report);
                    selected = report;
                });
                running = true;
            }
            catch (Exception ex) { message = ex.Message; }
        }

        void Analysis()
        {
            var h = selected;
            Heading($"{Map(h.map)}   /   {(h.options.compact ? "단축안" : "원본")}  ·  {h.options.speed}×  ·  공명 상한 {h.options.resonance}");
            EditorGUILayout.LabelField($"인젝터 {(h.options.autoInject ? "사용" : "미사용")}  /  골드 변이 {(h.options.autoMutate ? "사용" : "미사용")}  ·  {h.version}");
            EditorGUILayout.LabelField(h.options.autoFreeReroll ? "신화 후보 모두 미해금 시 무료 리롤 사용" : "무료 리롤 미사용");
            EditorGUILayout.LabelField(h.options.preserveEarlyDamage ? "W10까지 화력 보존 · 빈칸이 있으면 노말·에픽 합성 보류" : "초반 즉시 합성");
            Bar($"클리어  {h.rounds.Count(r=>r.clear)} / {h.rounds.Count}    {Percent(h.Rate)}",h.Rate);
            double wave = h.rounds.Average(r=>r.wave);
            Bar($"평균 도달  W{wave:F1}     평균 {h.rounds.Average(r=>r.seconds):N1}초",(float)wave/80);
            target = EditorGUILayout.IntSlider("목표 클리어율 (%)",target,1,100);
            var level = h.SuggestedLevel(history,target);
            EditorGUILayout.HelpBox(level == 0 ? "추천 보류 · 동일 조건, 양쪽 동일 레벨, 레벨당 10판 이상, 목표 달성이 필요합니다."
                : $"목표 달성 최저 실측 Lv.{level}  ·  양쪽 동일 레벨·동일 해금/전략의 기록만 비교",MessageType.Info);

            Heading("플레이어별 평균   /   1판");
            for (int p=0;p<2;p++)
            {
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    double cost = h.Average(r=>r.upgradeGold,p);
                    double total = h.Average(r=>r.spent,p);
                    var ids = h.levels[p] == 0 ? "계정" : h.ownership[p].Length==0 ? "없음" : h.ownership[p];
                    EditorGUILayout.LabelField($"P{p+1}    {Level(h.levels[p])}  ·  해금 ID {ids}",EditorStyles.wordWrappedLabel);
                    EditorGUILayout.LabelField($"납치 {h.Average(r=>r.kidnaps,p):F1}  ·  합성 {h.Average(r=>r.merges,p):F1}  ·  신화 생성 {h.Average(r=>r.mythics,p):F1}");
                    EditorGUILayout.LabelField($"무료 리롤 {h.Average(r=>r.freeRerolls,p):F1}회  ·  누적 {h.rounds.Sum(r=>r.freeRerolls[p])}회");
                    EditorGUILayout.LabelField($"인젝터 {h.Average(r=>r.injectors,p):F1}  ·  골드 변이 {h.Average(r=>r.mutations,p):F1}");
                    EditorGUILayout.LabelField($"획득 {h.Average(r=>r.earned,p):N0} G    소비 {total:N0} G    공명 {cost:N0} G");
                    var damage = h.rounds.Sum(r=>r.units.Where(u=>u.player==p+1).Sum(u=>u.damage));
                    EditorGUILayout.LabelField(total > 0 ? $"소비 100 G당 유효 피해  {damage*100/total/h.rounds.Count:N1}" : "소비 없음");
                }
            }
            Heading("공명 상한별 비교   /   같은 조건의 모든 판");
            foreach (var group in h.Upgrades(history))
            {
                var rate = (float)group.Count(r=>r.clear)/group.Count();
                Bar($"공명 {group.Key}   ·   {group.Count()}판   ·   평균 {group.Average(r=>r.upgradeGold.Sum()):N0} G    W{group.Average(r=>r.wave):F1}    {Percent(rate)}",rate);
            }
            Heading("유닛별 활동 DPS   /   팀 기여도");
            EditorGUILayout.LabelField("같은 종의 총 피해 ÷ 개체별 활동 시간 합계. 막대는 전체 유효 피해 중 비중입니다.", EditorStyles.wordWrappedMiniLabel);
            float team = h.Damage;
            foreach (var unit in h.Roster())
            {
                float share = team > 0 ? unit.damage/team : 0;
                string name = unit.alien <= 0 ? "귀속 미확정" : $"P{unit.player}   #{unit.alien} {BattleRosterArt.Label(unit.alien)}";
                Bar($"{name}     {unit.Dps:N1} DPS    ·    {Percent(share)}",share);
            }
        }

        void Failures(bool ready)
        {
            EditorGUILayout.HelpBox("실패 웨이브의 진입 보드로 1판만 다시 시작합니다. 적·탈락·쿨다운·난수는 초기화하며 통계에 포함하지 않습니다.",MessageType.Info);
            if (selected.rounds.All(r => r.clear)) EditorGUILayout.LabelField("실패한 판이 없습니다.");
            for (int i=0;i<selected.rounds.Count;i++)
            {
                var r = selected.rounds[i];
                if (r.clear) continue;
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label($"{i+1}회  /  W{r.wave}   ·   {r.seconds:N1}초    신화 {r.mythics.Sum()}기");
                    using (new EditorGUI.DisabledScope(!ready || !r.replayable))
                    {
                        if (!GUILayout.Button(r.replayable ? "보드 재현" : "기록 없음",GUILayout.Width(100))) continue;
                        if (!EditorUtility.DisplayDialog("실패 보드 재현","현재 임시 보드와 측정을 초기화할까요?","재현","취소")) continue;
                        try
                        {
                            var retry = selected.options.Copy();
                            retry.runs = 1; retry.speed = options.speed;
                            ShowroomGrowthTrial.StartBatch(retry,result => {
                                if (!this) return;
                                message = $"재전투 {(result.cleared ? "승리" : "패배")}  ·  W{result.reachedWave}  ·  {result.snapshot.seconds:N1}초 (통계 제외)";
                                Repaint();
                            },selected.LoadReplay(i));
                            message = null;
                        }
                        catch (Exception ex) { message = ex.Message; }
                    }
                }
            }
        }
    }
}
