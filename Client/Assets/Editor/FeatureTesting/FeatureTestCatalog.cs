using System;
using System.Collections.Generic;
using System.Linq;
using MyDefense.Battle.Showroom;
#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
#endif

namespace MyDefenseGame.Editor.FeatureTesting
{
    public enum FeatureTestType
    {
        EditMode,
        PlayMode,
        Scene,
        FusionTwoClient,
        FusionSolo
    }

    [Serializable]
    public sealed class FusionTwoClientLaunchProfile
    {
        public string SessionName { get; }
        public string HostUserId { get; }
        public string ClientUserId { get; }
        public string ScenePath { get; }
        public IReadOnlyDictionary<string, string> EnvironmentOverrides { get; }

        public FusionTwoClientLaunchProfile(
            string sessionName,
            string hostUserId,
            string clientUserId,
            string scenePath,
            IReadOnlyDictionary<string, string> environmentOverrides)
        {
            SessionName = sessionName;
            HostUserId = hostUserId;
            ClientUserId = clientUserId;
            ScenePath = scenePath;
            EnvironmentOverrides = environmentOverrides ?? new Dictionary<string, string>();
        }
    }

    [Serializable]
    public sealed class FeatureTestCase
    {
        public string TaskId { get; }
        public string Title { get; }
        public string Owner { get; }
        public string ScenePath { get; }
        public FeatureTestType TestType { get; }
        public IReadOnlyList<string> Preconditions { get; }
        public IReadOnlyList<string> ResetSteps { get; }
        public IReadOnlyList<string> AutomatedTests { get; }
        public IReadOnlyList<string> HumanChecklist { get; }
        public string ReportPath { get; }
        public FusionTwoClientLaunchProfile LaunchProfile { get; }

        public FeatureTestCase(
            string taskId,
            string title,
            string owner,
            string scenePath,
            FeatureTestType testType,
            IEnumerable<string> preconditions,
            IEnumerable<string> resetSteps,
            IEnumerable<string> automatedTests,
            IEnumerable<string> humanChecklist,
            string reportPath,
            FusionTwoClientLaunchProfile launchProfile = null)
        {
            TaskId = taskId;
            Title = title;
            Owner = owner;
            ScenePath = scenePath;
            TestType = testType;
            Preconditions = Copy(preconditions);
            ResetSteps = Copy(resetSteps);
            AutomatedTests = Copy(automatedTests);
            HumanChecklist = Copy(humanChecklist);
            ReportPath = reportPath;
            LaunchProfile = launchProfile;
        }

        private static IReadOnlyList<string> Copy(IEnumerable<string> values)
            => (values ?? Array.Empty<string>()).Where(value => value != null).ToArray();
    }

    public sealed class FeatureTestCatalog
    {
        public IReadOnlyList<FeatureTestCase> Cases { get; }

        public FeatureTestCatalog(IEnumerable<FeatureTestCase> cases)
        {
            Cases = (cases ?? Array.Empty<FeatureTestCase>()).Where(testCase => testCase != null).ToArray();
        }

