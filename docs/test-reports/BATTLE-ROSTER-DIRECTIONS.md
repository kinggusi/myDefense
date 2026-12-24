# 전투 캐릭터 36종의 방향별 대기와 공격

2026-12-21 · 기준 `origin/dev`의 `a597979` · `feature/battle-roster-directions`

## 2026-12-24 · B17 전투 HUD와 한글 레터링

`feature/battle-roster-directions`의 `6dbd906`과 로컬 변경을 기준으로 Battle 화면을 수정했다. 맵, 유닛 원화, 피해 계산, 재화 차감, 합성 규칙, 서버와 네트워크 계약은 그대로다.

- 상단 B안은 양쪽 플레이어의 ID·몬스터 수·20칸 게이지와 중앙 행성·웨이브·진행 상태를 한 프레임에 표시한다. 기존 복제 수치와 필드 경고 기준을 따르며 관전·탈락·솔로 상태를 구분한다.
- 하단 A안은 선택된 유닛의 이름·등급·DNA와 합성 상태를 표시한다. 활성 변이는 현재 전투 설정의 대표 효과를 최대 두 개 보여준다. 합성 가능 문구에만 금색 화살표를 붙이고, 단독 거절 메시지는 한 줄 전체를 사용한다. 선택 전후 보드 위치는 고정한다.
- 2안의 원본 레터링으로 만든 전용 부분 글꼴을 ‘왹져 납치’(첫 글자 U+C679), 생체변이, 강화, 웨이브, 해왕성, 보유 골드에 썼다. 사용자 ID·유닛명·다른 행성과 가변 설명은 기존 본문 글꼴을 사용한다.
- 구현 파일은 `BattleHudPresentation`, `BattleHudMeter`, `BattleHudLayout`, `BattleBoardInteractionPresentation`, `FusionBattleUiController`, `BattleHudTextureImporter` 및 HUD·보드 상호작용 테스트 두 개다. 리소스는 `Resources/Battle/Presentation`의 `HudCommandBridge.png`, `HudDnaPanel.png`, `HudMerge.png`, `HudWallet.png`, `WakjeoDisplay.ttf`와 Unity가 생성한 메타데이터다.

### 자동 검사와 확인 범위

Unity MCP는 연결되지 않아 Unity 6000.3.4f1 분리 프로젝트에서 실행했다. 로컬 검사 루트는 `_localbuild/P2Validation/BattlePerfW079-20261220`이다.

- 초기 검사에서 NUnit 문법과 구분점 기대값을 수정했다. 글자 메시 검사를 추가해 가로 844×390, 960×540에서 몬스터 수가 사라지는 현상을 발견하고 두 행의 높이를 조정했다. 최종 `B17Hud05/tests.xml` 기준 관련 EditMode 검사 319개가 모두 통과했다. 독립 검토에서 발견된 아이콘 메타데이터 차이는 Unity가 가져오기를 끝낸 파일로 동기화했고, 작업본과 검증본 26개 파일의 해시가 일치했다.
- `B17Probe02`로 390×844 Windows 개발 플레이어 두 개를 음소거해 자동 검증했다. `BattlePairRuns/P1VAL-NEPTUNE-W079-75322b649895`에 캡처와 실행 기록이 있다. 두 플레이어가 캐논을 선택했을 때 ‘비만 DNA’, 사거리 +15%, 공격속도 -20%, 합성 가능 1과 금색 화살표가 표시됐다. 노말 합성 후 DNA가 유지됐고, 신화 선택 후보는 호스트 29·30·31, 클라이언트 31·32·33이었다. 각자 첫 후보를 선택한 후 양쪽 보드의 비만 DNA 계승을 확인했다.
- 해왕성 79웨이브 시작 후 두 창에서 모두 각 필드 2/100과 선택된 신화의 ‘최고 등급’을 확인했다. `AnalyzeWindows.py`로 양쪽 기록을 읽었다. 전투 약 5.6~5.8초 중 2.7~3.8초 구간에 250ms가 넘는 프레임 간격이 호스트 3회, 클라이언트 2회 있었다. 최장 간격은 각각 607ms, 870ms였다. 자동 캡처 시점과 겹치며 원인은 확정하지 않았다. 이 세션은 UI 확인용으로, 지속 성능이나 79웨이브 클리어를 검증하지 않았다.
- `B17Manual01` 빌드 및 고정 실행 경로 설치 후 `./scripts/Start-BattlePair.ps1 -CheckOnly -MythicFixture`로 1웨이브 구성을 확인했다. 수동 실행용에는 자동 보드 배치, 자동 입력, 테스트 음소거가 없고 새 HUD 구현이 포함돼 있다. 수동 재현은 해당 브랜치 루트에서 `./scripts/Start-BattlePair.ps1 -MythicFixture`를 사용한다.

