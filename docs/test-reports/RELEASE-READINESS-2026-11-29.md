# 출시 준비 감사와 안정성 보완

- 기준일: 2026-11-29
- 작업 브랜치: `feature/user-clan-shop-jwt-validation`
- 범위: 사용자 승인에 따른 서버·클라이언트 핵심 흐름 감사, 확인된 결함 수정. 가격·확률·보상·성장 공식은 변경하지 않았다.
- 판정: 아래 기능 보완은 자동 검증 및 독립 코드 리뷰를 통과했다. 전체 출시 승인, 실기기 UI 인수 또는 운영 인증·매칭 완료 판정은 아니다.
- 커밋·푸시 없음. 개인 Photon/ProjectSettings 변경, 패키지 meta 삭제, 기존 캡처는 반영 대상에서 분리한다.

## 수정한 문제

| 영역 | 문제 | 수정 |
|---|---|---|
| 클랜 | 빈 이름의 입력 오류를 저장소 고장으로 처리해 모든 변경 작업이 잠김 | 입력 검증과 저장 실패를 분리. 실제 저장 실패는 계속 전송 차단 |
| 클랜 | 글자 수 초과·잘못된 입력에서 폼이 닫히고 작성 내용 소실 | 서버 정책에 맞는 Unicode 문자 수·허용문자 검증, 오류 시 폼 유지, 재입력 draft 보존 |
| 강화 | 잘못된 상태 응답에서 요청 중 상태가 남아 닫기 불가 | 파싱·필수 필드·ID·수치 검증, 실패 시 닫기 복구 |
| 강화 | A 유닛을 본 뒤 B 조회가 실패하면 A의 강화 가능 상태가 남음 | 새 조회 시 강화 가능 상태 무효화. 유효한 B 응답 전 강화 차단 |
| 강화 | 비용·보유량 누락이 기본 0으로 표시될 수 있음 | 현재 응답 계약의 필수 필드 존재·형식 검증 |
| 퀘스트 | 보상 응답 파싱 오류 또는 wallet 누락 시 요청 잠금 | 실패 복구, 자동 POST 재전송 없이 보드 GET 재조회 |
| 퀘스트 | 빈 wallet 객체가 0원 응답으로 인정됨 | 필수 재화 필드 존재·정수 범위 확인. 명시적인 0은 허용 |
| 퀘스트 | 지급 후 응답 유실 복구에서 상단 재화가 이전 값으로 남음 | 검증된 같은 계정의 복구 조회 지갑만 반영 |
| 계정 전환 | 이전 계정의 늦은 응답 또는 버려진 요청 잠금이 남을 수 있음 | 요청 세대·계정 범위 확인, 새 요청을 건드리지 않고 이전 잠금 복구 |
| 전투 정산 | 동일 requestId의 경합 복구에서 다른 세션 결과를 성공으로 반환 | 일반 재시도·경합 복구·Writer 재사용 모두 세션/해시/맵 검증. 충돌은 보상·퀘스트·입장 완료 처리 전에 거부 |

## 검증 결과

- 서버 최종 전체: **602/602 PASS**, 실패·오류·스킵 0. `server/build/test-results/test/TEST-*.xml` 합산, `server/build/release-readiness-regression.log` BUILD SUCCESSFUL.
- 정산 집중: **46/46 PASS** — 새 경합 복구 15, 통합 27, API 3, E2E 1. 실제 스레드 경합 부하 시험을 새로 수행한 것은 아니며 새 회귀는 결정적인 mock 분기 검사다.
- Unity UI 집중: **173/173 PASS**, 실패·스킵 0. `ClanClientTests`, `UpgradeLabUiTests`, `QuestClientContractTests`, `LobbyMidnightSocialUiTests`, `AlienUpgradeFlowTests`.
- Unity UI 결과 job: `f3b1e8e25e9344f083d40ae493f795a1`. PM이 MCP 결과를 직접 재조회했다.
- Unity 컴파일·Console 오류 0 확인. 변경 diff 공백 검사 통과.
- UI 독립 리뷰: 최초 3건(빈 wallet, 이전 강화 가능 상태, 복구 지갑 동기화) 지적 후 수정 확인. 최종 필수 수정 0.
- 정산 독립 리뷰: PASS, 필수 수정 0. 보상 공식·DTO·DB 구조 변경 없음.
- NO HTTP 클랜 격리 화면 1080×1920에서 런타임 생성 버튼 콜백 → 빈 이름 검증 → 오류 안내와 폼 유지 확인. 실제 손 터치/네트워크 생성 성공 시험이 아니다.
- 캡처: `Client/Captures/release-clan-midnight-1080x1920-1.png`, `Client/Captures/release-clan-validation.png`. 격리 화면에 실제 Midnight 테마를 바인딩하고 단색 배경을 사용했으며 SampleScene 전체 로비 캡처가 아니다. 씬·프리팹 저장 없음.

