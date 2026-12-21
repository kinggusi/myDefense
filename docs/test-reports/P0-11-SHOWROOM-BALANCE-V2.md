# P0-11 실제 Battle 밸런스 쇼룸 V2 — 구현/검증 인계

- 날짜: 2026-11-29
- 상태: 기능 구현·독립 코드 리뷰·집중 자동 테스트·직접 Play API 스모크 통과. 실사용 입력/원격 RPC/사람 인수 대기. 전체 완료 아님.
- 브랜치: `feature/user-clan-shop-jwt-validation`. 커밋/푸시 없음.
- 연결 확인: Unity MCP callable, `Client@0689e9f51f1b7464`, `E:/study/MyDefenseGame/Client`.
- 원본 Battle Scene/Prefab YAML 및 balance XLSX/계정 DB 수정 없음. 새 테스트 Scene은 EditorSceneManager/AssetDatabase로 생성.

## 2026-12-19 추가 검증

- Unity 6.3 LTS, 같은 Client의 MCP 연결. EditMode 64개 그룹 1,280/1,280 통과(작업 `57b78f4cf2d24558a1a8425997e6031f`). Gradle 오프라인 재실행 서버 610/610, balanceToolTest 84/84 통과. 독립 리뷰 후 재초기화 차단·수치 조회 실패 표시·측정 구간 분리 반영.
- 실제 Play의 로컬 Fusion Single에서 별도 검증했다. EntryOwnershipGuards…, BoardPresetRequires…, ActualBoardMutation… 세 테스트의 본문을 직접 실행해 상태와 Console 오류 없음을 확인했다. 정식 PlayMode 전체 러너 결과에 합산하지 않았다. 실제 Wave 2 이후 CLEARED 주입으로 고정 검증했으며 최종 보스 완주는 아니다.
- 별도 메모리 DB의 dev 서버에서 Lv.50 48종 조회. ID 29 독성, 정지 보스 100만 HP 상대로 23.55초에 29발·독 24틱, 13,106.25 실피해. 수동 공격력 777 적용 후 다른 두 신화 소환은 공식 Lv.1 100 유지. 늦게 배치한 ID 30은 1,000 피해 / 10.23초(활동 97.71)와 18.74초(구간 53.37) 구분. DNA 해제 후 새 구간은 이전 독 0·미귀속 0.
- P1 서버 Lv.50 독성·임시 공격력 777, P2 기본 Lv.1 신속·거대화 인젝터를 저장하고 4칸 복원. 이후 Wave·피해 0. 다른 포트의 캐시로는 거부하고 기존 4칸 보존. 기존 설정과 별개인 [프리셋 사용법](../BALANCE_LAB_GUIDE.md).
- 자유 실험 시작값 123을 둔 채 RULES는 양쪽 500, 임의 소환 거부. 실전의 해금 검사는 쇼룸 전체 풀 예외를 끄고 로컬 합성 데이터로 확인: 미수신·2종이면 재료와 DNA 보존, P2와 P1 분리, 29·30·31만 제시, 리롤 불가 시 무차감, SWIFT 계승. 실제 계정 두 PC와 네트워크 장애 재현은 미검증. 후보는 3종 필수라 튜토리얼 2종만으로는 신화 합성이 불가능하다.
- 실제 드래그·두 PC RPC·사람 인수, 정식 전투 외형과 스킬이 갖춰진 뒤의 수치 조정은 남았다. 원본 능력치·엑셀·보상 정책 변경 없음.

## 실행

`MyDefense > Balance Lab > 실전형 쇼룸 열기`, 또는 Feature Test Hub의 `P0-11-SHOWROOM-BALANCE-V2`.
Scene: `Assets/Scenes/Tests/Battle/BattleBalanceShowroom.unity`.
권장 화면은 1000×700 이상. 640×480은 viewport 경계 수학 테스트만 했으며 모든 컨트롤 가독성을 통과했다고 보지 않는다.

## 구현 범위

- 실제 Battle의 상/하 24칸 보드, 행성 환경, 실제 이동 경로, Fusion Single 권위, UnitAttack/Projectile/Monster 경로 재사용.
- 자유 실험: ID 1마리 소환, 선택 빈칸/첫 빈칸, 실제 내 보드 드래그·Merge·Injector 명령, 선택 유닛/동일 종 임시 스탯, 사거리 숫자·슬라이더·원 표시, 실제 서버 레벨 조회, 실제 비용 공명.
- 적 실험: canonical 적/보스 ID, HP/속도/개수/간격, 정지 표적, 자유 실험 보스 타이머. 임의 제거는 처치/보상으로 세지 않는다.
- 실제 규칙 모드: 새 로컬 세션으로 재시작, 임시 소환/수치/적 생성 금지, 서버 실제 스탯 조회 실패 시 거부, 실제 연속 Wave 실행 연결.
- 유닛별/팀 실제 HP 감소, 초과 피해, 처치, TTK, Gold, Wave 및 비교 기준. 발사 시 개체 generation을 보관하여 이동/합성 뒤 과거 투사체를 새 칸 유닛에 귀속하지 않는다. 독성 피해는 원인 투사체의 개체에 포함하고 귀속 불가 피해만 별도 행으로 표시한다.
- JSON은 시작 조건·현재 컨트롤과 **내보낸 시점**의 보드 ID/슬롯/기본 수치/DNA/공명 및 생존 적 상태를 포함한다. CSV는 개체별 측정 요약이다. 설정 불러오기는 컨트롤 설정만 복원하며 보드 프리셋 복원 기능은 아니다.
- 실제 등록된 외형 우선. 미등록 종은 기본 모델이며 명시적 디아드/메카론/퍼펫티어 미리보기는 외형만 바꾼다(종/스킬/스탯 변경 없음).