**직접 조작 검증 대기**. jjangash·kinggusi의 조작 확인과 모바일 실기에서의 가독성, 터치 및 성능 점검이 남았다.

## 2026-12-24 · 비만 체형과 신화 합성 재검증

`feature/battle-roster-directions`의 `6dbd906`에 로컬 변경을 더한 상태다. 아래 12월 23일 B14의 주사위 표시와 실행 방법은 이전 기록이다.

### 외형과 범위

- 리프리·캐논·트윈블레이드의 비만은 배와 몸통이 둥글어진 전용 대기·공격 원화를 사용한다. 각 동작은 정면·측면·후면을 갖추고 좌측은 우측을 반전한다. 다른 종에는 발 위치와 머리 윤곽을 유지하며 몸통을 넓히는 공통 변형을 적용한다. 거대화는 몸 전체를 키운다. 비만 주사위를 제거하고 바닥 광량을 낮췄다.
- 변경 파일은 `BattleMutationAppearance.cs`, `BattleUnitRelief.shader`, `BattleRosterArt.cs`, `DnaOrbit.shader`, `Plump.png`, `PlumpStrike.png`와 Unity 생성 메타데이터, `BattleRosterPresentationTests.cs`다. 피해·합성·신화 해금·서버 계약은 유지했다. 폰트와 행성별 적은 검토용 시안이다.

### 실행과 결과

Unity 6000.3.4f1의 분리된 검증 프로젝트를 사용했다. Unity MCP는 연결되지 않았다. 아래 빌드와 자동 검증 파일은 로컬 `_localbuild/P2Validation/BattlePerfW079-20261220`에 있다.

- 첫 EditMode 실행 B16Body01에서 공유 자세 캐시 검사 한 건이 실패했다. 외형 검사에서 사용한 디아드의 캐시 참조를 해제하고 B16Body02에서 프로젝트 관련 검사 273건과 캡처용 검사 1건이 모두 통과했다. 독립 읽기 전용 검토를 통과했다.
- Windows 개발 빌드 B16Probe01로 `Battle.unity` 두 창을 띄웠다. 해왕성 79웨이브 검증 세션의 웨이브 시작 전 보드에서 양쪽에 유닛 17기와 비만 인젝터 3개씩을 설정했다. 자동 입력으로 각각 17→14, 18→15, 19→16 주입과 14→2 노말 합성, 15→10 레전더리 합성을 요청했다. 드래그는 실제 포인터 처리 경로를 사용했다. 선택은 요청 API를 호출했다.
- `BattlePairRuns/P1VAL-NEPTUNE-W079-2afb03474da2`에서 신화 6종 해금 시 양쪽 모두 노말 합성 후 비만 DNA를 유지했다. 캐논 두 기를 합성해 서로 다른 후보 32·33·34를 확인했고 32 선택 후 비만 DNA가 계승됐다.
- 미해금 첫 실행 `412a13e96a5b`에서는 Client가 1초 후 거부 상태 검사에 실패했다. 빌드 종료 후 같은 검사를 재실행한 `BattlePairRuns/P1VAL-NEPTUNE-W079-c4f5e4b932d4`에서 양쪽 모두 후보 0종으로 거부됐고 캐논 두 기와 DNA가 보존됐다. 합성 대기 표시도 해제됐다. 첫 실행의 지연 원인은 확정하지 않았다.
- 이전 B14 실행기는 신화 해금 목록을 제공하지 않는 구버전 서버를 참조했다. 재현에는 현행 서버와 `./scripts/Start-BattlePair.ps1 -MythicFixture`를 사용한다. 이 옵션은 일회용 검증 계정에만 신화 6종을 준비한다. 옵션을 빼고 새 검증 서버에서 실행하면 미해금 상태를 확인할 수 있다.
- 검증 후 수동용 B16Manual01 빌드로 교체하고 `-CheckOnly -MythicFixture`로 실행 구성을 확인했다. 자동 입력과 자동 보드 배치는 수동용에 없다.

