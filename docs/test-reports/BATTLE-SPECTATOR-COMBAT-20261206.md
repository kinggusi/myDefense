# 관전·공격 연출과 전투 종료 검증

2026-12-06 · Battle 개인 브랜치 `feature/battle-lab-integration-20261203` · Windows · Unity 6000.3.4f1

작업 시작 시 원격 `dev`와 브랜치 기준은 `2990222d14e65bd54dd4729c5e8a729f1bc87657`였다. 이 기록의 Host와 Client는 한 PC의 서로 다른 플레이어 프로세스다. 두 대의 기기 및 두 담당자의 UI·난이도 인수는 별도다.

## 탈락 관전과 입력 — P0-4-6

390×844 해왕성 협동전에서 한쪽 필드가 몬스터 100마리에 도달하도록 실제 몬스터를 추가했다. 수정 전에는 관전 카메라가 첫 프레임에서 멈췄고, Client가 신화 합성 중 탈락하면 후보 선택창이 생존자 필드를 가렸다.

수정 후 두 방향 모두 생존자 필드 24칸이 보였고, 관전이 안정된 뒤 그 필드의 중심과 목표 화면 중심 사이 오차는 0px였다. 탈락자 화면은 신화 선택창을 닫고, 요청을 반복해도 보드·납치 횟수·지출이 유지됐다. 그 동안 생존자의 납치는 승인됐다. 필드나 카메라를 관리하던 HUD가 먼저 해제되는 경우, Daily 솔로, 두 참가자 모두 탈락하는 경우도 자동 회귀에 포함했다. 관전 관련 EditMode 119/119, 독립 코드 검토 통과. 원자료와 재현기는 `spectator/report.md`, `spectator/Watch-Spectator.ps1`에 있다.

최종 실행에서 Client 신화 선택 중 탈락은 `P1VAL-NEPTUNE-W079-b2eefda7bbca`에서 확인했다. 양측 탈락 방 `P1VAL-NEPTUNE-W079-961fe5750081`에서는 첫 번째 필드를 실제 100마리로 탈락시키고, 두 번째는 검증 도구에서 권위 Lane 탈락 처리를 호출했다. 양쪽 모두 FAILED 화면으로 돌아와 관전 타깃과 후보창이 사라졌다. 배양 구역 솔로 S1의 실제 FAILED에서도 P2 보드는 비활성, 관전 타깃은 0, 카메라 이동·회전·줌 변화는 0이었다.

## Client의 근거리 명중 효과 — P0-8

타깃 바로 앞에서 발사한 투사체는 두 Fusion 스냅샷 사이에 적중·소멸할 수 있다. 수정 전 통제 표본은 31발 모두 권위 명중과 Client 적중 통지를 관찰했지만, Client 화면에 적중 효과가 0건이었다. 기존 타격 통지에 발사 당시 Alien ID와 기본·특수 공격 구분을 실었다. 발사체를 보지 못한 Client도 세션과 대상 식별자를 검증한 뒤 그 대상의 화면 좌표에 적중 효과를 한 번만 재생한다. 비행 중 유닛을 교환해도 원래 발사자의 연출을 사용한다.

| 실제 Fusion 검증 | 결과 |
|---|---|
| 기본 및 개발용 외형, 유닛 1기·16기, 총 5방 | 권위 명중 716건, 측정 종료 전 Client 유효 통지 715건. 해당 715건 모두 스프라이트와 위치가 일치 |
| 위 실행의 초근거리 표본 | Client에서 비행 객체를 관측하지 못한 38건 모두 적중 효과 표시 |
| 측정 종료 후 3초 더 기다린 독립 3방 | 권위 명중 433건 모두 Client에서 세션·대상 NetworkId·런타임 ID 일치, 효과 433건. 오래된 세션 3건·다른 타깃 런타임 ID 3건은 효과 0건 |

첫 집계의 1건은 Host의 마지막 측정 틱에 발생했다. 그 건의 Client 최종 처리 결과는 미확인이다. 집중 EditMode 134/134, 발사·피해·골드 계약 및 기존 적중 구독자 호환성을 독립 검토했다. 원자료는 `pointblank/final/`과 `pointblank/diagnostic/`에 있다.

## 일반 유닛의 투사체 외형

관전 재현에서 일반 유닛 22의 탄이 타일만 한 흰 구체로 보였다. 실제 네트워크 투사체 프리팹의 기본 메시를 숨기고, 진행 방향으로 회전하는 청록색 에너지탄을 추가했다. 전용 외형이 준비된 투사체는 자체 연출을 표시한다. Fusion 컴포넌트와 SphereCollider를 수정 전 프리팹과 대조했다.

