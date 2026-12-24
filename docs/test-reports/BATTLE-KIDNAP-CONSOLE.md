# 전투 하단 버튼과 Host·Client 필드 연결 검증

2026-12-22 · `feature/battle-roster-directions` · 기준 커밋 `6dbd906`에 개인 브랜치 작업분 적용

**자동 검증과 독립 리뷰 통과, 사람 검증 대기.** 실제 전투의 하단 버튼을 변경했다. 두 창으로 확인하던 중 발견한 개인 필드 연결 결함도 수정했다. P0-2-5와 P0-2-6은 두 담당자의 확인 전까지 검증 대기를 유지한다.

## 실제 전투 화면

| 49G · 비용 50G · C안 | 50G · 비용 50G · C+A안 |
|---|---|
| ![부족하면 어두운 바탕과 연한 산호색 비용](battle-kidnap-console/host-low.png) | ![납치가 가능한 밝은 청록색 버튼](battle-kidnap-console/client-ready.png) |

| 상황 | 표시와 동작 | 원본 캡처 |
|---|---|---|
| 50G로 두 번 연속 입력 | 1회 승인, 잔액 0G, 다음 비용 60G | [납치 직후](battle-kidnap-console/client-spent.png) |
| 처치 보상으로 60G 도달 | C+A안으로 0.2초에 걸쳐 전환 | [재활성](battle-kidnap-console/client-earned.png) |
| 24칸 모두 점유 | 코인과 다음 납치 비용 90 G 유지, 추가 입력 차단 | [만석](battle-kidnap-console/host-full.png) |
| 작은 세로 화면 | 좌우 메뉴와 중앙 버튼 구분, 만석 유지 | [320×640](battle-kidnap-console/small-ready.png) · [전투 중](battle-kidnap-console/small-combat.png) |

세 버튼을 하나의 하단 패널에 배치했다. 사선 경계의 터치 영역도 그림과 맞췄다. 짧은 입력 대기 중에는 색을 깜빡이지 않고 재입력만 막는다. 관전·신화 선택·종료로 차단되면 골드 부족처럼 표시하지 않는다. 긴 화면에서 아래쪽 여백과 기기 안전 영역 중 큰 값만 반영한다. 제목은 `왹져 납치`다. `납`은 ㅂ 받침인 U+B0A9다. 보드가 꽉 찼을 때도 가격은 납치 횟수에 따른 다음 비용을 표시한다. 잔액이 부족하면 산호색, 충분하면 금색을 쓰며 두 경우 모두 버튼은 어둡게 유지한다.

## 세션 연결 결함과 수정

첫 실행 `P1VAL-NEPTUNE-W079-50c63b7bdb58`에서 화면과 네트워크 슬롯이 2번인 Client의 전투 실행기는 1번 필드를 참조했다. 조작 시 다른 참가자의 탈락 여부를 검사할 위험이 있어 해당 실행을 실패로 중단했다.

- Client는 초기 로컬 명단의 임시 슬롯을 확정하지 않는다. 복제된 두 PlayerRef 중 자기 자신과 정확히 한 명이 일치할 때 해당 필드를 선택한다.
- Host의 최초 부팅에서는 복제 전 비어 있는 슬롯에 한해 로컬 명단을 사용할 수 있다. 일일 전투는 기존 1번 필드 전용 경로를 유지한다.
- 같은 세션에서 연결 정보가 다시 도착하면 개인 필드만 갱신한다. 미확정·중복 참조로 기존 필드를 덮지 않는다. 재접속 중 변경은 자동 테스트로 확인했고 실제 네트워크 단절과 복귀는 별도 검증이 필요하다.

## 검증 환경과 결과

Unity 6000.3.4f1의 별도 프로젝트 사본에서 실행했다. 이 작업 세션에서 Unity MCP는 호출할 수 없었다. 기존 `Assets/Scenes/Battle.unity`를 사용했고 씬과 프리팹은 수정하지 않았다. 검증 사본의 임시 계측·초기 배치 코드는 개발 빌드에만 넣고 최종 회귀 검사 전 사본 밖으로 옮겼다.

| 구분 | 결과 |
|---|---|
| 하단 버튼 초기 검사 | 146개 중 제목·비용 배치 6건 실패 후 영역 분리. 후속 선별 회귀 465/465 통과 |
| 추가 수정 후 집중 검사 | `KidnapHud03` 153/153 통과 |
| 최종 선별 회귀 | `KidnapHud05` 475/475 통과, 실패 0, 건너뜀 0. HUD 39, 세션 어댑터 11, 경로 14, 보드 입력 17, 모바일 필드 8, 쇼룸 Play 전환 9 포함 |
| 컴파일·Windows Development | `KidnapHudBuild03` 성공. 테스트와 빌드 사본의 대상 코드·리소스·메타 14개가 개인 브랜치와 일치 |
| 독립 리뷰 | 코드·테스트·두 해상도 실행 기록 검토 PASS |

검사 집합은 서로 중복된다. 최종 집계는 이번 작업에 관련된 선별 검사 기준이다.

### 두 창 실행

한 PC에서 Windows Direct3D 11 Host와 Client를 실행했다. 로컬 검증 서버와 임시 H2 계정, P1VAL 해왕성 79웨이브를 사용했다. 임시 검증 코드가 최초 20칸씩 채우고 두 참가자에게 각각 49G와 50G를 설정했다. 이후 uGUI 레이캐스트와 클릭 이벤트로 기존 요청을 호출했고 실제 State Authority에서 차감했다. 재생 소스는 유지하고 테스트 출력만 음소거했다.