## 출시 전 남겨둔 문제

| 우선순위 | 항목 | 다음 작업 |
|---|---|---|
| 높음 | 노치 안전 영역 | 로비 HUD·팝업·컬렉션의 공통 상단/좌우 안전 영역 정리. 배경은 전체 화면 유지. iPhone·Android 화면비별 확인 |
| 높음 | 쇼룸 실제 외형 완결 | 정식 유닛 ID별 profile 등록 0개. 기존 아트의 정식 ID 연결 및 몬스터 기본 표현 경로 확인. 현재 수치·전투 검증과 외형 완료를 구분 |
| 높음 | 운영 진입 경로 | 기존 유예된 Google/Apple 실제 연동·모바일 보안 저장·trusted matchmaking/Photon identity·운영 E2E 연결. 테스트 Battle 직행으로 우회하지 않음 |
| 높음 | 실제 구매·입력·전투 인수 | 구매/광고 SDK/드래그/연속 클릭/2클라이언트 종료·재접속/기기 키보드와 담당자 최종 인수 |
| 중간 | 상단 재화 + 터치 폭 | 시각 44 단위와 실제 터치 영역을 분리하되 수량·옆 버튼과 겹치지 않도록 전체 HUD 검증과 함께 변경 |
| 중간 | 빈 상태와 준비 중 표시 | 메인 진행 정보·XP 실제 계약·콘텐츠 미연동 상태를 출시 범위에 맞게 연결하거나 숨김 결정. 가짜 기록·XP를 표시하지 않음 |
| 중간 | 클랜 상세 대기시간 | 재가입 대기 경계에서 목록/상세의 경과시간 반영과 재조회 동작 확인 |
| 중간 | 경제 안내 | 숨기기로 한 상품 구매 횟수 문구는 복원하지 않고 갱신 시각 안내 위치만 별도 검토 |
| 후속 | 지속적인 밸런스 실험 | 실제 아웃 강화·공명·DNA·행성별 Wave 조건으로 반복 측정. 원본 밸런스 파일 변경은 별도 검토 후 적용 |

## 의도된 제한과 기존 방어

- 운영 OAuth·매칭·광고 SDK의 유예는 이번에 임의 활성화하지 않았다. 테스트 계정/광고/정산 경로를 운영으로 열지 않는다.
- JWT 서명·발급자·대상·만료·세션 폐기, refresh 재사용 감지, 상점 잠금·영수증·광고 중복 차단, 교배 소유권·잠금·정수 초과 방어, 클랜 권한 검사를 읽기 감사했다. 이 감사가 모든 공격에 대한 보증을 의미하지는 않는다.
- `/api/game` 및 기존 전투 정산은 개발 localhost 한정 경계로 분리되어 있다. 운영 무인증 API라고 오인하여 경계를 바꾸지 않았다.
- 현재 호스트 방식의 전투 결과 신뢰 한계와 전용 서버 전환 여부는 기존 운영 테스트 결정 사항으로 유지한다.
- 전투 정산 보상 잠금의 다중 사용자 순서에 대한 실제 부하 검증은 후속이다. 재현되지 않은 교착 가능성을 확정 결함으로 기록하지 않는다.