상태는 직접 조작 검증 대기다. jjangash·kinggusi의 확인, 실제 웨이브 전투 중 조작과 재접속, 모바일 성능은 이번 검사에서 다루지 않았다.

## 2026-12-23 · 노말·레전더리 14종과 변이 외형

노말 7종(ID 22~28)과 레전더리 7종(ID 1~7)을 실제 전투의 종 ID에 연결했다. 정면·우측·후면의 대기 원화 42컷과 공격 원화 42컷을 사용한다. 왼쪽은 우측 원화를 반전한다. 발사 이벤트를 받으면 종마다 다른 준비·타격·복귀 동작을 재생한다. 유닛의 물리 크기, 사거리, 피해, 합성, 인젝터 사용 조건과 네트워크 판정은 유지한다.

| DNA | 화면에서 확인할 특징 |
| --- | --- |
| GIANT | 몸통과 배가 커진다. 리프리는 껍질이 벌어지고 캐논은 집게와 포신이 커진다. |
| TOXIC | 보라색 독방울이 달린다. 리프리는 잎 끝에서 독이 흐르고 캐논은 포신에 독액이 찬다. |
| FROZEN | 얼음 결정이 자란다. 리프리는 잎과 껍질, 캐논은 포신과 집게에 얼음이 생긴다. |
| BERSERK / SWIFT | 각각 붉은 뿔과 청록색 날개가 생긴다. 측면에선 가까운 날개를 몸 위에 그린다. |
| GREEDY / OBESE / BLANK | 각각 금화·주머니, 옆으로 넓어진 체형과 주사위, 처진 자세와 땀방울을 표시한다. BLANK는 테스트용 인젝터 목록에서 제외했다. |

리프리와 캐논의 GIANT·TOXIC·FROZEN은 변이별 전용 대기·공격 원화를 쓴다. 나머지는 기존 체형에 부위 원화와 체형 변화를 조합한다. 효과 해제 시 기본형으로 돌아간다. 다른 등급의 기본 원화는 유지했다.

변경 대상은 `Client/Assets/Resources/Battle/Roster`의 Normal·Legend 계열, Frost·FrostStrike·Grafts, `Client/Assets/Scripts/Battle/Presentation`의 BattleRosterArt, BattleRosterMotion, BattleSpriteArt, BattleUnitArtView, BattleUnitRelief, BattleMutationAppearance, MutationAuraView, `Client/Assets/Editor/Tests/BattleRosterPresentationTests.cs`다. Unity 6000.3.4f1에서 신규 에셋의 메타데이터를 생성했다.

관련 EditMode 검증은 `B14Test02/tests.xml`에서 228건 모두 통과했다. 독립 검토에서 실리의 측면 날개가 등껍질에 가리는 점을 발견해 가시성을 수정하고 회귀 검사를 추가했다. jjangash·kinggusi의 직접 조작 확인과 모바일 메모리·프레임 측정은 대기 중이다.

### 두 창으로 다시 확인하기

1. 이 PC의 검증 폴더 `_localbuild/P2Validation/BattlePerfW079-20261220`에서 `./Show-B14-final.ps1`을 실행한다. 두 창이 이미 열려 있다면 그 세션을 사용한다. Unity 6000.3.4f1의 Windows 개발 빌드 `B14Play02`와 일회용 로컬 서버를 사용한다. 보드 초기화 코드는 검증 사본에만 들어 있다.
2. Host 보드에는 14종 기본형과 리프리·캐논 3가지 변이형을 각각 배치했다. Client 보드에는 14종에 7가지 DNA를 적용했다. 양쪽의 인젝터 3개는 GIANT, TOXIC, FROZEN 순이다. 아래쪽 내 필드에서 원하는 유닛에 끌어 적용하고 상대 창에 같은 결과가 나오는지 확인한다.
3. Host의 `Show P1 Fixture`에서 `Start P1 Wave 079 (Host only)`를 누른다. 양쪽 화면의 공격 방향과 베기·포신 반동·촉수 동작을 비교한다. 해왕성 79웨이브 단독 검증이며 창 두 개를 닫으면 검증 서버가 종료된다.