## 승인된 전투 정책 보완

- 전 등급 Injector 즉시 Active, 기존 DNA 교체, Merge 결과 즉시 활성, Mythic 도달 추가 활성화 비용 없음.
- 기존 서로 다른 DNA 50% 선택 및 확률·가격 데이터 불변.
- Fusion `ProcessKidnap` 공통 경로에서 RUNNING만 허용. CLEARED/FAILED는 비용·횟수·보드 변경 전 거부. Wave 사이 RUNNING은 허용.
- Java legacy pending-only를 active로 정규화, active 우선. DTO 필드 유지. Injector/합성 경로 현행화.
- 서버 해금 컬렉션 접근 중 LazyInitializationException을 발견하여 `processMerge`에 read-only transaction 경계 추가.
- Merge/Mutation/Resonance의 종료 후 행동은 이번 종료 guard 범위 밖.

## 확인된 결과

### 최종 추가 검증 (2026-11-29)

- FREE에서도 양쪽 배치 상태로 canonical 연속 Wave 시작을 허용했다. 시작 시 임시 적/관측을 정리하고 측정을 초기화하며, 이후 임시 적 생성/제거는 막는다. 재시작 경계는 새 세션이다.
- 집중 EditMode 56/56 통과: Showroom 10 + BattleWaveStateAuthority 46. job `f469e8e9b745469c805d529f7885331d`.
- 통합 테스트 도구 job `31c0e99e41084fbba8dbab18564bbc0f`는 도메인 재로드 뒤 결과 콜백이 유실되어 미확정으로 보존했다. Editor.log에는 실제 실행이 기록되나 도구 결과로 PASS 주장하지 않는다.
- 대안으로 직접 Play에서 `ActualBoardMutationMergeMetricsAndTerminalKidnapStayConsistent`의 동일 assert 코루틴을 실행했다. 5등급 Injector 주입 전→후 SWIFT canonical 공격속도/공격 배율, DNA 교체, 반복 snapshot 재적용 시 배율 중첩 없음, 4구간 Merge 상속, 100HP 실제 피해·처치, 이동 시 사거리100 유지, normal/Daily 상태 flag에서 CLEARED/FAILED Kidnap 비용·횟수·보드 불변, Wave 사이 RUNNING 납치 허용, FREE 양쪽 2유닛으로 canonical Wave2 진입까지 오류0 확인. 이는 명령/API 스모크이며 사람/실제 포인터 검증을 대체하지 않는다.
- 직접 확인 후 Wave4까지 진행. FREE→RULES 새 세션: 보드0/적0/Gold300/Wave0, 임의 authority 소환 거부. 실제 납치 1유닛은 manual=false·서버 실제 공격력10, 실제 Wave1 시작 성공.
- RULES→FREE 새 세션: 보드0/적0/Wave0/Gold300/Runner1 확인.
- 캡처 `Client/Captures/balance-v2-final-free-wave.png`, `balance-v2-final-preview.png` (1185×743 실제 Game View).
- 최종 API 스모크 중 Console 오류0. 실제 Client RPC 원격 양방향, 마우스 드래그, 1920 화면 및 사람 인수는 여전히 별도 검증 항목이다.
- 최종 cleanup 독립 재리뷰 PASS: 임시 적 despawn 전 피해 이벤트 구독/관측 목록 제거, canonical Wave 시작 후 임의 제거 차단 확인. PM이 집중56/56 job을 직접 재조회했다.
- 마감 상태: Unity Play=false/컴파일=false/쇼룸 씬 dirty=false 확인. 검증 전용 127.0.0.1:18085 임시 메모리 DB 서버 종료 및 리슨 포트 해제 확인. 기존 계정 서버/DB 변경 없음.

- Unity 스크립트 컴파일: 최종 오류 0.
- 초기 `BattleBalanceShowroomTests` 9/9 통과 후 canonical ID 정확성 1건을 추가했다. 최종 10/10 결과는 위 집중56/56에 포함된다.
- 직접 Play: 실제 상하 보드/행성 표시, ID29 1개 소환, 서버18085 Lv1 실제48종 조회 성공.
- 직접 Play: 공격력100/사거리20, 정지 표적 HP1000 → 측정 피해1000/처치1 확인.
- 캡처: `Client/Captures/balance-v2-first.png`, `balance-v2-preview.png` (초기 작업 캡처, 최종 인수용 아님).
- 서버 최종 전체 회귀 602/602 PASS. PM이 XML 결과와 BUILD SUCCESSFUL을 확인했다. 출시 안정성 보완까지 포함한 수치이며 쇼룸만의 테스트 수가 아니다.