390×844 두 플레이어의 실제 전투에서 일반탄의 화면 폭은 각각 12.17px였다. 22번 유닛은 일반탄 스프라이트만, 29번 디아드는 전용 스프라이트만 켜졌고 양쪽 모두 흰 메시가 꺼졌다. 양쪽에서 일반탄 소멸도 확인했다. 원자료는 `spectator/runs/P1VAL-NEPTUNE-W079-2f2270bd4f11/`의 `host-dart.txt`와 `client-dart.txt`다.

일반탄 비교 스크린샷은 `spectator/runs/P1VAL-NEPTUNE-W079-45b9c24efbe8/host-dart-midflight.png` 및 `client-dart-midflight.png`에 있다. 같은 투사체 ID 1을 두 화면의 빈 타일 위에서 촬영했다.

## 신화 선택 중 재료 잠금과 해제 — P0-7-8

해왕성 W079 검증 방에서 Client 보드에 같은 종 레전더리 재료 2개만 고정 배치했다. 두 재료가 각각 적에게 발사한 뒤 Client가 일반 합성 RPC를 보냈다. 이후의 후보 생성·리롤·이동 요청·자동 선택·발사는 실제 전투 경로를 사용했다.

| 확인 지점 | Host와 Client 관측 |
|---|---|
| 합성 직후 | 후보 40·41·42, 소스 칸 비움, 대상 칸 잠금 |
| 무료 리롤 | 후보 45·46·29, 누적 지출 0 G |
| 유료 리롤 | 후보 37·38·39, 누적 지출 100 G |
| 한도 이후와 만료 | 추가 리롤과 잠긴 칸 이동을 요청해도 보드·지출 유지. 타이머 만료 후 첫 후보 37이 같은 칸에 신화로 생성 |
| 공격 | State Authority에서 합성 전 두 재료의 발사를 각각 확인. 잠금 중 발사 0건, 선택된 유닛의 후속 발사 확인 |

후보 번호는 해당 방에서 뽑힌 결과다. 이번 실행은 타이머 자동 선택을 검증했다. 계정별 해금 후보 목록과 후보 부족 시 처리 정책은 기존 대기 항목이다. 로컬 원자료는 `choice-boss/P1VAL-NEPTUNE-W079-8b80c12f76e5/`다.

**리롤 횟수는 기획과 실행값이 다르다.** 기획서와 마스터는 최대 3회로 적고 있다. 현재 `COOP_STANDARD` 데이터는 무료 1회·유료 1회(100 G)이며, 실제 세 번째 요청 후 후보·잔액이 유지됐다. 이 검증의 통과 범위는 현 데이터의 복제·지출·잠금·만료다. 세 번째 리롤 제공 여부와 비용은 User/System·기획이 확정해야 한다. [게임 기획](../00_GAME_DESIGN.md) · [현재 리롤 밸런스](../../Client/Assets/StreamingAssets/Balance/generated/mythic-choice-balance.json)

## 보스 도중 Client 프로세스 재접속 — P0-6·P0-9

실제 해왕성 W010에서 첫 Client가 보스를 확인하고 종료했다. Host가 슬롯 2의 연결 종료를 감지한 뒤 동일한 테스트 사용자로 새 프로세스를 연결했다. 보스에게 피해를 주지 않은 조건에서 처음 본 HP와 만료 틱을 비교했다.

| 항목 | 첫 Client | 복귀한 Client |
|---|---:|---:|
| 보스 런타임 ID / 종류 | 1 / WAVE_BOSS | 1 / WAVE_BOSS |
| 현재·최대 HP | 1,710 / 1,710 | 1,710 / 1,710 |
| 만료 틱 | 2,182 | 2,182 |
| 남은 시간 | 30초 | 23초 |

Host가 보관한 재접속 스냅샷의 행성·웨이브·보스 ID·HP·남은 시간도 실시간 상태와 일치했다. Host는 원래 만료 틱에 FAILED로 전환했고 복귀한 Client에서도 보스 소멸, FAILED, 남은 시간 0을 확인했다. 양쪽 예외 0건. 로컬 원자료는 `choice-boss/P1VAL-NEPTUNE-W010-b68e40513a39/`다.

## 120초 미복귀 참가자의 FAILED 정산

로컬 서버와 인메모리 DB를 따로 열고 두 일반 협동 참가자가 해왕성 W001에 입장했다. 첫 스폰 뒤 Client 프로세스가 종료됐다. Host가 관찰한 유예 만료 예정 틱과 최초 이탈 판정 틱이 모두 12,055였다. 직전에는 Client가 보상 자격을 유지했고, 만료 시점에 Client만 `abandoned=true`가 됐다.

