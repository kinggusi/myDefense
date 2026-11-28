# P0-11-SHOWROOM-BALANCE-LAB 검증 기록

2026-11-26 · 상태: 기능 구현·자동검증·독립 코드 리뷰·PM native UI 재검증 PASS. 가로 잘림 승인 대기는 해소됐으며 두 담당자 최종 사람 인수는 별도 대기.

## 2026-11-26 가로 잘림 후속

- 사용자 `걍우리가 고치자` 승인 및 `다시하자` 재개에 따라 Lab 전용 `OnGUI`를 추가했다. 공통 `BattleShowroomWindow`와 다른 쇼룸은 수정하지 않았다.
- 패널/스크롤 콘텐츠 폭을 명시하고 가로 스크롤바를 제거했다. 긴 status/설명/result/button/toggle은 줄바꿈하고, 공백 없는 경로/해시는 글자폭 기준 표시용 줄바꿈을 넣는다(원문·파일 경로·데이터 불변).
- 숫자 입력 폭과 선택 좌우 버튼 폭을 고정했다. 패널은 창 안으로 clamp하며, 카메라 preview rect를 창 resize 시 실제 패널 경계와 동기화한다.
- 변경 소스는 `DevelopmentBalanceLab.cs`, `BalanceLabTests.cs`뿐이며 이번 후속에서 전투/경제/서버/측정·임시설정 로직은 변경하지 않았다.
- 320×480/640×480/1008×656/1280×720 레이아웃 기하 및 긴 무공백 경로의 문자 보존/줄너비 테스트 5개 추가. 실제 화면 접근성은 PM native 검증과 분리한다.
- 컴파일 오류0, 집중 회귀 **87/87 PASS**(이전82+UI5, MCP job `a438482c36a04d089e79e809d903ba1f`), `git diff --check` PASS. source freeze 후 PM native 검증을 위해 Unity 제어를 반환한다.
- 독립 UI 코드 리뷰: 필수 결함 없음. 공통 쇼룸/설정/측정 로직 불변 확인.
- PM native **1006×659**: 유닛 오른쪽29→30/왼쪽30→29, 임시 모드 Toggle, 피해 입력10→100, 세로 스크롤, 10초 선택/실험 실행, JSON/CSV 내보내기 클릭 PASS. 실제 결과 DPS100/피해1000/발사10/처치1/TTK9.497471. `run-20261125-163857-f516ac` CSV를 읽어 확인했다.
- PM native **640×480**: 긴 저장 경로/설명 줄바꿈, 오른쪽 선택 버튼, 최하단 결과/내보내기 버튼 접근 및 Hub 복귀 PASS. 긴 경로가 패널 가로 폭을 밀지 않음을 확인했다.
- 종료 상태: Play=false, Character Scene 및 Free Aspect 복원, 임시 Game View size11 제거. 테스트가 만든 빈 UnitProfiles 폴더는 비어 있음/경로 확인 후 Editor API로 정리했다.
- 게임 Console 오류는 0이나, 검사 도중 **MCP ExecuteCode 임시 DLL 권한 오류 1회**가 별도로 있었다. 해상도 설정은 native 조작으로 대체했고 후속 MCP 호출은 정상 동작했다. 이 도구 오류를 지우거나 게임 오류0과 합쳐 `모든 도구 오류0`으로 보고하지 않는다.

## 변경 범위

- 신규: `UnitPresentationProfile`, `UnitPresentationRegistry`, Editor 등록 창.
- 최소 표현 연동: `BattleUnitArtView`, `BattleUnitArtShot`, `BattleSpriteArt`의 별도 bounds 검사, `BattlePaintedProjectileView`의 profile 효과 fallback.
- 신규: `BalanceLabSettings`, `BalanceLabMeasurement`, `DevelopmentBalanceLab`, `BalanceLabSceneBuilder`, 격리 테스트 씬/Hub 등록, `BalanceLabTests`.
- 관측 계약: `DamagePayload.ObservationKind`는 NonSerialized local 값. `AppliedDamageObservation` 및 MonsterStat dev-only HP 감소 이벤트. Projectile splash/Monster DoT의 분류 태그만 추가. observer 예외는 개별 격리.
- 시드: `BattleProjectileSpawner`에 개발 전용 fresh Single ID 시작 순서 설정. 기존 production 기본 순서는 변경하지 않음.
- 서버: `DevelopmentBalanceLabController`와 테스트. 기존 canonical 계산기 재사용, loopback/dev-only, account write 없음.
- 문서: 가이드 및 tasks 최신 상태 추가.

**BattleWaveStateAuthority 생체변이 정책·기존 map/art·전투 공식은 수정하지 않았다.** 동료는 관측 추가 파일과 신규 실험실을 검토하면 되며, 자신의 정책 코드와 자동 합쳐 완료로 표시하지 않는다. 기존 UI·Photon·프로젝트 설정 미커밋은 이 작업 변경이 아니다.

## 자동 검증