## 미확정 / 다음 검증

- 실제 외형 연결: `Battle/UnitProfiles`의 정식 ID 등록 asset 0개. 개발 별칭과 정식 종 매핑을 동일시하지 않았다. [등록·승격 절차](../BALANCE_LAB_GUIDE.md)에 따라 승인된 포즈 시트부터 연결한다. 초기 캡처의 몬스터 기본 표현은 아래 후속에서 보완했다.
- MCP PlayMode job 2건은 결과 콜백 유실로 미확정이며 통과 수에 합산하지 않는다. 최종 동일 assert 코루틴의 직접 Play 실행은 위 대안 검증 결과로 구분한다.
- 실제 입력 드래그·Merge·Injector, 패널 클릭 시 선택 유지, viewport 밖 드롭 취소.
- FREE↔RULES 새 세션 초기화와 실제 연속 Wave 진행은 API 스모크 통과. 실제 버튼 입력과 보스 제한시간 전체 시나리오는 별도 검증.
- 실제 정상/일일 세션 terminal Kidnap 비용·횟수·보드 무변경, Client RPC 진입 포함. 현재 테스트는 로컬 권위 경로를 대상으로 작성됨.
- 1920/1000 폭 최종 화면 검증, 저장 파일 I/O 실패 처리, CSV 소비자 roundtrip 확인.
- 사람 인수 게이트는 미완료.

## 해석 제한

- 실제 규칙 모드는 현재 P1 명령만 조작하며 P2 직접 조작/계정 해금 스냅샷은 연결되지 않았다. 2인 협동 클리어 조건 전체 재현으로 주장할 수 없다.
- 자유 보스 타이머는 실제 패배 판정이 아니다. 실제 규칙 모드는 기존 executor의 보스 타이머를 사용한다.
- 자유 실험은 지정 시작 Gold, 실전 규칙 모드는 500 고정이다. 위의 RULES 300 기록은 변경 전 검증이다.
- 측정 정지는 게임을 멈추지 않고 관측만 멈춘다. TTK는 활성 측정 구간 기준. 측정 초기화 전 발사한 탄과 그 DoT는 새 구간에서 제외한다.
- 사거리 원은 수평 투영, 실제 공격 판정은 기존 3D 거리다.
- 실제 원격 dev 확인은 PR123 merge까지이며 동료의 이후 미공유 commit을 포함했다고 주장하지 않는다.
- 재현 설정이 같아도 난수 seed 고정 기능은 없어 결과가 같다는 보장이 없다. 여러 번 반복하여 분포를 비교해야 한다.

## 후속 점검 — 외형·실험 재현성

- 공식 목록의 ID와 등급으로 등록한다. 기존 로비 초상화 7개 유지, 정식 신규 전투 프로필 0개. 개발 예시는 실험용이다. 실전 연결은 명시적 승인 플래그가 있는 프로필만 사용한다. 개발 Override 전환 시 동일 뷰를 재사용하며, 등록 테스트는 실제 Resources와 분리한다.
- 일반·정예·보스 실전 그림을 별도 쇼룸 세션에서도 연결했다. 90도 카메라에 맞춰 그림만 보정하고, 그림을 가리는 작은 등급 배지를 정리했다. V1·V2 모두 WAVE_BOSS를 보스 레인으로 분류한다.
- 현재 모드/행성/시작 골드와 예약 조건, 토글 상태, 생존 수 및 평균 처치 시간을 구분한다. 잘못된 수치 입력은 적용을 막는다. 저장 실패를 표시하고 같은 초에 내보낸 파일의 이름 충돌을 방지한다. 전투 종료 때 측정 시간 및 피해를 고정한다.
- Unity Editor의 실제 쇼룸 Play에서 `ActualBoardMutationMergeMetricsAndTerminalKidnapStayConsistent` 코루틴 직접 실행 통과. 3종 그림/레인·제거, 다섯 등급의 인젝터 적용·교체와 4회 등급 전환, 신화 후보 중 삭제 거부 시 수치 보존, 이동 후 사거리 및 HP 100 처치, 일반/Daily 종료 Kidnap 차단, 실제 Wave 2 진입 후 CLEARED 상태 주입으로 결과 고정 확인. 최종 보스 완주나 원격 RPC, 사람의 드래그 검증은 아니다.
- 캡처 `Client/Captures/showroom-polish-1185.png`는 디아드 미리보기 사용. 1920×1080에서 보스 경로와 타이머를 확인했다. 일부 Unity MCP 캡처에서 Editor.log의 ScreenshotUtility.CaptureCompositedAfterFrame 재진입 경고와 일시정지가 발생했다. 자동화 캡처의 정지 화면을 프레임 성능 근거로 사용하지 않는다.
- 독립 리뷰에서 표시 전환 및 테스트 격리, 제거 거절, 측정 종료 문제를 지적해 수정 후 재검토했다. 첫 정식 프로필 등록 뒤 실제 두 PC의 첫 발·명중 표시와 통신량, 개별 포즈 기준점을 확인해야 한다.