## 변경 파일

클라이언트:

- `Client/Assets/Scripts/Ui/Clan/ClanClientContract.cs`
- `Client/Assets/Scripts/Ui/Clan/ClanController.cs`
- `Client/Assets/Scripts/Ui/Clan/ClanView.cs`
- `Client/Assets/Scripts/Ui/Alien/AlienDetailController.cs`
- `Client/Assets/Scripts/Shop/Gacha/Core/AlienUpgrade/AlienUpgradeFlow.cs`
- `Client/Assets/Scripts/Ui/Quest/QuestClientContract.cs`
- `Client/Assets/Scripts/Ui/Quest/QuestController.cs`
- `Client/Assets/Editor/Tests/ClanClientTests.cs`
- `Client/Assets/Editor/Tests/UpgradeLabUiTests.cs`
- `Client/Assets/Editor/Tests/QuestClientContractTests.cs`

서버:

- `server/src/main/java/com/denfense/server/service/BattleSettlementService.java`
- `server/src/test/java/com/denfense/server/service/BattleSettlementRaceRecoveryTest.java`

동시에 진행한 쇼룸·DNA·종료 후 Kidnap 보완은 [별도 보고서](P0-11-SHOWROOM-BALANCE-V2.md)에 구분한다.

## 후속 회귀 및 모바일 보완 (위 초기 기록 이후)

- 로비 헤더·탭과 별도 퀘스트·강화·교배 팝업에 안전영역을 적용한다. 배경은 전체 화면 유지. 재화 + 그림 44×44는 유지하고 터치 폭을 가변으로 늘렸다. 9자리 수량 및 좁은 화면의 교배 4열 배치를 검사했다.
- 클랜: 가입 대기 종료 시 목록·상세 버튼이 함께 갱신된다. 상세창은 소개 길이에 따라 높이를 맞추고 소개만 스크롤한다. 차단막은 불투명하며 고정 가입/닫기 버튼과 짧은 화면(가용 높이 450) 회귀 검사를 추가했다.
- 주요 파일: MidnightHeaderPresentation, MidnightLobbyPresentation, MidnightSecondaryPresentation, QuestUiView, AlienDetailController, UpgradeLabPresentation, MythicBreedingUiView, ClanController, ClanView 및 LobbyMidnightUiTests, ClanClientTests. 관련 독립 리뷰 후 좁은 화면 수정까지 재검토했다.
- 서버/변환 도구는 코드를 추가 수정하지 않고 오프라인 전체 재실행: test 602, balanceToolTest 84, 실패·오류·스킵 0. Unity 최종 EditMode 1,230/1,230 PASS(64개 테스트 클래스 지정, job 98b252b3bacc4541bafb6d01af45a246). 중간 실행/집중 테스트는 합산하지 않았다. Play 전환 테스트는 이 수치에서 제외. 초기 실행 시간 초과 후 Editor 임시 씬 저장 확인을 취소하고 깨끗한 원래 씬에서 재실행했다.
- Unity Editor에서 SampleScene 228개·Battle 91개 오브젝트 확인: 누락 스크립트와 깨진 프리팹 0. 기본 빌드 목록은 Battle만 활성화되어 있다. 정식 로그인→로비→매칭→전투의 빌드 진입 경로 확정이 필요하다.
- 실제 계정 없는 격리 테스트 화면: 상점 1080×2340 상단과 1080×1920 끝 스크롤, 클랜 목록과 상세 버튼 호출 확인. 최종 상세는 Unity 자체 캡처 `Client/Captures/clan-detail-verified-2340.png`. 전체 로비나 실제 노치 기기 검증은 아니다. 실제 모바일 터치·키보드, 2인 전투, 운영 로그인/매칭·광고와 사람 인수는 남아 있다.

## 2026-12-19 — 상점·퀘스트·교배·클랜 후속