실행한 세션은 `BattlePairRuns/P1VAL-NEPTUNE-W079-2e2908ebfd37`이다. `host-window-B14.png`와 `client-window-B14.png`에서 390×844 양쪽 화면을 확인했다. 양쪽 로그에서 ID 1~7과 22~28, 본체 34개, 인젝터 6개가 일치했다. 최초 화면에서 대기시켰으므로 이 기록은 시작 후 실전 공격·인젝터 수동 조작의 통과 판정에 사용하지 않는다.

## 2026-12-23 · DNA 오라와 21종 기본 공격

기준은 `feature/battle-roster-directions`의 `6dbd906`에 이번 로컬 변경을 더한 상태다. **PM 판정은 수동 검증 대기**다.

### 적용 내용과 변경 파일

- `Client/Assets/Scripts/Battle/Presentation/MutationAuraView.cs`와 `Client/Assets/Resources/Battle/Presentation/Mutation/DnaOrbit.shader`에서 변이 8종에 발밑 고리와 양옆으로 올라오는 빛을 적용했다. 봉인·해제와 상태 재수신 시 기존 표시가 중복되지 않는지 검사했다.
- 같은 전투 표시 폴더의 `BattleDevelopmentArtOverride.cs`, `BattlePaintedProjectileView.cs`, `BattleRosterProjectileStyle.cs`와 리소스의 `RosterShot.shader`에서 노말·에픽·유니크 21종의 발사·비행·명중 연출을 구분했다. 기존 이펙트 18프레임을 조합한다. 피해량, 사거리, 공격 주기, 명중 판정, Fusion 권한과 서버 계약은 그대로다.
- `Client/Assets/Editor/Tests`의 `BattleInjectorPresentationTests.cs`, `BattleRosterProjectileTests.cs`와 새 에셋의 Unity 임포트 메타데이터를 포함한다. `scripts/qa/battle-hit-trace`의 `hook-sources.json`과 `unity-hooks.patch`는 현 소스의 해시와 계측 위치에 맞췄다.
- 노말 7종, 레전더리 7종, 적 3종의 현재 색상과 A·B안은 별도 검증 사본에서 렌더링했다. 로컬 `BattlePerfW079-20261220/PaletteReview`에 방향별 비교 화면을 보관했다. 플레이어의 캐릭터와 적 원화 및 색상은 변경하지 않았다.

### 검증과 재현

1. Unity 6000.3.4f1 Windows 개발 빌드 성공. `Orbit03/tests.xml`의 관련 EditMode 228건이 모두 통과했다. 프로젝트 검사 227건과 임시 시안 렌더링 검사 1건이다. 전투 계측용 사본 생성 및 검사도 통과했다.
2. 한 PC에서 실제 Fusion Host와 Client를 각각 390×844로 실행했다. 검증 전용 사본에서 W003에 8번 칸 인젝터를 0번 칸에 사용하도록 요청했다. 첫 실행에서 오라 양쪽 빛이 보드 뒤로 가려져 깊이를 조정했다. 재실행한 `BattlePairRuns/P1VAL-NEPTUNE-W001-b3eeca0afc08`에서 크로니(ID 17)의 GIANT 오라가 양쪽에 하나씩 표시됐고 기존 본체 표시가 꺼졌다. W001~010의 10개 체크포인트가 일치했고 총 257마리를 처치했다. 인젝터를 사용한 별도 시나리오라서 기본 성장 성능의 기준값으로 쓰지 않는다.
3. 독립 코드 검토에서 중복 연출 수정을 확인하고 통과했다. 이후 오라 깊이 조정은 위 두 번째 실행으로 확인했다. 수동 실행용 `OrbitManual01`에는 자동 입력과 화면 계측을 제외했다. 실행기 PowerShell 검사 80건을 통과했다.
4. 수동 확인은 작업 폴더에서 `./scripts/Start-BattlePair.ps1`을 실행해 `Client/Assets/Scenes/Battle.unity`의 W001, `Dev Art: Off`로 시작한다. 인젝터 사용 전후와 이동·합성 후에 양쪽에서 변이 표시가 유닛을 따라가고 중복되지 않는지 확인한다. 노말·에픽·유니크의 발사체와 명중 순간을 비교한다. 외형과 방향별 자세는 아래 Feature Test Hub 절차로 따로 확인할 수 있다.