| 해상도 | 세션 | Host / Client 기록 프레임 | 결과 |
|---|---|---:|---|
| 390×844 · 이전 버튼 | `P1VAL-NEPTUNE-W079-b4acfc82e503` | 4,896 / 4,022 | 두 보드 24칸, W079 클리어 |
| 320×640 · 이전 버튼 | `P1VAL-NEPTUNE-W079-ad440309b662` | 4,835 / 4,226 | 두 보드 24칸, W079 클리어 |
| 320×640 · 이전 버튼, 현재 서버 | `P1VAL-NEPTUNE-W079-8741a0babe2e` | 4,926 / 4,213 | 두 보드 24칸, W079 클리어, 신화 목록 경고 0건 |
| 390×844 · 최종 | `P1VAL-NEPTUNE-W079-843f571f5be8` | 4,757 / 4,053 | 두 보드 24칸, W079 클리어, 다음 비용 90 G 표시 |
| 320×640 · 최종 | `P1VAL-NEPTUNE-W079-5d2e0e25ce17` | 4,718 / 3,947 | 두 보드 24칸, W079 클리어, 다음 비용 90 G 표시 |

- 모든 성공 세션에서 Host 1번·Client 2번 필드가 일치했다. 두 개인 경로의 지점은 각 4개, 공용 보스 경로는 3개였다. `AnalyzeWindows.py`에서 양쪽 기록과 정상 종료를 확인했다.
- 최종 빌드에서 부족·승인 직후·재활성·만석 시점에 실제 버튼 문자열과 `납`의 문자 코드, 해당 글자의 폰트 지원 여부, 코인 표시, 다음 비용을 비교했다. 잔액이 충분해진 뒤에도 만석이면 비활성 상태로 금액만 유지된다.
- 양쪽 사선 4지점의 버튼 판정과 생체변이·강화 패널 열기, 선택 색상, 닫기를 검사했다. 두 참가자 모두 50·60·70·80G를 1회씩 사용했다. 각자 합계 260G였다. 만석에서 두 번 더 눌러도 승인 횟수와 지출액은 같았다.
- 이전 빌드 320×640과 최종 빌드 390×844 Client에서 만석 직후 처치 보상 한 건만큼 잔액이 20G 늦게 표시됐다. 후속 캡처에서 갱신됐고 차감과 만석 차단은 정상이었다. 기존 HUD 갱신 주기는 0.05초이며 실제 지연 시간은 측정하지 않았다. [최종 320×640 만석](battle-kidnap-console/small-full.png) · [후속 화면](battle-kidnap-console/small-after.png)
- 앞선 두 세션에서는 12월 3일자 검증용 JAR이 `unlockedMythicIds`를 제공하지 않아 `Mythic ownership unavailable` 경고가 발생했다. 사용한 JAR의 응답 클래스와 현재 소스를 대조했다. 서버 코드를 변경하지 않고 이 브랜치에서 `bootJar`를 다시 빌드했다.
- 현재 서버로 320×640에서 다시 실행했다. 임시 계정별 공격 스냅숏 48건과 해금 신화 빈 목록을 확인했다. Host가 두 참가자의 공격 스냅숏을 적용했고 양쪽 소유권 경고는 0건이었다. `BattleEntryAttackSnapshotControllerTest` 1건, `BattleEntryAttackSnapshotServiceTest` 4건 모두 성공했다. 실제 보유 신화가 있는 계정의 후보 선택, 휴대폰 터치, 2대 PC, 운영 정산은 별도 검증 대상이다.

## 변경 범위와 재검증

- `Client/Assets/Scripts/Battle/Presentation/`의 `BattleHudLayout.cs`, `BattleHudPresentation.cs`, `BattleConsoleHitArea.cs`, `FusionBattleUiController.cs`
- `Client/Assets/Scripts/Battle/Runtime/BattleSceneSessionAdapter.cs`
- `Client/Assets/Resources/Battle/Presentation/`의 `KidnapIdle.png`, `KidnapReady.png`, `KidnapCoin.png`와 Unity가 생성한 신규 에셋·스크립트 메타
- `Client/Assets/Editor/Tests/`의 `BattleHudPresentationTests.cs`, `BattleSceneSessionAdapterTests.cs`
- `docs/98_IMPLEMENTATION_TASKS.md`, 이 기록과 실제 실행 캡처. User/System, Shared, 서버, 정식 가격·보상·판정은 변경하지 않았다.

로컬 증거는 `_localbuild/P2Validation/BattlePerfW079-20261220/` 아래의 검사 태그별 XML과 빌드 로그, `_localbuild/P2Validation/BattlePairRuns/` 아래의 세션별 기록에 있다. 자동 입력 스크립트는 `_localbuild/P2Validation/BattleRosterDirections/HudPreview/ConsoleValidationPrice/`에 격리했다. 아래 명령은 해당 검증 빌드가 남아 있는 PC의 프로젝트 루트에서 실행한다.

```powershell
$qa = 'C:/myDefense/_localbuild/P2Validation'
& .\server\gradlew.bat -p server --offline bootJar
& ./scripts/Start-BattlePair.ps1 -Build "$qa/BattlePerfW079-20261220/KidnapHudBuild03" -Map NEPTUNE -Wave 79 -Width 320 -Height 640 -WindowProbe -WindowRun -WindowCapture -ServerReadySeconds 240
```

### 수동 인수 항목

- [ ] jjangash — 납치 가능 금액 경계, 연속 입력 차단, 빈칸 소진과 재확보, 비용·잔액·신화 소유권 확인
- [ ] kinggusi — 휴대폰 세로 화면에서 하단 여백·가독성·사선 터치와 보드 입력 충돌 확인, Host와 Client 재접속 후 개인 필드·공용 경로 확인
- [ ] 두 담당자 — 첫 진입·반복 진입·초기화 후 재실행, 다른 화면비와 실사용 입력을 확인하고 각자 PASS 또는 FAIL 기록