        public static FeatureTestCatalog CreateDefault()
        {
            return new FeatureTestCatalog(new[]
            {
                Case("P0-11-SHOWROOM-BALANCE-V2", "실제 상·하 전투판 밸런스 쇼룸", "jjangash", BattleBalanceShowroom.ScenePath, FeatureTestType.FusionSolo,
                    "Editor/Development Fusion Single. 실제 레벨은 local/dev 서버. 본인 계정 수치 읽기 선택·정산 없음", "새 세션 준비: 보드/Gold/임시 수치 초기화", "BattleBalanceShowroomTests;BattleBalanceShowroomPlayTests;ShowroomWavePlanTests;ShowroomTrialReportTests;ShowroomBatchPlayTests", "P1·P2 성장 조건 → MyDefense / Balance Lab / 성장 시뮬레이터: 자동 반복·결과·실패 보드. 두 담당자 최종 인수", "docs/BALANCE_LAB_GUIDE.md"),
                Case("P0-11-SHOWROOM-BALANCE-LAB", "유닛 등록·DPS 밸런스 실험실", "jjangash", DevelopmentBalanceLab.ScenePath, FeatureTestType.FusionSolo,
                    "Editor/Development 전용 Fusion Single, 실제 레벨 조회는 loopback local/dev 서버. 실제 계정·보상 사용 안 함", "중단/Reset 또는 Play 재시작. 반복별 새 Runner·새 표적 사용", "BalanceLabTests;BalanceLabPlaySmokeTests;DevelopmentBalanceLabControllerTest", "실제/임시 능력치, HP·속도·수·간격, 10/30/60초·반복·중단·결과 저장, 신규 외형 등록 후 표시, 두 담당자 최종 인수", "docs/test-reports/P0-11-SHOWROOM-BALANCE-LAB.md"),
                Case("UI-MIDNIGHT", "Midnight 로비 표현·복귀 회귀", "jjangash", "Assets/Scenes/Tests/UserSystem/P2_06_01_Shop_Test.unity", FeatureTestType.EditMode,
                    "LobbyMidnightUiTests는 임시 GameObject만 사용; 표시 Scene은 기존 격리 상점 fixture, 신규 Scene 미생성", "Play 종료 후 Theme/Legacy (next Play); 계정 데이터·씬 저장 금지", "LobbyMidnightUiTests;LobbyFinalUiTests;ShopCatalogTests", "후속 SampleScene에서 3개 화면비·프로필 동일·5탭·팝업·스크롤·Legacy 복귀 확인", "docs/test-reports/UI-MIDNIGHT-2026-11-11.md"),
                Case("UI-UPGRADE-LAB", "SF 강화 연구실·서버 다음 스탯 표현", "jjangash", "Assets/Scenes/Tests/UserSystem/P2_06_01_Shop_Test.unity", FeatureTestType.EditMode,
                    "production 강화 prefab 복제와 NO HTTP preview; 실제 강화 요청 없음", "Tools/MyDefense/Upgrade Lab/Close Preview, Play 종료; 계정·재화·Scene 저장 금지", "UpgradeLabUiTests;AlienUpgradeFlowTests;LobbyMidnightSecondaryUiTests", "3화면비·기존 그림/fallback·실제 비용/다음 스탯·버튼 정상/누름/비활성·닫기; 실제 강화 소비 및 사람 인수 별도", "docs/test-reports/UI-UPGRADE-LAB-2026-11-12.md"),
                Case("UI-MIDNIGHT-SECONDARY", "Midnight 상세·교배·튜토리얼·인증 표현", "jjangash", "Assets/Scenes/Tests/AuthStartupUiTest.unity", FeatureTestType.EditMode,
                    "기존 Auth fixture 및 production View 복제, NO HTTP preview; 신규 Scene 미생성", "Play 종료, Auth preview 닫기; 계정·재화·Scene 저장 금지", "LobbyMidnightSecondaryUiTests;LobbyMidnightUiTests;AuthClientTests;TutorialClientTests;MythicBreedingClientContractTests", "상세/강화 비용·교배/조합표·튜토리얼 닫기·NO HTTP 로그인/로딩 preview·3화면비; 실제 강화/교배/연동은 별도 승인", "docs/test-reports/UI-MIDNIGHT-2026-11-11.md"),
                Case("UI-MIDNIGHT-SOCIAL", "Midnight 콘텐츠·클랜·퀘스트 표현", "jjangash", "Assets/Scenes/Tests/UserSystem/P3_01_03_Clan_Test.unity", FeatureTestType.EditMode,
                    "기존 Clan 격리 fixture 및 임시 GameObject/Quest prefab 복제 검사; 신규 Scene 미생성", "Play 종료 후 재실행; 실제 재화·클랜 데이터 변경 금지", "LobbyMidnightSocialUiTests;LobbyMidnightUiTests;ClanClientTests;QuestClientContractTests", "SampleScene 콘텐츠 준비중·클랜 목록/팝업·Quest3탭/닫기/스크롤·버튼 상태·3화면비; 실제 구매/가입확정은 별도 승인", "docs/test-reports/UI-MIDNIGHT-2026-11-11.md"),
                Case(BattleShowroomScenes.CharacterId, "Battle Showroom | Character", "kinggusi", BattleShowroomScenes.Character, FeatureTestType.Scene,
                    "Offline Editor or standalone Development build", "Reset or reopen the isolated scene", "BattleShowroomTests", "Alien ID, grade, level, Mutation appearance comparison, missing assets and camera", "docs/test-reports/BATTLE-SHOWROOM.md"),
                Case(BattleShowroomScenes.CombatId, "Battle Showroom | Combat", "kinggusi", BattleShowroomScenes.Combat, FeatureTestType.FusionSolo,
                    "Fusion Single State Authority, offline", "Reset and await a fresh session", "BattleShowroomTests", "Actual command request, authoritative result, board and Gold", "docs/test-reports/BATTLE-SHOWROOM.md"),
                Case(BattleShowroomScenes.ContentId, "Battle Showroom | Map & Content", "kinggusi", BattleShowroomScenes.Content, FeatureTestType.Scene,
                    "Canonical Balance and environment Profiles", "Reset or reopen the isolated scene", "BattleShowroomTests", "Planet and Daily layouts, viewpoint, lane and spawn order", "docs/test-reports/BATTLE-SHOWROOM.md"),
                Case("P3-1-3-CLAN", "클랜 검색·가입·역할 UI", "jjangash", "Assets/Scenes/Tests/UserSystem/P3_01_03_Clan_Test.unity", FeatureTestType.Scene,
                    "Editor UI-only fixture; NO HTTP/실제 재화 변경 없음", "Play 종료 후 재실행; 실제 계정 초기화 금지", "ClanClientTests;ClanServiceTest;ClanPersistenceConcurrencyTest", "미가입·신청·MEMBER/DEPUTY/LEADER·긴 목록·닫기·스크롤·재시도·화면비", "docs/test-reports/P3-1-3-CLAN-UI.md"),
                Case("P3-1-3-CLAN-HTTP", "클랜 격리 서버 HTTP UI", "jjangash", "Assets/Scenes/Tests/UserSystem/P3_01_03_Clan_Http_Test.unity", FeatureTestType.Scene,
                    "test-only ClanUiSmokeServer 18083; 임시 DB·3개 fixture 계정·메모리 AuthSession", "Play 종료/별도 테스트 서버 재시작; 개발 계정 DB·credential 접근 금지", "ClanClientTests;ClanServiceTest", "실제 UI HTTP 생성·가입·승인·위임·탈퇴·해산·골드 1회 차감; 프로필/다른 탭 회귀는 SampleScene 별도", "docs/test-reports/P3-1-3-CLAN-UI.md"),
                Case("P2-7-TUTORIAL", "튜토리얼 진행·보상 안내", "jjangash", "Assets/Scenes/Tests/UserSystem/P2_07_Tutorial_Test.unity", FeatureTestType.Scene,
                    "Editor UI-only fixture; NO HTTP/실제 보상, 연습 Adapter는 기본 미연결", "Play 종료 후 재실행; 계정 진행 초기화 금지", "TutorialClientTests;TutorialServiceTest;TutorialPersistenceTest", "선택 진입·닫기·재개·강화 비소비 안내·보상/교배 안내·미연결 표시, 실제 Battle 완료 E2E 별도", "docs/test-reports/P2-7-TUTORIAL.md"),
                Case("P2-6-1-SHOP", "상점 상품·구매·광고 새로고침", "jjangash", "Assets/Scenes/Tests/UserSystem/P2_06_01_Shop_Test.unity", FeatureTestType.Scene,
                    "UI-only fixture; API E2E는 별도 local 서버와 격리 계정", "Play 종료 후 재실행; 실제 계정 재화 초기화 금지", "ShopCatalogTests", "가격 확인·매진·스크롤·광고 완료/취소/실패; 실제 구매/동일 요청/재시작 복구 별도", "docs/test-reports/P2-6-1-SHOP.md"),
                Case("P2-6-1-SHOP-HTTP", "상점 격리 HTTP·JWT 재시도", "jjangash", "Assets/Scenes/Tests/UserSystem/P2_06_01_Shop_Http_Test.unity", FeatureTestType.Scene,
                    "Editor + test-only ShopUiSmokeServer 18084; 임시 H2/메모리 인증", "Play 종료 시 fixture pending 삭제; 서버 종료 시 임시 DB 폐기; 실제 계정 접근 금지", "ShopCatalogTests;AuthClientTests;ShopPersistenceRestartTest", "실제 상품 구매·할인·재료/일일 한도·광고 리롤·JWT 거부 뒤 동일 요청 재시도; Gacha 연출은 SampleScene 별도", "docs/test-reports/CLAN-SHOP-JWT-FOLLOWUP-2026-11-02.md"),
                Case("P1-5-7-AUTH", "계정 진입·로딩 UI", "jjangash", "Assets/Scenes/Tests/AuthStartupUiTest.unity", FeatureTestType.Scene,
                    "UI-only fixture; 실제 게스트 E2E는 SampleScene과 isolated local 서버", "Play 종료 후 재실행; 운영 credential 삭제 금지", "AuthClientTests;MobileCredentialStoreTests", "시작·복구·실패 재시도·화면 비율; 모바일 저장소 실기기 검증 및 Google/Apple 연동 별도", "docs/test-reports/AUTH-STARTUP-2026-09-18.md"),
                Case("P0-2-5", "Battle Session Adapter", "kinggusi", "Assets/Scenes/Battle.unity", FeatureTestType.FusionTwoClient,
                    "Photon App ID와 동일 Session", "Host/Client 종료 후 Scene 재로드", "BattleSceneSessionAdapterTests;BattleMatchStartCoordinatorTests;BattleHudPresentationTests;BattleBoardInteractionPresentationTests;BattlePresentationQualityTests;BattleMonsterPresentationTests", "Host/Client Session·필드·공용 Lane; 실제 Battle navy/cyan HUD의 800x960·960x540·1080x1920 및 safeArea; 실제 참가자 ID와 Monster수 별도 중앙정렬·복제 Wave/전투 Gold·painted 납치 CTA; 납치·변이·공명·3후보/리롤 명령 1회; 종료/관전/선택 잠금·HUD 뒤 드래그 차단·Dev drawer·Disable 복원; 실제종/등급 badge·CanMerge짝 강조·권위 승인 Merge FX1회/거절0회/후보선택 추가0회; 렌더만 이동하는드래그·Client 승인/거절대기·MSAA복원·상세SF행성; 실제 성공Spawn Portal→Normal/Elite/Boss 보행·HP·death fade·중복/latejoin FX방지·P2 remap/Daily P1 lane·전후프레임/조회횟수", "docs/test-reports/P0-2-5.md"),
                Case("P0-4-6", "탈락 관전 카메라", "kinggusi", "Assets/Scenes/Battle.unity", FeatureTestType.FusionTwoClient,
                    "2인 Battle Session", "Session 종료 및 Battle Scene 재로드", "BattleSpectatorCameraControllerTests", "탈락 후 상대 필드 관전·입력 차단·복귀", "docs/test-reports/P0-4-6.md"),
                Case("P0-5-1", "Networked in-game Gold", "jjangash", "Assets/Scenes/Battle.unity", FeatureTestType.FusionTwoClient,
                    "양쪽 테스트 계정 Gold 초기화", "Session 종료 및 Gold Fixture 초기화", "BattleWaveStateAuthorityTests", "양쪽 지갑 독립 차감·복제", "docs/test-reports/P0-5-1.md"),
                Case("P0-6", "Boss Timer·결과 전환", "jjangash", "Assets/Scenes/Battle.unity", FeatureTestType.FusionTwoClient,
                    "Boss Wave 진입 가능 상태", "Session 종료 및 Wave Fixture 초기화", "BattleWaveExecutorStateTests;BattleWaveStateAuthorityTests", "Boss 처치·시간초과·FAILED/CLEARED", "docs/test-reports/P0-6.md"),
                Case("P0-7", "Legendary Merge·Mythic 선택", "jjangash", "Assets/Scenes/Battle.unity", FeatureTestType.FusionTwoClient,
                    "Legendary 2개와 Mythic Pool", "보드 초기화 및 결과 상태 리셋", "BattleWaveStateAuthorityTests", "후보 3종·리롤·최종 선택·DNA 계승", "docs/test-reports/P0-7.md"),
                Case("P0-8", "Damage·Projectile·Kill", "kinggusi", "Assets/Scenes/Battle.unity", FeatureTestType.FusionTwoClient,
                    "Monster와 Projectile Prefab", "Session 종료 및 Combat Fixture 초기화", "BattleDamageContractTests;BattleProjectilePrefabTests;BattleProjectileSpawnTests", "권위 충돌·Damage·Kill/Support Kill", "docs/test-reports/P0-8.md"),
                Case("P0-9", "재접속·Snapshot 복구", "jjangash", "Assets/Scenes/Battle.unity", FeatureTestType.FusionTwoClient,
                    "재접속 가능한 2인 Session", "Session 종료 및 Snapshot Fixture 초기화", "BattleSceneSessionAdapterTests", "연결 종료·재접속·Board·Boss Timer 복구", "docs/test-reports/P0-9.md"),
                Case("P0-10", "Settlement Summary·전송", "jjangash", "Assets/Scenes/Battle.unity", FeatureTestType.FusionTwoClient,
                    "Spring Boot와 canonical manifest", "Session 종료 및 Settlement 테스트 데이터 정리", "BattleSettlementSummaryBuilderTests;BattleSettlementCoordinatorTests", "종료 Summary·HTTP 응답·재시도", "docs/test-reports/P0-10.md"),
                Case("P0-UI-LEGACY", "기존 단일 플레이 보드", "kinggusi", "Assets/Scenes/Tests/TestGameScene.unity", FeatureTestType.Scene,
                    "Legacy 테스트 Fixture", "Scene 종료 및 보드 상태 초기화", "", "드래그·빈 슬롯 이동·동일 유닛 머지", "docs/test-reports/P0-11-1.md"),
                Case("P0-NET-CONNECT", "Fusion 접속 Smoke Test", "jjangash", "Assets/Scenes/Tests/FusionConnectionTest.unity", FeatureTestType.FusionTwoClient,
                    "Photon App ID와 Host/Client 실행 파일", "두 프로세스 종료", "BattleRunnerLifecycleTests", "동일 Session Host/Client 입장", "docs/test-reports/P0-11-1.md"),
                Case("P1-1", "Mythic Mutation 활성화·재변이", "jjangash", "Assets/Scenes/Battle.unity", FeatureTestType.FusionTwoClient,
                    "순수·해금 Mythic과 충분한 개인 Gold", "Session 종료 및 보드 초기화", "BattleWaveStateAuthorityTests", "300G 활성화·단계별 재변이·현재 Mutation 제외·Injector 교체", "docs/P1_INTEGRATION_TEST_SCENARIO.md"),
                Case("P1-2", "Mutation 전투 효과", "kinggusi", "Assets/Scenes/Battle.unity", FeatureTestType.FusionTwoClient,
                    "8종 Mutation Mythic과 Monster/Boss", "Session 종료 및 Combat 상태 초기화", "BattleDamageContractTests", "광역·Boss·DOT·Slow·경제·도박·BLANK 효과", "docs/P1_INTEGRATION_TEST_SCENARIO.md"),
                Case("P1-3", "일반·신화 공명", "jjangash", "Assets/Scenes/Battle.unity", FeatureTestType.FusionTwoClient,
                    "Normal~Legendary와 Mythic, 충분한 개인 Gold", "Session 종료하여 공명 레벨 초기화", "BattleResonanceCalculatorTests;BattleWaveStateAuthorityTests", "등급별 공명 비용·공격 Snapshot 반영·재접속·전투 종료 초기화", "docs/P1_INTEGRATION_TEST_SCENARIO.md"),
                Case("P1-4", "행성·80 Wave·Boss", "kinggusi", "Assets/Scenes/Battle.unity", FeatureTestType.FusionTwoClient,
                    "canonical Planet/Wave/Spawn Balance", "Session 종료 및 Wave 초기화", "BattleCanonicalBalanceTests;BattleWaveExecutorStateTests", "9행성 배율·10 Wave 간격 Boss·BOSS_SHARED·SUN 난이도", "docs/P1_INTEGRATION_TEST_SCENARIO.md"),
                Case("P1-5", "Battle Settlement 보상 E2E", "jjangash", "Assets/Scenes/Battle.unity", FeatureTestType.FusionTwoClient,
                    "Spring Boot와 canonical manifest, 2인 종료 Summary", "Session 종료 및 Settlement 테스트 데이터 정리", "BattleSettlementCoordinatorTests;BattleSettlementEndToEndIntegrationTest", "승리·패배·관전·이탈 자격·멱등 보상", "docs/P1_INTEGRATION_TEST_SCENARIO.md"),
                Case("P2-1-2", "행성별 Planet Content", "kinggusi", "Assets/Scenes/Battle.unity", FeatureTestType.FusionTwoClient,
                    "canonical 9행성 Profile Catalog와 동일 mapId 2인 Session", "Session 종료 및 PlanetContentApplicator Clear", "PlanetContentCatalogTests;PlanetContentApplicatorTests;BattleWaveStateAuthorityTests", "Host/Client 동일 환경·공통 Board/Lane/Waypoint/Boss 유지", "docs/test-reports/P2-1-2.md"),
                Case("P2-2-2", "배양 구역 S1~S5 Solo Daily", "kinggusi", "Assets/Scenes/Battle.unity", FeatureTestType.FusionSolo,
                    "Development Build; local Spring; scripts/Start-P22Daily.ps1 -Content CULT -Stage 1 (S1~S5); 서버 Attack Snapshot GET와 빌드 manifest 일치",
                    "기존 창 종료 후 런처 재실행: 고유 P22-CULT-S{1..5} Session, dev-daily Host 1개; Result POST 없음",
                    "DailyCultivationBattleTests;DailyBattleContentTests;FeatureTestCatalogTests",
                    "Player 1 Kidnap·Merge·Gold·공격; Player 2 비활성; 3~7 Wave·120~240초; Boss 없음; 잔존 적 제거 후 CLEARED; 실패·재실행; 최종 Profile 비주얼",
                    "docs/test-reports/P2-2-2.md"),
                Case("P2-2-3", "변이 연구소 S1~S5 Solo Daily", "kinggusi", "Assets/Scenes/Battle.unity", FeatureTestType.FusionSolo,
                    "Development Build; local Spring; scripts/Start-P22Daily.ps1 -Content MUT -Stage 1 (S1~S5); 서버 Attack Snapshot GET와 빌드 manifest 일치",
                    "기존 창 종료 후 런처 재실행: 고유 P22-MUT-S{1..5} Session, dev-daily Host 1개; Result POST 없음",
                    "DailyCultivationBattleTests;DailyBattleContentTests;BattleShowroomCombatPlaySmokeTests.GiantSplash_;FeatureTestCatalogTests",
                    "Player 1 공격속도·공격력 감소 및 Wave 전환 복원; TOXIC·GIANT 파생 피해; 최종 Boss Player 1 Lane·처치; 3~7 Wave·120~240초; Player 2 비활성; 실패·재실행; 최종 Profile 비주얼",
                    "docs/test-reports/P2-2-3.md")
            });
        }