jjangash와 kinggusi의 직접 조작 확인은 각각 대기 중이다. 서로 다른 기기에서의 네트워크 검증과 모바일 고밀도 전투의 프레임 비용은 미측정이다.

## 확인 방법

- [전투 외형 도감](BATTLE-ROSTER-40.html)에서 등급과 카드를 고른다. 정면·왼쪽·오른쪽·후면 중 하나를 누르고 좌우 방향키로 같은 방향의 다른 캐릭터를 비교한다. 이 페이지는 정지 원화와 [Host](battle-roster-40/host-directions.png) 및 [Client](battle-roster-40/client-directions.png) 전투 캡처를 보여 준다.
- Unity에서 `Tools → MyDefense → Battle Showroom → Open Feature Test Hub`를 열고 Play한다. `Character → Single → Canonical`에서 ID를 입력해 `Load`를 누르거나 `Prev`와 `Next`로 이동한다. `Front / Left / Right / Rear`와 `Idle / Attack`을 선택한다. `Loop attack motion`으로 반복한다. 이 모드에서는 피해나 명령을 보내지 않는다.
- 실제 전투에서는 `Dev Art: Off` 상태에서 확인한다. ID 33~40은 미해금 상태로 유지했다. 개발 검증 세션에서만 40종을 강제로 배치했다.

## 적용 범위

| 대상 | 처리 |
| --- | --- |
| ID 1~28 | 노말·에픽·유니크·레전더리 각 7종 |
| ID 33~40 | 네리온, 볼타, 베노크, 브레인코어, 타이탄골렘, 봄리, 프로스, 아스트로노바 |
| ID 29~32 | 기존 디아드, 메카론, 퍼펫티어 군단·귀환의 전용 연출 유지 |

- 기존 정면 36개에 우측면과 후면 72개를 추가했다. 왼쪽은 우측면의 수평 반전이다. 한쪽 장비나 문양도 함께 뒤집히므로 비대칭 원화는 검토가 필요하다. 노말과 레전더리 시트의 마지막 두 칸은 변이 전용이다.
- 36종 모두 타일 접점을 고정하고 종별 동작의 시간과 강도를 조절한다. 노말·레전더리는 별도로 그린 공격 자세로 전환하며 나머지 22종은 기존의 분할 메시 동작을 유지한다.
- 도감의 이름은 외형 가칭이다. 전투 수치, 해금, 합성, 생체변이, 공격 판정, RPC, 서버 및 Shared 계약은 변경하지 않았다. 실전의 유효한 기존 외형 프로필을 유지한다.

## 변경 파일

- `Client/Assets/Resources/Battle/Roster`의 측면·후면 PNG 10장 및 Unity가 생성한 임포트 설정
- `Client/Assets/Scripts/Battle/Presentation`의 `BattleRosterArt`, `BattleRosterMotion`, `BattleSpriteArt`, `BattleUnitArtView`, `BattleUnitRelief.shader`, `BattleDevelopmentArtOverride`
- `Client/Assets/Scripts/Battle/Showroom`의 `BattleShowroomCharacter`, `DevelopmentBalanceLab`
- `Client/Assets/Editor/BattleRosterImporter.cs`, `Client/Assets/Editor/Tests/BattleRosterPresentationTests.cs`
- `docs/98_IMPLEMENTATION_TASKS.md`, 이 보고서, HTML 도감과 실제 전투 화면 2장

설명 이미지 40장은 로컬 디자인 폴더에만 보관했다. 파일명 앞 두 자리가 Alien ID다. 각 1500×1000 PNG의 디코딩과 번호 연속성을 확인했다. HTML 도감은 40종 × 4방향의 원화 경로와 잘라낸 영역의 크기·알파·반전 여부를 검사했다.

## 컴파일과 자동 테스트

Unity MCP를 호출할 수 없어 별도 프로젝트 사본과 Unity 6000.3.4f1을 사용했다. 씬과 프리팹에는 변경이 없다. Windows 개발 빌드가 성공했다. 전투 측정 전용 파일을 뺀 사본에서 Direct3D 11 EditMode 관련 10개 테스트 그룹을 실행해 **191개 통과, 실패 0개, 건너뜀 0개**를 확인했다.