Host가 정상 명령으로 필드의 적을 처치했다. W002에 실제 스폰과 미처치 적이 남은 시점에 개발용 종료 버튼과 같은 권위 경로로 FAILED를 확정했다. 서버는 W001 완료, W002 스폰 장부 2건·부분 처치 1건, 총 25킬·처치 골드 500을 승인했다. W001은 최소 보상 웨이브 10 미만이므로 두 참가자 모두 보상이 0이었다. 이 실행으로는 보상 구간에서 참가자별 금액 차이를 판정할 수 없다.

최초 `ACCEPTED`, 같은 요청 재전송 시 `alreadyProcessed=true`. 두 개발 계정의 퀘스트·업적 각 35개와 지갑이 유지됐다. 실제 요청 본문에서 `summaryHash` 속성을 제외하고 독립 계산한 SHA-256은 `e47672e9dffd07654c34b1356f90f785359fc986e71cb87f127cfef8d73969e7`로 Unity와 일치했다. 원자료는 `grace/GRACE-DEC06-17281e158d6e/summary-check.json`이다.

검증 원자료의 공통 위치는 저장소 루트의 `_localbuild/P2Validation/BattleFollowup_20261206/`다.

## 해왕성 W001~W080 실제 승리 정산

개발용 협동 세션에서 두 플레이어가 W001부터 시작했다. W034 직후 양쪽 Photon 로그에 `DisconnectByServerTimeout`이 기록됐다. 마지막 공통 표본은 완료 W034, 잔존 몬스터 0, 납치 횟수 145/120, 전투 골드 350/28,100이었다. Host는 로컬 State Authority로 계속 진행해 54분 32초에 W080을 클리어했다. Client의 마지막 관측은 W034다. 두 창이 끝까지 연결된 상태의 W080 검증은 미통과다.

격리 서버가 `VICTORY / NEPTUNE / finalWave=80`을 승인했다. 실제 처치 ID 5,096개가 모두 고유했고 일반 3,954마리, 정예 1,134마리, 보스 8마리가 서버 스폰 데이터와 일치했다. Support 516건, 처치 골드 합계 126,040, 미완료 웨이브 기록 0건이었다. 실제 요청 본문에서 독립 계산한 SHA-256은 `218a7776f72ed22c64d68b0f1326b935709c707206fc299f93be23b0495c092a`로 Unity 값과 일치했다.

| 실제 지급 | Host | 미복귀 Client |
|---|---:|---:|
| 골드 | 25,250 | 0 |
| 범용 조각 | 225 | 0 |
| 다이아 | 3,000 | 0 |

Client의 정산 상태는 `abandoned=true`였다. 동일 본문 재전송은 `alreadyProcessed=true`였고, 재전송 전후 두 지갑과 개발 계정의 Quest·업적 기록이 그대로였다. 개발 시작 골드로 자동 플레이했으므로 체감 난이도와 실제 2PC 연결 안정성은 별도 검증 항목이다. 원자료는 `fullmatch/BATTLE-DEC06-8b5f1c104a08/summary-check.json`이다.

장시간 실행의 연결 끊김 시각은 양쪽 Photon 진단상 23:03:41 KST였다. Host 로그는 이후 Cloud 재연결 실패와 신규 참가 불가를 기록했다. 해당 시각 전후의 Windows 네트워크 이벤트에서 단절의 원인을 확인하지 못했다.

## FROZEN 이동과 퍼펫티어 연출 회귀

Fusion 권위 틱에서 연속 측정한 FROZEN 적용 중 이동 거리는 3.204 / 4.531로 비교 대상의 70.7%였다. 해제 후에는 2.969 / 2.969로 같아졌다. 퍼펫티어 스킬은 쇼룸의 실제 프레임 갱신 경로에서 조종 실 9개가 보였다가 종료 시 0개, 재사용 시 9개로 돌아왔다. 관련 3개 테스트 모두 통과. 원자료는 `pointblank/timing/final-three.xml`이다.

## 198마리와 양쪽 48칸 부하 실측

해왕성 W079에서 두 피어 모두 몬스터 198마리를 동시에 10초 이상 관찰했고, 198마리의 생성과 소멸 ID가 일치했다. 양쪽 24칸씩 4종의 유닛을 배치하고, 각 플레이어가 0번과 23번 슬롯을 실제 교환한 뒤 복제된 두 보드의 48칸을 대조했다.

| 측정 항목 | Host·Client 결과 |
|---|---|
| 같은 권위 틱에서 비교한 몬스터 | 198마리·8,653표본. HP 차이 0, 최대 위치 차이 0.000762 월드 단위 |
| 공통 틱 구간의 발사 | 양쪽 475건. 투사체 ID·발사자·유닛·특수 여부·패턴 일치 |
| 화면에 표시한 명중 | Host 612건·Client 298건. 공통 298건의 발사자·유닛·특수 여부 일치 |
| 포탈 생성 연출 | Host 198회·Client 136회. 실제 몬스터는 양쪽 모두 198마리 생성·소멸 |