- Unity 신규 EditMode 14/14 PASS (MCP job `9e3213d04d7e49deb72cc66c1643c863`). 필터/중단 freeze/전멸 idle/overkill/TTK/float HP 정밀도/observer 예외/설정 경계/프로필 직렬화/공식 ID 1개의 임시 등록→재로드→삭제/씬 격리 확인.
- 후속 신규17개 포함 집중82/82 PASS(job `84ff410862a74ae6b536adddb342da31`) 이후 custom asset roundtrip/강제 rollback 검증을 보강했다. 이 보강에서 81/82로 실제 importer 복구 결함을 발견했다. `EditorJsonUtility.FromJsonOverwrite`가 TextureImporter의 native Wrap을 복구하지 못했으므로 `ReadTextureSettings/SetTextureSettings`와 default platform 설정 스냅샷으로 변경했다.
- 수정 후 강제실패 rollback → native3072px PNG 등록 → custom Body/Effects asset unload/reload → sprite 생성 1/1 PASS(job `680de1a1409f469eb81776b3a306d5d2`). 임시 fixture/프로필 삭제 확인, 기존 `Assets/Art` diff없음. 실제 제작 원본을 시험삼아 변경하지 않았다.
- 최종 집중 회귀 **82/82 PASS** (job `ba8dcb3558014400a9fdb29424717480`, 신규 BalanceLab17 + 기존 피해/투사체/아트/쇼룸65). PM이 결과를 독립 확인했다. 독립 아트/밸런스 리뷰도 필수 코드 수정 없음으로 재확인했으며 UI·사람 인수 경계는 유지한다.
- 최초 테스트 소스의 Assert/LogType namespace 모호성 2종은 alias/명시적 타입으로 수정했고 이후 컴파일 오류 0.
- 서버 집중 16/16 PASS(PM 실행): DevelopmentBalanceLabControllerTest 12 + AlienStatCalculatorTest 1 + BattleEntryAttackSnapshotServiceTest 3.
- PM 실제 격리 HTTP port18085: Lv1/Lv50 각 48종 응답 확인. 처음 Lv51이 GlobalExceptionHandler 때문에 500으로 분류되어 기존 BusinessException(INVALID_REQUEST)로 수정. 재실행 HTTP400 확인, MockMvc 실제 advice 테스트 추가.
- Unity 실험실 Scene은 Editor API로 생성하고 기존 Character Scene을 복원. production Build Settings 미포함.
- Play 스모크 실제 3회 PASS: 각 10초, 적용 피해100/초당3/사거리20, 정지 표적 HP1000 × 2. 세 회 모두 `DPS=200, effectiveDamage=2000, shots=20, completed=True`. 첫 네트워크 tick 이후 정지 표적 위치 불변, 모든 반복 종료 뒤 Runner/Monster 잔존0도 Assert 통과했다.
- 증거는 모든 Assert 완료 뒤 `SessionState["BalanceLabSmoke.Results"]`에 기록하며 구현자와 PM이 독립 readback했다. MCP EnterPlayMode domain reload 후 job status가 stale running으로 남았으므로 tool의 running 값을 성공 증거로 쓰지 않았다. 실제 RunFinished 로그/Play=false/Character 복원 및 공식 ClearStuck 경로로 stale job 정리 확인. 재실행 job `127bca1f002b46bf9bd9db2ea53a3d15`.
- Play 후 Console error0. 모든 그림·지도 원본과 운영 데이터는 변경하지 않았다.
- 최종 경계 수정 후 Play 재실행(job `46f66a6ce4b04c5c95fab1747a213774`) 전 SessionState 결과를 지웠고, 재실행 완료 뒤 다시 세 회 모두 DPS200/피해2000/발사20/완료True를 확인했다. PM도 독립 readback. Play=false, `BattleShowroomCharacter.unity`, dirty=false, Console error0. 잔여 stale job은 정리했고 테스트가 만든 빈 UnitProfiles 폴더도 Editor API로 정리했다(등록 시 자동 생성).

## PM 화면 점검 중 발견 사항

- 최초 1008×656 Game View에서 왼쪽 패널의 긴 컨트롤 최소 폭 때문에 가로 스크롤/선택 화살표 잘림을 확인했다. 당시 승인 대기였으며, **2026-11-26 사용자 승인 수정 및 위 PM native 재검증으로 해소**했다. 자동 Play 성공과 UI 사용성 검증은 별도 기록이다.
- 그 외 PM native 클릭: 서버 실제 조회 → 10초 실험 → 기준 결과 고정 → JSON/CSV 저장 → Feature Test Hub 복귀 확인. 실제 파일 `run-20261125-082144-c748c5` JSON/CSV에서 ID29/MYTHIC/Lv1, 적용100/1/3.5, 10초 피해1000/DPS100/발사10/처치1/TTK9.178068을 읽어 확인했다. PM Play 종료 후 Character Scene으로 복귀했다.
- non-UI 후속: 시작 전 오류는 elapsed0으로 기록, 부분 창을 완료로 표시하지 않음, 미래 시점 표적 등록 거절, firstSlot 정수 overflow 방지, Hub 보고서 경로 일치.

## 사람 검증 (아직 미실행)

- [ ] jjangash: 실제 조회/수동 override/중단/기준 비교/저장/Hub 복귀.
- [ ] kinggusi: 기존 유닛 아트 보존, 새 프로필 방향/크기/발사점, 실제 피해 경로·정지/이동 표적.
- [ ] 좁은 창에서 입력/스크롤/결과 확인, 실제 마우스 클릭.
- [ ] 캐릭터 1종의 최종 제작 에셋 등록 및 담당자 인수.
- [ ] Standalone Development 빌드 검증(이번 Editor 기본 경로 밖).

커밋/푸시 없음. 최종 승인 전 전체 완료로 처리하지 않는다.