- 36종 모두 실제 전투 표시 컴포넌트에 네 방향 표적을 순서대로 전달하고 시트, 반전, 발 위치와 공격 자세를 확인했다. 시뮬레이션에서 명중이나 피해를 추가 생성하지 않는다.
- 기존 4종의 표시 경로, ID 변경, 미등록 ID, 시트 경계, 쇼룸 반복 재생·재진입·캐시 해제, 플랫폼별 임포트 설정을 검사했다.
- 최초 재진입 검사에서 이전 미리보기의 메시가 남는 문제를 확인했다. 캐릭터 교체와 종료 시점에 자원을 해제하도록 변경한 뒤 다시 통과했다.

실행한 테스트 그룹

```text
BattleRosterPresentationTests
BattleArtPresentationTests
BattleBoardInteractionPresentationTests
BattlePresentationQualityTests
BattleShowroomTests
BattleShowroomConceptTests
BalanceLabTests
BattleHudPresentationTests
BattleInjectorPresentationTests
BattleMonsterPresentationTests
```

## 실제 전투 검증

Windows 개발 빌드에서 하나의 PC에 Fusion Host와 Client를 각각 390×844로 실행했다. 두 창 모두 Direct3D 11, 음소거, 해왕성 W079였다. 일회용 로컬 H2 서버와 P1VAL 세션을 사용했다. 각 보드에 서로 다른 20종과 빈칸 4개를 준비하고 양쪽에서 40종의 ID·등급이 일치한 뒤 시작했다. 검증용 배치와 측정 코드는 별도 사본에만 넣었다.

첫 시도에서는 측정기가 Unity 초기화 전에 `MaterialPropertyBlock`을 만들어 예외가 발생했다. 해당 결과는 제외하고 `Awake`에서 생성하도록 고쳤다. 이후 화면을 두 번 저장한 회차는 클리어했으나 약 95ms 간격으로 관측한 공격 동작이 Host 36종과 Client 32종으로 달랐다. 이 회차에서 전투 중 250ms 이상 프레임 간격이 각 2회 있었고 최장은 431ms와 533ms였다. 이 지연의 원인은 확정하지 않았다.

다음 세 회차는 캡처 없이 발사·명중 이벤트와 매 프레임 렌더러의 텍스처, 좌우 반전, 공격 자세 값을 함께 확인했다. 아래 숫자는 발사 횟수가 아니라 해당 신호가 한 번 이상 관측된 종 수다.

| W079 회차 | 발사한 종 Host / Client | 공격 동작 Host / Client | 전투 중 평균 FPS Host / Client | 250ms 이상 간격 | 결과 |
| --- | --- | --- | --- | --- | --- |
| 기본 배치 1 | 32 / 32 | 32 / 32 | 59.4 / 59.6 | 0 / 0 | 양쪽 클리어 |
| 기본 배치 2 | 32 / 32 | 32 / 32 | 59.1 / 59.0 | 0 / 0 | 양쪽 클리어 |
| 변경 배치 | 28 / 28 | 28 / 28 | 58.1 / 58.2 | 0 / 0 | 양쪽 클리어 |

기본 배치에서 양쪽 모두 ID 11·36·37·38의 발사가 없었다. 보드별 20종의 순서를 5칸씩 순환시킨 회차에서는 이 4종이 공격했고, 대신 5·6·14·19·20·22·28·33은 발사하지 않았다. 세 회차 모두 발사한 종 집합과 실제 동작이 관측된 종 집합이 일치했다. 두 배치를 합쳐 양쪽 모두 36종이 한 번 이상 공격했다. 기본 배치에서 네 방향을 모두 관측했고, 변경 배치에서는 오른쪽을 향하는 동작이 관측되지 않았다.

이 검증 범위는 종별 동작 표시다. 전투에서 36종 각각이 네 방향을 모두 공격했는지와 개별 투사체마다 양쪽 재생 횟수가 같은지는 별도 항목이다. 특히 매우 짧은 투사체가 원격 창에 생성되지 않고 명중만 전해지는 경우는 추가 추적이 필요하다. 동일 PC의 결과로 모바일 기기 성능이나 서로 다른 PC에서의 네트워크 품질을 판정하지 않는다.

## 두 창에서 직접 확인하기

2026-12-21 `DirectionHandsOn`은 Windows 개발 빌드의 별도 검증 사본이다. 사용자가 전투 시작을 놓치지 않도록 40종 배치 후 대기한다. 일반 빌드에는 강제 배치와 자동 캡처가 없다.