- 상점: 뽑기 제목과 수정 간격, 가격과 화폐 아이콘 중앙 정렬, 일일 카드 그림·상품명 여백, 구매 완료 중복 표시, 광고 비활성 안내를 조정했다. 메인과 콘텐츠의 준비 안내를 정리하고 내 유닛 긴 수량의 공간을 늘렸다. 가격·확률·그림·매칭 개방 정책은 유지했다.
- 상점 응답: 지갑 항목 누락과 실제 0을 구별한다. 구매 시 확정한 가격과 영수증의 상품·슬롯·보상·뽑기 집계를 대조하며, 할인 소진 직후의 다음 가격과 과거 결제액을 혼동하지 않는다. 불확실한 응답은 재시도 정보를 보존하고 명시적 상품 없음 응답은 별도 처리한다. 탭 이동 후 이전 광고 콜백은 적용하지 않는다.
- 퀘스트: 일간·주간 기준시각을 통일하고, 재화 한도를 넘기는 보상은 수령 처리 없이 전체 보류한다. 수령 확정 후 목록 갱신만 실패한 경우와 수령 여부 미확정을 구분하고 최신 목록을 받기 전까지 재수령을 잠근다. 교배 가속은 초 미만 잔여 시간까지 올림하고 다른 교배 명령과 요청 ID를 공유하지 못하도록 했다.
- 클랜: 명단·신청자 표시명 조회를 일괄 처리하고 클랜장·부클랜장만 신청자 조회 및 관리가 가능하도록 했다. 명단 정렬, 게스트 표기, 복수 계정 연동, 일반 멤버와 역할 누락 상태, 1명과 멤버 5명+신청자 5명의 상세 질의 수를 검사한다.
- 직접 확인: Unity 6000.3.4f1 Client의 P2_06_01_Shop_Test에서 Midnight 배경을 임시 적용한 격리 화면. `Client/Captures/shop-detail-before-2340.png`과 `shop-detail-after-2340.png`은 1080×2340, `shop-detail-purchased-1920.png`은 1080×1920 구매 완료·끝 스크롤 상태. 광고 비활성 문구 및 버튼 상태 확인. 실제 계정 거래·실기기 터치·전체 로비 통합·운영 광고·사람 인수는 미검증.
- 집중 검증: Java 교배·퀘스트 34건, Unity 퀘스트·교배·소셜 59건. 상점 지갑 누락 테스트의 JSON 속성 삭제 오류를 수정한 뒤 상점·로비·뽑기·퀘스트 232/232 통과(job a5590345e75f4c6ea187f170b18a95a6). 독립 정적 재검토 필수 수정 0. Unity 전체 첫 시도는 MCP 초기화 시간 초과로 집계에서 제외했다.
- 서버 최종: `test balanceToolTest --rerun-tasks --offline` 빌드 성공, 테스트 결과 XML 기준 Java 609/609·변환 84/84 통과, 실패·오류·스킵 0. 기존 MockBean 등 사용 중단 예정 경고는 남아 있다.
- Unity EditMode 중간 실행(job 089ecbe484bd49a9a18a32e9892ffba8): 1,255건 중 쇼룸 배치 1건 실패. 미리보기 카메라가 9:16 GameView를 상속했는데 프레이밍만 0.9로 계산해 좌측 경계가 벗어났다. 실제 쇼룸은 표시 영역에서 비율을 구해 전달한다. `BattleShowroomConceptTests`에서 0.9와 9:16을 각각 카메라와 계산 양쪽에 명시했다. 런타임·화면 경계 허용치·리본 두께/개수는 그대로다.
- 최종 Unity 1080×1920: EditMode 64개 클래스 1,256/1,256 통과(job 7172d6cc2fa04dc793eb40cca64d9201, 실패·스킵 0). 집중/중간 결과는 합산하지 않았다. PlayMode 전체 테스트는 제외. 테스트 후 원래 BattleBalanceShowroom 씬·Free Aspect·Play 중지·씬 미변경을 확인했다. 커밋·푸시 없음.