        private static FeatureTestCase Case(string taskId, string title, string owner, string scenePath, FeatureTestType testType,
            string precondition, string reset, string automated, string human, string report)
            => new FeatureTestCase(taskId, title, owner, scenePath, testType,
                new[] { precondition }, new[] { reset },
                string.IsNullOrWhiteSpace(automated) ? Array.Empty<string>() : automated.Split(';'),
                new[] { human }, report,
                testType == FeatureTestType.FusionTwoClient
                    ? new FusionTwoClientLaunchProfile(
                        "MyDefense-Dev",
                        "dev-host",
                        "dev-client",
                        scenePath,
                        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                        {
                            ["MYDEFENSE_FUSION_SESSION"] = "MyDefense-Dev",
                            ["MYDEFENSE_FUSION_ROLE"] = "host/client",
                            ["MYDEFENSE_FUSION_USER_ID"] = "dev-host/dev-client"
                        })
                    : null);
    }

    public static class FeatureTestCatalogValidator
    {
        public static IReadOnlyList<string> Validate(
            IEnumerable<FeatureTestCase> cases,
            Func<string, bool> sceneExists,
            IEnumerable<string> productionScenePaths)
        {
            var errors = new List<string>();
            var list = (cases ?? Array.Empty<FeatureTestCase>()).ToArray();
            var production = new HashSet<string>(productionScenePaths ?? Array.Empty<string>(), StringComparer.OrdinalIgnoreCase);

            if (list.Length == 0)
                errors.Add("Catalog must contain at least one test case.");

            foreach (var group in list.GroupBy(testCase => testCase.TaskId ?? string.Empty, StringComparer.OrdinalIgnoreCase))
            {
                if (string.IsNullOrWhiteSpace(group.Key))
                    errors.Add("Task ID must not be blank.");
                if (group.Count() > 1)
                    errors.Add($"Duplicate Task ID: {group.Key}");
            }

            foreach (var testCase in list)
            {
                if (string.IsNullOrWhiteSpace(testCase.Title) || string.IsNullOrWhiteSpace(testCase.Owner))
                    errors.Add($"{testCase.TaskId}: title and owner are required.");
                if (string.IsNullOrWhiteSpace(testCase.ScenePath))
                    errors.Add($"{testCase.TaskId}: scene path is required.");
                else
                {
                    if (sceneExists != null && !sceneExists(testCase.ScenePath))
                        errors.Add($"{testCase.TaskId}: missing Scene {testCase.ScenePath}");
                    bool usesDailyRuntimeScene = testCase.TestType == FeatureTestType.FusionSolo
                        && string.Equals(testCase.ScenePath, "Assets/Scenes/Battle.unity", StringComparison.Ordinal);
                    if (production.Contains(testCase.ScenePath)
                        && testCase.TestType != FeatureTestType.FusionTwoClient
                        && !usesDailyRuntimeScene)
                        errors.Add($"{testCase.TaskId}: test Scene must not be in Production Build Settings: {testCase.ScenePath}");
                }
                if (testCase.Preconditions.Count == 0 || testCase.ResetSteps.Count == 0 || testCase.HumanChecklist.Count == 0)
                    errors.Add($"{testCase.TaskId}: preconditions, reset steps, and human checklist are required.");
                if (string.IsNullOrWhiteSpace(testCase.ReportPath))
                    errors.Add($"{testCase.TaskId}: report path is required.");
                if (testCase.TestType == FeatureTestType.FusionTwoClient)
                {
                    var launch = testCase.LaunchProfile;
                    if (launch == null)
                        errors.Add($"{testCase.TaskId}: FusionTwoClient launch profile is required.");
                    else
                    {
                        if (string.IsNullOrWhiteSpace(launch.SessionName)
                            || string.IsNullOrWhiteSpace(launch.HostUserId)
                            || string.IsNullOrWhiteSpace(launch.ClientUserId))
                            errors.Add($"{testCase.TaskId}: FusionTwoClient session and both user IDs are required.");
                        if (!string.Equals(launch.ScenePath, testCase.ScenePath, StringComparison.OrdinalIgnoreCase))
                            errors.Add($"{testCase.TaskId}: launch scene must match catalog scene.");
                        if (launch.EnvironmentOverrides == null
                            || !launch.EnvironmentOverrides.ContainsKey("MYDEFENSE_FUSION_SESSION")
                            || !launch.EnvironmentOverrides.ContainsKey("MYDEFENSE_FUSION_ROLE")
                            || !launch.EnvironmentOverrides.ContainsKey("MYDEFENSE_FUSION_USER_ID"))
                            errors.Add($"{testCase.TaskId}: Fusion environment override keys are incomplete.");
                    }
                }
            }

            return errors;
        }

#if UNITY_EDITOR
        public static IReadOnlyList<string> ValidateDefaultForEditor()
        {
            var buildPaths = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path);
            return Validate(FeatureTestCatalog.CreateDefault().Cases,
                path => AssetDatabase.LoadAssetAtPath<SceneAsset>(path) != null,
                buildPaths);
        }
#endif
    }
}