1. 창 제목은 둘 다 `Client`다. 화면 왼쪽 위 ID가 `dev-host`인 창을 고른다. `웨이브 00`과 몬스터 0은 시작 전 표시다. 각 보드에 20종이 보이고 빈칸이 4개씩 남았는지 확인한다.
2. Host에서 `Show P1 Fixture → Start P1 Wave 079 (Host only) → Hide P1 Fixture` 순서로 누른다. `Dev Art: Off`를 유지한다. Client에서 다시 시작할 필요는 없다.
3. 포털에서 나온 적을 향해 몸을 돌릴 때 발이 타일 위에 고정되는지 확인한다. 두 창은 같은 보드의 위아래를 바꿔 표시하므로 각 창의 몬스터 위치를 기준으로 판단한다. 표적이 사라지면 반동이 남지 않는지도 확인한다.
4. 왼쪽과 오른쪽의 장비가 어떻게 달라 보이는지는 도감의 방향 버튼과 쇼룸의 반복 공격으로 비교한다. 이 전투 한 번으로 모든 캐릭터가 네 방향을 다 보이지는 않는다.

아래 위치는 최초 배치에서 각 창 **하단 보드**의 맨 위 줄과 맨 왼쪽 칸을 1로 센 값이다.

| 창 | 줄·칸 | 캐릭터 | 확인할 부분 |
| --- | --- | --- | --- |
| dev-host | 4행 1열 | 12 트리톤 | 삼지창이 표적을 향하는지 |
| dev-client | 1행 1열 | 14 솔라 | 방향 전환 때 방패를 든 손이 바뀌어 보이는지 |
| dev-client | 1행 5열 | 4 캐논 | 정면 발사 때 포구와 탄의 진행 방향이 맞는지 |
| dev-client | 3행 1열 | 33 네리온 | 좌우 전환 때 양손의 실험 도구가 뒤바뀌는지 |
| dev-client | 3행 2열 | 34 볼타 | 소매 장식이 측면이나 후면에서 사라지는지 |
| dev-client | 3행 6열 | 38 봄리 | 별 머리핀이 반대편에 나타나는지 |

| 검증 항목 | 판정 |
| --- | --- |
| 별도 Windows 빌드 및 초기 화면 | 성공. 두 창에서 40종의 ID와 등급, 각 20칸 점유, 390×844 화면, 음소거 및 수동 시작 대기를 확인했다. |
| 독립 코드·원화 검토 | 조건부 승인. 36종 측면 시트의 기본 시선은 오른쪽이다. 왼쪽 반전 시 장비와 문양이 뒤집히는 문제는 별도 원화 검토가 필요하다. |
| kinggusi | 직접 조작 및 움직임 확인 대기 |
| jjangash | 화면 표시와 조작 확인 대기 |
| PM | 자동 테스트와 검증용 환경 준비까지 확인했다. 사람 검수와 모바일 실측은 열어 둔다. |

## 후속 확인

1. 쇼룸에서 캐릭터를 바꾸며 타일 접점, 공격 방향, 좌우 비대칭과 발사 후 복귀를 사람이 확인한다. 실전에서는 위·아래 보드의 표적 방향과 빠른 합성 직후 외형 교체를 확인한다.
2. Android ETC2 RGBA8과 iOS ASTC 6×6 설정을 15장에 적용했다. 원본이 1254×1254이므로 Android 실기에서 압축 적용 여부, 가장자리와 밉맵, 초기 로드, GPU 메모리와 프레임을 측정한다. 에디터의 설정 검사로 실기 성능을 판정하지 않는다.
3. ID 33~40의 명칭·고유 스킬·해금 계약을 User/System과 정하고 실전 밸런스를 검증한다. 기존 4종의 전용 연출과 등록 도구의 우선순위도 회귀 검증한다.

<details>
<summary>방향별 원화 제작 기록</summary>

기존 각 등급의 정면 시트를 원화로 사용했다. 이미지 생성 도구로 투명 PNG를 제작하고 Unity가 각 시트의 메타데이터를 생성했다. 3×3 시트에서 실제 ID가 부여된 칸만 사용한다. 등급별 정면·측면·후면의 배치가 같아야 한다.

측면 지시문