보드가 가득 찬 뒤 측정 단계에서 Client의 명중 연출 표본은 0건이다. 48칸 점유와 198마리 동시 관찰은 같은 실행에서 각각 확인했다. 최대 부하에서 모든 포탈·명중 이펙트가 양쪽에 표시된다는 조건은 미통과다. `-nographics` 캡처로는 시점·맵의 시각 품질을 판정할 수 없다. 원자료는 `pressure/runs/full48-stress198-r5/NEPTUNE/pressure-analysis.json`이다.

Host가 양수 피해를 적용한 612개 투사체와 Host의 명중 연출 기록은 1:1이었다. Client가 표시한 298개는 모두 이 집합에 포함됐고, 나머지 314개는 Client의 최종 표시 콜백에서 관측되지 않았다. 계측점이 수신 후 유효성 검사를 통과한 콜백에 있으므로 RPC 전달 여부와 표시 단계의 거부를 구분할 수 없다.

두 창 모두 유닛 배치 도중 적을 전부 처치했다. 다음 재현에서는 양쪽 48칸 및 슬롯 교환 승인을 먼저 확인한 뒤 적을 투입하고, 같은 투사체 ID로 RPC 수신 시점·표시 거부 사유·최종 명중을 각각 기록해야 한다. 장시간 연결은 같은 PC에서 다른 빌드나 검사를 돌리지 않는 조건으로 다시 측정한 뒤 실제 2PC에서 확인한다.

## 검증 빌드와 직접 확인하는 방법

23:57:55 KST에 최종 소스 Unity EditMode 전체 실행이 종료됐다. 1,275개 중 1,273개 통과, 2개 실패, 건너뜀 0. 이전 기준 실행과 실패한 테스트가 같았다.

| 실패한 기존 BalanceLab 테스트 | 실패 조건 |
|---|---|
| `RealProjectilesDealDamageAcrossFreshRepeatedSessions` | 앞선 테스트가 수정한 씬을 남겨 실험실의 미저장 씬 보호 검사에서 중단 |
| `LabUiLongUnbrokenPathsWrapWithoutLosingCharacters` | 배치 모드에서 Editor GUI 스타일 초기화 시 참조 예외 |

최종 전체 실행에서 근거리 명중 12/12, 관전 12/12, 일반탄 프리팹 4/4, HUD 28/28, 쇼룸 콘셉트 31/31, 쇼룸 Combat PlaySmoke 20/20이 통과했다. 전체 XML은 `regression-art-final/full.xml`이다.

Windows Development와 일반 Windows 빌드가 생성됐다. 일반 빌드의 씬은 `Battle.unity` 하나이며, 빌드 리포트에 일반탄 텍스처 `StandardPlasmaDart.png`(48.9 KB)가 들어 있다. 배포 패키지에서 개발용 장면과 측정용 스크립트 11종을 찾지 못했다. 이후 최종 테스트용 변경은 Editor·Development 쇼룸의 프레임 처리와 검증 코드에 한정됐다.

두 창을 직접 열려면 PowerShell에서 `& "C:\myDefense\_localbuild\P2Validation\BattleFollowup_20261206\Start-BattlePair.ps1" -Wave 79`를 실행한다. 새 검증 방의 Host에서 유닛을 준비하고 **Start P1 Wave**를 누른다. 9·10웨이브도 같은 방법으로 선택할 수 있다. 실제 휴대폰의 가독성·오디오와 별도 PC 간 연결은 직접 확인이 남았다.

## 수정 위치

| 구분 | 파일 및 변경 |
|---|---|
| 관전과 입력 | `BattleSpectatorCameraController.cs`, `BattleFieldFraming.cs`, `BattleHudPresentation.cs`, `FusionBattleUiController.cs`, `BattleWaveStateAuthority.cs` |
| 명중 연출 | `BattleProjectileNetworkState.cs`, `BattleProjectileSpawner.cs`, `BattleDevelopmentArtOverride.cs`, `BattleArtPresentationTests.cs`, `BattleImmediateImpactTests.cs` |
| 일반탄 | `BattleProjectile.prefab`, `BattleStandardProjectileView.cs`, `StandardPlasmaDart.png`, `BattleProjectilePrefabTests.cs` |
| 검사 시점 | `BattleShowroomConceptPreview.cs`, `BattleShowroomConceptTests.cs`, `BattleCanonicalMutationPlayTests.cs`. 쇼룸 테스트는 실제 표시 루틴을 지정한 경과시간으로 호출한다. FROZEN 테스트는 원래 감속·복원 허용치를 유지하고 권위 시뮬레이션의 연속 틱에서 이동거리를 측정한다. |