```text
Use case: identity-preserve. Unity tactical game sprite texture atlas on true transparency. Use the provided {grade} art as exact model sheet. Produce ONE SQUARE 3 by 3 sprite sheet of the same nine small characters in EXACT SAME ROW MAJOR ORDER. Change viewpoint ONLY. Every character turns its whole body 85 degrees so its nose points directly RIGHT on the screen. True RIGHT SIDE PROFILE (one eye visible only) for ALL NINE. The far eye is concealed. Preserve the cute compact proportions, unique features, silhouette and relative scale, precise dark outlines, saturated rich colors, faceted glossy cel shading and small top-left highlights. Slightly elevated overhead game camera. Each of the nine figures entirely INSIDE its invisible 1/3 by 1/3 square cell; centers at 16.67%, 50%, 83.33% equally spaced in both axes; fit each sprite at ~80% cell dimension with fully transparent margins on ALL sides. Do not touch neighbors or edges. Transparent alpha throughout. No floor, no shadows, no text, no grid lines or borders, no FX, no stray props. Order: {order}
```

후면 지시문

```text
Use case: identity-preserve. Unity tactical game sprite texture atlas on true transparency. Use the provided {grade} art as exact model sheet. Produce ONE SQUARE 3 by 3 sprite sheet of the same nine small characters in EXACT SAME ROW MAJOR ORDER. Change viewpoint ONLY. All nine show their BACKS to us facing UP and away. Exact centered 180-degree REAR VIEW turnaround of every character from behind. Absolutely NO eyes, faces, grins, chest decorations or frontal view. Show back of head, shell, costume, cape, back of wings or tail as appropriate. Continue original colors and patterns. Preserve the cute compact proportions, unique features, silhouette and relative scale, precise dark outlines, saturated rich colors, faceted glossy cel shading and small top-left highlights. Slightly elevated overhead game camera. Each of the nine figures entirely INSIDE its invisible 1/3 by 1/3 square cell; centers at 16.67%, 50%, 83.33% equally spaced in both axes; fit each sprite at ~80% cell dimension with fully transparent margins on ALL sides. Do not touch neighbors or edges. Transparent alpha throughout. No floor, no shadows, no text, no grid lines or borders, no FX, no stray props. Order: {order}
```

등급별 순서

- **Normal** blue gill bubble creature, yellow two-plug ear critter, lime seedling sitting in walnut / amethyst turtle, red flame imp, mint lavender-shelled snail / blue wind bird, brown mole, red anemone.
- **Epic** magma gauntlet flame, green headphones DJ, lavender hourglass with gold ring and wings / orange pilot in UFO, moon and cloak, pink strawberry jellyfish / amber bee with glass wings, purple bat, cactus.
- **Unique** purple witch with potions, ice crystal queen, dark purple shadow / fiery phoenix, trident sea lord, orchid mantis / solar shield knight, blue cosmic ray, green archer.
- **Legend** red obsidian rhino, leaf mantis, three-section stone & gold totem / blue crab with dark cannon, pink squid, crescent manta ray / gold emerald shield beetle, red scorpion, white fox.
- **Mythic** turquoise scientist with goggles, electric yellow hair with blue cape, lime poison hood / white and cyan halo alien, white and blue armored golem, red twin pigtail bomb imp / white ice hood and halo, gilded space butterfly with orbital halo, purple whirlwind.

신화 후면은 배경이 남지 않도록 정면과 측면을 함께 참조해 다시 제작했다.

```text
Each of these two input files is a transparent game asset. Make the third sheet, 3x3 REAR sprites facing north on a transparent PNG. Absolutely zero background, NO ambient shadows, NO outlines around the sheet, no mist and no glow, crisp isolated sprite artwork ready to use. Look straight at their backs from behind, exactly the same character design as your inputs. No visible faces or eyes. Keep all poses, nine slots in exact order, square layout, scale matches original subjects, evenly spaced, generous clear transparent margins. Turn everyone away. Top: teal hair from behind with leather goggles strap and white lab coat, yellow lightning hair from behind with blue cape, back of a purple hood with lime slime. Middle: back of a white round helmet with gold and blue orbit, bulky white navy gold golem's back, twin red ponytails from behind and star fuse. Bottom: back of ice elf hood with white halo, back of galactic purple butterfly character with gold halo and bright violet wings, purple spinning vortex from behind. Clean polished cartoon game rendering on transparent alpha.
```
</details>
