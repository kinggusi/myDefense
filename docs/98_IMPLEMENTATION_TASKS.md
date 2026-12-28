# 왹져 디펜스 구현 작업 분해표

> 기준 문서: `docs/99_MASTER.md`
> 기준일: 2026-07-18
> 목적: 두 명의 담당자가 Codex에 한 작업씩 전달할 수 있도록 남은 구현을 겹치지 않는 단위로 분리한다.

## 0. 사용 방법

> 사용자 지정 User/System — [Android 스테이징 빌드 최적화](../deploy/android/README.md#5-스테이징-빌드-시간과-캐시) **검증 대기**: CI 전용 IL2CPP 빠른 빌드와 용량 제한 임포트 캐시를 추가한다. 실제 Actions 최초·캐시 적중 실행 시간, Firebase 배포 및 Android 기기 전투 성능 비교가 남았다.

> 사용자 지정 User/System · [USER-EDITOR-STAGING](test-reports/USER-EDITOR-STAGING.md) **부분 완료**: Windows Unity Editor에서 `Tools/MyDefense/Server/Local` 또는 `Staging` 선택 후 SampleScene을 재생한다. Staging은 별도 승인된 게스트와 해당 세션의 Photon 설정 복사본을 사용한다. Editor와 비개발 Android의 Fusion 전투 상태 크기·명령 번호 불일치를 수정했다. 자동 검증·독립 리뷰 통과. 두 담당자의 호스트 교대 실기 검증 대기.

> User/System · 로컬 작업 통합 **검증 대기**: [로비 화면](UI-LOBBY-SCREENS.md)·신화 초상화 41~44, [쇼룸 및 밸런스](BALANCE_LAB_GUIDE.md), 로컬 DB 경로, [모바일 보안 저장소](test-reports/AUTH-MOBILE-STORAGE-2026-10-15.md), [스테이징 트래픽 감시](../deploy/staging/README.md)를 통합한다. Android 승인 및 매칭 조건과 B40~B54 전투 변경을 유지한다. iOS는 저장소 소스만 포함하며 Xcode·실기 검증 및 배포는 미완료다. Android 로비와 두 기기의 전투 진입은 두 담당자가 확인하기 전까지 완료로 처리하지 않는다.

> 2026-12-28 Battle · [B54 발밑 등급 효과](test-reports/BATTLE-B54-GRADE-FOOTLIGHTS.md) · 노말은 흰빛, 에픽부터는 등급별 빛과 불티를 표시한다. 선택·합성 표시와 변이 아이콘을 유지했다. Unity 선별 296건, 화면 검사 2건, Windows 개발 빌드와 독립 검토를 통과했다. 두 PC와 휴대폰은 **검증 대기**다.

> 2026-12-27 Battle · B49 드래그 판정 · 손을 뗐을 때 출발 칸 중심에서 목표 칸 중심까지 70% 이상 이동해야 이동·교환·합성·인젝터 사용을 요청한다. Unity 215건과 Windows 개발 빌드를 통과했다. 두 PC와 휴대폰은 **검증 대기**다.

> 2026-12-27 Battle · [B48 유닛 한 번 선택](test-reports/BATTLE-B47-UNIT-CARD.md#b48-유닛-한-번-선택) · 간편 메뉴를 제거하고 탭 한 번으로 상세창을 연다. Unity 202건, Windows 개발 빌드, 오프라인 HTML 6개 해상도 통과. 두 PC와 휴대폰은 **검증 대기**다.

> 2026-12-27 Battle · [B47 유닛 정보와 판매·변이](test-reports/BATTLE-B47-UNIT-CARD.md) · 선택한 유닛 위에 상세창을 열고 공격력·공속·사거리 아래에 스킬과 DNA를 세로로 배치했다. 판매는 금액을 한 번 더 눌러 확정하고 변이·재변이는 한 번에 요청한다. 두 PC와 휴대폰은 **검증 대기**다.

> 2026-12-27 Battle · [B42 코너 이동·보스 순환·유닛 판매](test-reports/BATTLE-B42-ROUTE-SALE.md) · 개인 경로의 표시 좌표와 동기화 좌표를 분리하고 보스에 양쪽 일반 몬스터 경로를 적용했다. 노말 전용 납치 검증과 본인 유닛 판매를 추가하고 DNA 타격을 확인했다. Unity 선별 회귀 검사 593건, 두 에디터 26단계, Windows 빌드 통과. 판매가는 임시이며 두 PC와 휴대폰은 **검증 대기**다.

> 2026-12-26 Battle · [B41 후반 밀집 전투와 보스 표시](test-reports/BATTLE-B41-CROWD-BOSS.md) · 9개 행성의 몬스터 정지 동작, 밀집 시 체력 바와 보스 체력 표시를 조정했다. Unity 선별 검사 581건과 최종 입력 수정 후 관련 검사 170건, 독립 에디터 간 동기화 22단계와 Windows 빌드 통과. Windows 2인 실행과 휴대폰 실기는 **검증 대기**다.

> 2026-12-26 Battle · [B40 전투 보드와 미스틱 증강](test-reports/BATTLE-B40-BOARD-AUGMENT.md) · 밀집 배치, 착지, 중앙 통로 체력 바와 명중점, 예비 미스틱 번호와 공격 연출을 조정했다. Unity 선별 검사 564건, 독립 에디터 간 동기화 22단계, Windows 빌드 통과. Windows 2인 실행과 휴대폰 실기는 **검증 대기**다.

> 사용자 지정 User/System — [Android 테스트 앱 자동배포](../deploy/android/README.md) **검증 대기**: 공개 dev의 Client 변경만 표준 러너로 빌드. 스테이징 전용 키로 전환(기존 디버그 서명 앱은 최초 재설치 필요). 비용 차단·환경 비밀 등록·Firebase 권한 연동과 수동 검증·전용 키 앱의 후속 업데이트 확인 전에는 자동 발송을 켜지 않는다.

> 사용자 지정 User/System — [승인 계정용 게임 API](../deploy/staging/README.md) **검증 대기**: 상점·유닛 상세 등 HTTPS 허용 경로, 퀘스트·일일 현황, 승인된 두 계정 간 매칭 및 Android 밸런스 로딩. 서버 및 Nginx 적용, 실기기에서 승인·차단과 두 계정의 전투 검증 필요.

> 사용자 지정 P1-5-7 — [Android 게스트 로그인·스테이징 테스트 계정](test-reports/AUTH-ANDROID-STAGING.md) **검증 대기**: Android Keystore, 게스트별 승인·차단, 최초 HTTPS 관리자 설치 도구. 서버 배포·HTTPS 설정 적용 후 실기기 재접속과 두 담당자의 확인이 필요하다.

> 사용자 지정 User/System — [Lightsail 스테이징](../deploy/staging/README.md) **부분 완료**: H2 유지, MySQL 8 전용 API·Flyway 분리, JWT/DB 환경 설정, dev 빌드 검증·배포 구성. dev 분리본 서버 테스트 636건·배포 JAR 빌드 및 배포 모의 테스트 7건 통과. 분리 전 로컬 격리 MySQL 8.0.46의 빈 DB 마이그레이션·재기동·게스트/JWT/상점 확인. 원격 CI·Lightsail 설치/복구·HTTPS·Android·실전 매칭은 미검증. 운영 인증 유예와 개발 전용 경로 제한 유지.

> 2026-12-26 Battle · [B39 입체 전투 발판과 미스틱 크기](test-reports/BATTLE-B39-ORBITAL-DECK.md) · 두 발판의 전면 단면, 중앙 통로 한 줄과 타격점, 발과 오라 위치, 미스틱 16종의 5% 확대를 반영했다. 최종 Unity 선별 검사 531건과 Windows 개발 빌드 통과. 두 담당자의 직접 확인은 **검증 대기**다.

> 2026-12-26 Battle · [B31 아군 전투 자세와 행성 적 27종](test-reports/BATTLE-B31-PLANET-ART.md) · 아군 3종의 준비 원화, 적 주시와 복귀, 행성별 일반·엘리트·보스 외형을 반영했다. Unity 고유 검사 509건과 Windows 개발 빌드를 통과하고, 로컬 Fusion 교전 영상 2편을 제작했다. 두 클라이언트와 모바일 실기 확인은 **검증 대기**다.

> 2026-12-25 Battle · [B30 전투 조작과 연출 1~4차](test-reports/BATTLE-B30-COMBAT-POLISH.md) · 두 Editor의 전투 상태 18단계와 크기·봉인 12칸을 대조했다. 등급·변이·공격 표현, 선택 상세·변이·강화창, 행성별 적과 보스·배경·음향을 보완했다. 선별 검사 508건(격리 전용 4건 포함)과 Windows 개발 빌드, 독립 검토를 통과했다. 양 담당자의 직접 조작과 실기 청감은 **검증 대기**다.

> 2026-12-25 Battle · [B27 전투 크기·선택 초상·증강](test-reports/BATTLE-B27-BOARD-AUGMENT.md) · 두 시점의 외형 크기 통일과 대기 모션, 개인별 변이 권한을 반영했다. 통합 기준은 전투 후보 18종(29~46)이다. 미해금 미스틱도 선택할 수 있고, 계승 DNA는 봉인되며 직접 주입·변이·재변이를 할 수 없다. **담당자 검증 대기**.

> 2026-12-25 Battle · [07 도감 전투 외형](test-reports/BATTLE-B23-ROSTER-07.md) · 7계열 4등급과 미스틱 16종, 종별 크기, 등급 오라, 변이 아이콘, 증강 초상화를 적용했다. Unity 선별 256건과 Windows 개발 빌드, 독립 재검토 통과. 공용 실행 파일 복구 및 양 담당자 직접 확인 전까지 **검증 대기**다.

> 2026-12-24 Battle · [유닛 선택 표시](test-reports/BATTLE-B22-TILE-FOCUS.md) · 선택한 유닛에 청록색 조준선과 은은한 바닥광을, 합성 가능한 짝에 초록색 이중 화살표를 적용했다. Unity 선별 검사 232건, Windows 개발 빌드, 독립 검토 통과. 양 담당자 직접 확인 전까지 **검증 대기**다.

> 2026-12-25 · [로비 18종 일괄 적용](test-reports/LOBBY-18-REVIEW.md) **검증 대기**. 메인·상점·내 유닛·교배·콘텐츠·퀘스트·클랜·협동·시작 화면의 표현과 로비 진입 동선을 점검한다. 서버 정책·전투 변경 없음. 실기기·두 담당자 인수는 별도.

> 2026-12-25 · [로비 18개 화면 순서](UI-LOBBY-SCREENS.md) 02 [P2-6-1-SHOP-UI](test-reports/P2-6-1-SHOP-UI.md) **검증 대기**. 상점 시안 반영, EditMode 483/483 및 독립 리뷰 PASS. 실기기·두 담당자 확인 대기. 상위 상점 정책과 기능 상태는 유지한다.

> 2026-12-25 · [P1-ALPHA-LOOP-MAIN 메인 시안 대조](test-reports/P1-ALPHA-LOOP-MAIN.md) **검증 대기**. User/System 메인 표시만 변경. 선택 EditMode 477/477 및 독립 리뷰 PASS. 실기기·두 담당자 확인 전이며 상위 전투 과제 상태는 유지한다.

> 2026-12-24 User/System · P0-11-SHOWROOM-BALANCE-V2 [일반 28종·태양 난이도·정식 웨이브 반복](test-reports/SHOWROOM-ROLES-2026-12-24.md) **로컬 구현·자동 검사 통과 / 실제 2인 인수 대기**. 일반 공격 28종·주기 공격 8종, 보스 우선 전환, 기본값 DB 갱신, 태양 보스 2.7배, 쇼룸 반복 납치 순서 구분. 신화 추첨·비용 유지. 서버 622+변환 84, Unity 선택 362, 고정 표적 128회, 정식 전투 49판(기존 순서 대조 포함)과 첫 보스 분리 40판. 태양 Lv.40 신화 2·6종 각 6/10. 목표 70% 기준 W80 권장 레벨 미확정.

> 2026-12-24 User/System · P0-11-SHOWROOM-BALANCE-V2 [반복 안정성·9행성·유닛 비교](test-reports/SHOWROOM-CAMPAIGN-2026-12-24.md) **부분 완료 · 검증 대기**. dev f0c7280 + 로컬 성장 시뮬레이터의 격리 사본. 태양 Lv.1 단축안 10·50·100판 모두 전투 패배와 기록 재조회 확인. 9행성 각 1판 중 수성 W40·태양 W60 실패, 해금 조건 대조 재전투 4건, 유닛 고정 표적 101건, 재질 누적 대조 20판. 정식 코드·밸런스 미변경. 다음은 재질 처리 개선 검토, 해금 격차 대조, 정식 웨이브·실기기 및 두 담당자 인수.

> 2026-12-24 User/System · P0-11-SHOWROOM-BALANCE-V2 [성장 시뮬레이터](BALANCE_LAB_GUIDE.md) **부분 완료 · 검증 대기**. P1·P2별 성장/해금, 로그인 계정 읽기, 자동 반복·분석·실패 보드 재전투 구현. Unity 선별 117건, 서버 조회 관련 17건, 별도 태양 단축안 Lv.1 양쪽 29·30 해금 4배속 연속 실행 검사 1건 통과(첫 판 W10 패배·324.4초·양쪽 29회 납치/5,510 G 소비, 다음 판 각 500 G 재시작 후 중단·기록 및 보드 재조회). 독립 코드 검토 통과. 실계정 전달·10/50/100판 완주·두 담당자 화면 인수 대기. 표본 1건으로 권장 레벨 미확정, 정식 수치 변경 없음.

> 2026-12-24 Battle · [미스틱 증강 버튼](test-reports/BATTLE-B21-AUGMENT-BUTTONS.md) · 후보 선택 버튼과 리롤의 형태를 구분하고 리롤 비용·남은 횟수·잠금 사유를 분리해 표시했다. Unity 선별 검사 93건, Windows 개발 빌드, 독립 검토 통과. 양 담당자 직접 확인 전까지 **검증 대기**다.

> 2026-12-24 Battle · [미스틱 증강 선택창](test-reports/BATTLE-B20-AUGMENT-HUD.md) · 상단 전투 HUD와 프레임을 맞추고 선택·리롤에 왹져 납치 버튼 원본을 재사용했다. Unity 229건 통과, 입력 검사 보강 후 HUD 58건 재통과. Windows 개발 빌드와 독립 검토 통과. 두 담당자의 직접 확인 전까지 **검증 대기**다.

> 2026-12-24 Battle · [B안 유닛 입체감과 증강 화면](test-reports/BATTLE-B19-UNIT-HUD.md) · 40종의 타일 배치와 입체 표현, 등급 배지, 증강 전용 글꼴과 프레임을 조정했다. Unity 241건, Windows 개발 빌드, 독립 검토 통과. 두 담당자의 전투 화면과 조작 확인 전까지 **검증 대기**다.

> 2026-12-24 Battle · [B안 40종과 미스틱 증강](test-reports/BATTLE-B18-AUGMENT.md) · 전투 기본 외형과 보유 후보 3종 카드를 연결했다. Unity 집중 테스트 221건 및 로컬 Fusion 조작·전원 배치 검사 2건 통과. 두 클라이언트 동기화 재검증 및 양 담당자 직접 확인 전까지 **검증 대기**다. 튜토리얼 해금 2종에서 3종으로 변경은 User/System 후속이다.

> 2026-12-23 Battle · [P1-4-6 해왕성 연속 전투](test-reports/P1-4-6.md) · W001~010 두 창 자동 검증에서 노말 유지와 납치·합성 모두 257/257 처치했다. 보스 처치 시간은 각각 18.827초, 7.295초다. 밸런스는 유지하며 실제 조작과 권장 스펙 확인 전까지 **검증 대기**다.

> 2026-12-22 Battle · [해왕성 노말 유닛 초반 전투 확인](test-reports/BATTLE-OPENING-WAVE.md) · 수동 두 창 기본값을 W001로 변경했다. 빈 보드에서 시작 후 각 6회 납치한 독립 세션에서 W001은 24/24, W009는 32/32 처치했다. 연속 진행 및 수동 플레이 확인 전까지 P1-4-6은 **검증 대기**다.

> 2026-12-22 Battle 하단 왹져 납치 버튼에 골드 부족 C안·납치 가능 C+A안·만석 시 다음 비용 유지를 적용했다. 두 창에서 발견한 Client의 1번 필드 오연결을 보완했다. P0-2-5·P0-2-6은 **검증 대기**다. 최종 선별 검사 475/475, 390×844·320×640 Host/Client W079 클리어, 독립 리뷰 PASS. 현재 브랜치 서버로 신화 목록 응답 확인, 관련 Spring 5/5 통과. 실기·재접속·두 담당자 확인이 남았다. [화면과 검증 기록](test-reports/BATTLE-KIDNAP-CONSOLE.md)

> 2026-12-22 Battle 개인 브랜치에서 해왕성 전투판에 A안 미드나이트 프레임을 적용했다. Unity EditMode 선별 검사 140개 통과, 한 PC의 Host·Client 두 창에서 W079 클리어를 확인했다. 휴대폰 실기와 사용자 외형 검수는 대기 중이다. [전투 캡처와 검증 기록](test-reports/BATTLE-NEPTUNE-MIDNIGHT.md)

> 2026-12-21 Battle에서 ID 1~28과 33~40의 방향별 대기·공격을 전투와 캐릭터 쇼룸에 연결했다. 기존 전용 4종을 포함한 40종의 방향별 원화는 [도감](test-reports/BATTLE-ROSTER-40.html)에서 비교할 수 있다. 실기 성능과 사람의 외형 검수, 신화 33~40의 공식 명칭·스킬·해금은 남아 있다. [검증 기록과 후속 작업](test-reports/BATTLE-ROSTER-DIRECTIONS.md)

> 2026-12-23 · 신화 정책 검증: 서버 전체 621/621, Unity 선정 379건 최종 통과(최초 확대 378건 통과, 시작 골드를 500으로 명시한 뒤 관련 92/92 통과). 유료 리롤 후 400골드 상태에서 미해금 신화 변이 거절·미차감 확인. 독립 코드 리뷰 통과. 같은 빌드의 Host·Client 두 창에서 서로 다른 해금 목록, 실제 공격·스킬, 재접속 및 화면 인수는 대기 중이다.

> 2026-12-23 · P0-5-7 / P0-7-2·4·6 / P1-1-5 **부분 완료·검증 대기 유지**. 신화 합성 후보와 후보 리롤은 영구 해금 수와 분리했다. 전투용 18종에서 3종을 제시하며, 미해금 신화도 전투에 참여한다. 미해금 신화의 계승 DNA는 보존하되 봉인하고 인젝터·골드 변이·재변이를 거부한다. 레거시 Java는 단일 추첨 방식을 유지한다. [정책](99_MASTER.md#63-legendary-merge--확정) · [합성 검증](P0_INTEGRATION_TEST_SCENARIO.md) · [변이 검증](P1_INTEGRATION_TEST_SCENARIO.md)

> 2026-12-23 · P0-11-SHOWROOM-BALANCE-V2 **부분 완료 유지**. 태양 Lv.40 단축안 W1~80 공명 5·4 투자 비교 메뉴와 W60 슬롯·DNA 기록 추가. 전략별 2전씩 각 W80 완주 1회·W70 시간 초과 1회. 장부 128건 대조. 두 전략의 우열 및 권장 레벨 확정 보류. W70 고정 보드 대조·실기기·사람 인수 대기. [전투 기록](test-reports/SHOWROOM-INVESTMENT-2026-12-23.md)

> 2026-12-23 · P0-11-SHOWROOM-BALANCE-V2 **부분 완료 유지**. 9행성 W60 원본·단축안 비교 메뉴 및 태양 조합·공명 대조 추가. 고정 보드 22전 중 21회 처치, 태양 단축안 신화 4기에서만 시간 초과(4.91% 남음). 원본·서버 수치 유지. W1부터 투자 순서별 반복, 실기기·사람 인수 대기. [실측과 조정 판단](test-reports/SHOWROOM-W60-2026-12-23.md)

> 2026-12-22 · P0-5-7 / P0-7-6 **부분 완료 유지**. Fusion 단독 쇼룸에서 레전더리 인젝터 사용 후 신화 선택 전후의 복구 스냅샷에 활성 독성 DNA가 유지되고, 추가 골드 차감 없이 신화 첫 기본탄부터 독 피해가 적용됨을 확인했다. Unity 선정 76/76 통과, 독립 리뷰 PASS. 실제 네트워크 재접속과 양 담당자 인수 대기. [검증 기록](test-reports/P0-DNA-FIRST-HIT-2026-12-22.md)

> 2026-12-21 · P0-11-SHOWROOM-BALANCE-LAB / 직접 제작 특수기 연출 **구현·자동 검증, 사람 인수 대기**. Unity 에디터 자유 실험에서만 직격·광역·실제 연쇄 경로, 중독·감속 표시 및 토글 연결. Unity 6000.3.4f1 검증 사본 355/355 통과(Play 포함), 연출 OFF/ON 각각 300 피해, 상태 종료·세션 정리 확인. 별도 확대 캡처 2장 확인, 독립 리뷰 PASS. 고밀도 성능·가독성 및 양 담당자 인수는 별도. 정식 전투 판정·네트워크·서버 데이터 불변. [사용법](BALANCE_LAB_GUIDE.md)

> 2026-12-21 · P0-11-SHOWROOM-BALANCE-LAB / 자유 실험 특수기 제작 **구현·선정 자동 검증, 사람 인수 대기**. 기존 초안과 호환되는 에디터 전용 제작 모드, 맹독 폭발·서리 번개 예제, 다중 발사·광역·중독·빙결 감속·연쇄 조합, 결과 JSON 설정/CSV 표시 추가. Unity 6000.3.4f1 별도 복사본 최종 354/354 통과(Play 전환, 투사체별 중복 방지·감쇠·상태 효과·초기화 포함), 독립 리뷰 PASS. 정식 전투·Shared 계약·서버·원본 데이터 불변. 실제 창 저장·로드 조작, 화면 가독성 및 고밀도 성능 검수는 별도. [사용법](BALANCE_LAB_GUIDE.md)

> 2026-12-21 · P0-11-SHOWROOM-BALANCE-LAB / 유닛 스킬·스탯 관리 **구현·선정 자동 검증, 사람 인수 대기**. 외형 창에서 공식 ID 연결, 기존 스킬 조합·임시 수치의 PC별 저장 및 자유 실험 세션 적용. Unity 6000.3.4f1 격리 검증 328/328 통과(Play 전환 포함). ID 1의 임시 기본/특수 조합으로 적 처치·특수기 발사 승인, CSV 표기, 양쪽 배치 및 새 세션 원복 확인. 정식 데이터 불변. 사람 검수: ID 선택 → 저장·불러오기 → 실전형 쇼룸에서 배치·결과 내보내기 → 새 세션 준비. [사용법](BALANCE_LAB_GUIDE.md)

> 2026-12-21 · 유닛 등록 연결(P0-11-SHOWROOM-BALANCE-LAB / CHARACTER) **구현·자동 검증, 사람 인수 대기**. 등록 현황·스킬 조회, 대표 그림 단독 추가, 뽑기 1/10회와 캐릭터 쇼룸 Canonical 연동. Unity 검증 사본에서 선정 EditMode 326/326, 디아드 양쪽 표시 확인. 정식 스탯·스킬·ID 불변. [사용법](BALANCE_LAB_GUIDE.md) · [검증 기록](test-reports/UNIT-REGISTRATION-2026-12-21.md)

> 2026-12-21 · P0-11-SHOWROOM-BALANCE-V2 후반 3행성 연속 성장 **부분 완료**: 단축안 LIVE_B 가속 검증에서 금성 Lv.30·수성 Lv.35 각 W80 완주, 태양 Lv.40 2회 모두 W60 시간 초과. 장부 120건 일치. 태양 조합·투자 순서 비교, 실기기·사람 인수 대기. 정식 수치 불변. [실측 기록](test-reports/SHOWROOM-LATE-LIVE-2026-12-21.md)

> 2026-12-21 · P0-11-SHOWROOM-BALANCE-V2 9행성 혼합 보드 **부분 완료**: 단축안 W10·80 각 1전씩 18/18 처치. 수성 Lv.35 W10 22.84초, 태양 Lv.40 W80 27.72초. 실제 보유 풀·연속 진행·반복·사람 인수 대기. 정식 수치 변경 없음. [실측 기록](test-reports/SHOWROOM-PLANET-ROUTE-2026-12-21.md)

> 2026-12-20 · P0-11-SHOWROOM-BALANCE-V2 태양 단축안 고정 보드 16전 **부분 완료**: W10·60·70·80 각 한 판, Lv.30 0/4·35 1/4·40 4/4·50 4/4. 반복·다른 보드·사람 인수 대기. 정식 수치 변경 없음. [실측 기록](test-reports/SHOWROOM-SUN-FIXED-2026-12-20.md)

> 2026-12-20 · P0-11-SHOWROOM-BALANCE-V2 태양 LIVE_B 레벨 비교 **부분 완료**: 단축안 Lv.30 W10 시간 초과, Lv.40 W80 클리어(24:11.3), 직전 Lv.50 W80 클리어(22:23.4). 각 한 판으로 최소 레벨 미확정. 동일 보드·반복 검증과 사람 인수 대기. [실측 기록](test-reports/SHOWROOM-SUN-LEVELS-2026-12-20.md)

> 2026-12-19 · P0-11-SHOWROOM-BALANCE-V2 태양 납치 우선 연속 진행 **부분 완료**: Lv.50 단축안 LIVE_B W1~80 클리어 1회(22분 23.4초, 5,096킬). 반복 검증·사람 인수 대기. 정식 수치 불변. [실측 기록](test-reports/SHOWROOM-SUN-LIVE-B-2026-12-19.md)

> 2026-12-19 · P0-11-SHOWROOM-BALANCE-V2 태양 투자 순서 비교 **부분 완료**: Lv.50 단축안 W20·W30 보스 12전 통과. W30 A 평균 24.65초, B 평균 22.29초. 이전 구간은 수입 가정, W1부터의 B 연속 검증·사람 인수 대기. 정식 수치 불변. [결과](test-reports/SHOWROOM-SUN-AB-2026-12-19.md)

> 2026-12-19 · P0-11-SHOWROOM-BALANCE-V2 자동 성장 **부분 완료**: 단축안 1~80 실전 진행과 전원 처치 가정 비교를 분리했다. 로컬 1배속 각 1회 해왕성 Lv.1 W80 성공(18:54.1), 태양 Lv.50 W30 보스 시간 초과. 정식 밸런스 변경 없음. 반복·보유 풀·2기기·사람 인수 대기. [결과 및 재현](test-reports/SHOWROOM-PROGRESSION-2026-12-19.md)

> 2026-12-19 · P0-11-SHOWROOM-BALANCE-V2 성장 비교 **부분 완료**: 에디터 자유 실험에 서버 레벨·신화 공명·인젝터 조건별 단축안 W80 비교 추가. 정식 전투와 밸런스 원본은 그대로다. 1~79 수급·합성으로 도달 가능한지, 반복 검증과 사람 인수는 대기. [성장 비교 기록](test-reports/SHOWROOM-GROWTH-2026-12-19.md)

> 2026-12-19 · P0-11-SHOWROOM-BALANCE-V2 후속 **부분 완료**: 자유 실험용 시작 Wave 선택과 원본/단축안 비교. 9행성 × 80 Wave 계산 검증, 해왕성 79~80 실제 로컬 비교 및 태양 80 보스 생성 확인. 정식 난이도는 변경하지 않았고 전 구간·일반 성장 보드·사람 인수 대기. [수치 및 재현](test-reports/SHOWROOM-WAVE-TRIAL-2026-12-19.md)

> 2026-12-19 · P1-ALPHA-LOOP 행성 선택·결과: 로비에서 행성 9종과 개인 최고 기록을 표시. 이번 승리에서 실제로 열린 다음 행성에만 보기 버튼을 노출한다. 보상 계산은 불변. [검증 범위·수동 확인](test-reports/PLANET-LOBBY-2026-12-19.md)

> 2026-12-19 · P1-ALPHA-LOOP 후속: dev d73b49f를 feature/user-alpha-loop에 통합(eace8ac). 실제 게스트 재실행·소환·정산 및 무소환 종료 확인. 호스트 소실은 세션 만료 방식이며 권한 이전이 아니다. 원격 기기·최종 사람 인수는 대기. [통합 및 복귀 검증](test-reports/ALPHA-RECOVERY-2026-12-19.md)

> 2026-12-19 사용자 지정 1~5 · P1-ALPHA-LOOP **부분 완료**: 격리 브랜치, 로비 → Battle → 로비, 행성별 기록, local/dev 2인 자동·친구 매칭과 본인 정산창. Windows 실제 두 클라이언트로 개발용 부분 패배 후 양쪽 복귀 확인. 최신 dev 전체 통합, 자연 승패·원격 기기·사람 인수는 미완료. 운영 유예는 유지. [근거 및 재현](test-reports/ALPHA-LOOP-2026-12-19.md)

> 2026-12-19 · 사용자 지정 V2 보완: 보드 프리셋, 수치 출처와 DPS 구분, 공격·독성 주기, 실전 보유 신화·시작 골드 보완. EditMode 1,280/1,280, Java 610/610 + 변환 84/84, 로컬 Play 직접 검증. 원격 2인·사람 인수 대기. [검증 기록](test-reports/P0-11-SHOWROOM-BALANCE-V2.md)

> 2026-12-19 사용자 지정 UI·Java 보완 — 상점 표시·구매 응답 검증, 메인/콘텐츠 안내·유닛 수량 영역, 퀘스트 보상 한도·재조회, 신화 교배 가속·요청 ID, 클랜 일괄 조회·권한을 수정했다. 테스트 전용 쇼룸 화면 비율 불일치도 수정했다. 최종 Unity EditMode **1,256/1,256**, Java **609/609**, 변환 **84/84**, 독립 재검토 필수 수정 0. 상점 격리 화면 검증, 실제 거래·실기기 및 사람 인수 대기(부분 완료). [검증 기록](test-reports/RELEASE-READINESS-2026-11-29.md). 커밋·푸시 없음.

> 실제 전투 밸런스 쇼룸·출시 안정성 보완(2026-11-29): 사용자 지정으로 상/하 실제 보드·명령·실제 피해 경로를 사용하는 `P0-11-SHOWROOM-BALANCE-V2`를 추가했다. FREE 양쪽 배치로 실제 Wave2 진행, FREE/RULES 새 세션 초기화, 전 등급 Injector 즉시 적용·DNA Merge 계승 및 RUNNING 전용 Kidnap을 API 스모크로 확인했다. 집중 Unity **56/56**, UI **173/173**, 서버 전체 **602/602 PASS**, 독립 코드 리뷰 필수 수정 0. 클랜 입력 잠김·강화/퀘스트 응답 검증과 실패 복구·계정 전환·정산 경합 재시도 검증도 보완했다. MCP PlayMode 결과 콜백 유실은 별도 미확정으로 기록하며 직접 assert 코루틴 결과와 구분한다. 실사용 드래그/원격 RPC·모바일 안전 영역/터치·최종 사람 인수 및 기존 운영 인증/매칭 유예는 남아 **부분 완료**다. 이번 변경 커밋·푸시 없음. [쇼룸 결과](test-reports/P0-11-SHOWROOM-BALANCE-V2.md) · [출시 준비 감사](test-reports/RELEASE-READINESS-2026-11-29.md).

> 2026-12-21 Battle 개인 브랜치에서 40종 외형을 연결했다. 노말부터 레전더리까지 등급별 7종, 신화 12종으로 퍼펫티어 두 안을 포함한다. 개발용 두 창에서 48칸의 ID·등급 일치와 W079 클리어를 확인했다. 별도 198마리 부하 시험에서 승인 명중 706건의 연출 기록이 일치했다. 401.68ms 정지는 이번에 재현되지 않았다. 다음은 기기별 아트 인수와 모바일 GPU 비용 확인, 36종의 방향별 동작, 신화 33~40의 명칭·스킬·해금 협의다. [도감](test-reports/BATTLE-ROSTER-40.html) · [검증 기록](test-reports/BATTLE-ROSTER-40-20261221.md)

> 2026-12-21 Battle W079 그래픽 두 창 3회 클리어. 250ms 이상 정지는 Host 1회, Client 0회였다. Host 최장 401.68ms 중 화면 전환 대기·시간 갱신 279.29ms, Fusion 갱신·표시 2.28ms로 확인했다. 다음은 측정 구간 밖의 지연과 메인 스레드 대기를 객체 반환 시점과 대조하는 작업이다. 원인 확정, 198마리 명중 연출 재검증 및 사람 인수는 대기한다. [W079 지연 분석](test-reports/BATTLE-WINDOW-TIMING-20261221.md)

> 2026-12-20 Battle 그래픽 두 창에서 해왕성 W079를 두 번 클리어했다. 캡처 없이도 250ms 이상 간격이 Host 15회, Client 9회 관측됐다. 개인 브랜치에서 실측 도구를 추가했다. 다음은 PC 부하를 구분한 반복 측정과 Unity 렌더 대기·Fusion 처리 분리다. 수동 조작 및 두 담당자 인수는 대기한다. [그래픽 두 창 검증](test-reports/BATTLE-WINDOW-W079-20261220.md)

> 2026-12-20 Battle 개인 브랜치의 W079 추가 검증에서 Client의 원격 프리팹 갱신 중 긴 정지를 확인했다. 개발 빌드에 Fusion Release DLL을 사용한 두 방에서 최장 제거 프레임이 줄었다. 네 방의 명중 2,902건은 양쪽 모두 일치했다. 과부하 시 연출 누락과 15 FPS 유지 문제는 남아 있다. 다음은 같은 빌드로 PC 부하를 분리해 일반 틱·렌더링 및 실제 화면을 검증하는 작업이다. [Fusion 단계별 비교](test-reports/BATTLE-FUSION-PHASES-20261220.md)

> 2026-12-20 Battle 개인 브랜치에서 W001~019 양쪽 프레임과 W079 대량 제거 비용을 측정했다. 병합본 기준 두 방에서 명중 1,435건이 양쪽에 일치했고 Client 최장 제거 프레임은 461~481ms였다. 다음은 같은 프레임에서 Fusion 재시뮬레이션과 메시지 처리 시간을 구분하는 작업이다. [프레임 및 명중 검증 결과](test-reports/BATTLE-FRAME-COSTS-20261220.md)

> 2026-12-08 Battle 개인 브랜치에서 제거 직후 명중 위치와 같은 Lane의 포탈 역순 재생을 수정했다. 해왕성 W080을 두 번 완주했고 몬스터 HP와 서버 정산 재시도가 일치했다. 저프레임 조건의 목표 FPS 미달과 몬스터 일괄 제거 중 Client 명중 연출 지연은 남아 있다. 다음은 Fusion 적용·외형 정리·검증 로그 비용을 같은 프레임에서 나눠 측정하는 작업이다. [야간 결과와 후속 작업](test-reports/BATTLE-NIGHT-20261208.md) · [명중·재접속 재현 절차](test-reports/BATTLE-HIT-DELIVERY-20261208.md)

> 2026-12-06 Battle 개인 브랜치에서 P0-4-6 관전 카메라·입력과 P0-8 근거리 투사체의 Client 타격 표시를 수정했다. P0-7-8 신화 선택 중 재료의 공격 잠금과 P0-6·P0-9 보스 도중 재접속도 실제 두 프로세스로 확인했다. 자동 검증 조건과 남은 인수 항목은 [관전·공격 연출과 전투 종료 검증](test-reports/BATTLE-SPECTATOR-COMBAT-20261206.md)에 기록한다.

> 2026-12-03 개인 Battle 브랜치에서 최신 `dev`의 외형 등록·밸런스 실험실과 실제 전투를 대조했다. 9행성 W009, 전 등급 변이, 실제 Client 재접속, FAILED 후 조작 차단을 검증했다. W079 대량 복제 장애의 재현 조건과 조치, 나머지 인수 항목은 [전투·밸런스 실험실 통합 검증](test-reports/BATTLE-LAB-INTEGRATION-20261203.md)에 기록한다.

> 로컬 누적 변경 반영 승인(2026-11-29): 사용자가 현재 로컬 기능 변경의 커밋·푸시·PR·dev 병합을 명시적으로 승인했다. UI·강화와 쇼룸 실험실을 구분해 반영하며 개인 Photon 설정, Unity ProjectSettings 자동 변경, 패키지 meta 삭제 2건, Captures는 제외한다. 최신 origin/dev 731c3b7이 작업 브랜치에 포함됨을 확인했다. 서버 **584/584**, BalanceTool **84/84**, canonical 재생성 diff 없음. 독립 UI/서버·쇼룸 리뷰 모두 **WARNING/Approve, 필수 수정 0**. Unity는 이번에 재실행하지 않았으며 과거 성공 증거와 구분한다. 사람 인수·쇼룸 가독성 개선·동료 최신 전투 통합 비교는 잔여이며 전체 완료로 승격하지 않는다. [반영 검증 기록](test-reports/LOCAL-INTEGRATION-2026-11-29.md). 아래 미커밋/미푸시 문구는 각 검증 당시 이력이다.

> 2026-11-25 개인 Battle 브랜치에서 전투 종료 후 조작 차단, 전 등급 변이 계승, 정식 신화 4종과 로컬 튜토리얼 보드 연습을 통합 검증했다. 9행성 사람 인수와 운영 튜토리얼·Daily 결과 연동은 남아 있다. 항목별 실행 결과는 [쇼룸 후속 Battle 통합 검증](test-reports/BATTLE-POST-SHOWROOM-INTEGRATION-20261125.md)에 기록했다.

> Battle 표현 디테일 후속(2026-11-24): 실제 Battle에 9행성 상세 Terrain, 중앙 ID/Monster 수·한글 상태/Boss 행·UFO Kidnap, 밝은 합성짝 이중선/한글 라벨·권위 승인 효과, 3종 Monster 보행/포탈/피격/사망 표현을 연결했다. 집중143/143, 전체950/951(기존 Balance hash fixture1 FAIL), 최종 Development/production compile build 성공·C#/Shader0, 독립 리뷰 필수0. 동일PC 실제 두 Standalone W009/W010 및 Boss 처치·소멸/최종 한글 표시를 확인했고 kinggusi가 효과·이동을 PASS로 회신했다. 최종 양쪽 사람 비주얼 인수·Elite 다수/장시간·실제2PC는 별도이며 **부분 완료/검증 대기**를 유지한다. [검증 기록](test-reports/BATTLE-PRESENTATION-POLISH-20261124.md). commit/push 없음.

> 실험실 가로 잘림 후속(2026-11-26): 사용자 승인 후 **Lab 전용 UI 수정·집중87/87·독립 코드 리뷰·PM native1006×659/640×480 PASS**. 고정 입력 열/좌우 선택 버튼·긴 경로 줄바꿈·세로 스크롤·resize 카메라 경계를 보완했다. 실제 입력/10초 실험/결과·내보내기/Hub 복귀 확인, Play=false/Character/FreeAspect 복원. 공통 쇼룸 base·전투/경제/측정/데이터 불변. UI 수정 승인 대기는 해소했으며 두 담당자 최종 사람 인수 전 전체 완료로 표시하지 않는다. MCP 임시 DLL 권한 오류1회는 게임 오류0과 구분해 기록. 커밋·푸시 없음. [검증 기록](test-reports/P0-11-SHOWROOM-BALANCE-LAB.md).

> 사용자 지정 쇼룸 확장(2026-11-25): **P0-11-SHOWROOM-BALANCE-LAB — 기능 구현/집중82/82·서버16/16·실제3회 측정·독립 코드 리뷰 PASS, UI 가로 잘림 수정 승인/사람 인수 대기**. 유닛 외형 등록 프로필(정식 ID 수동 선택, 기존 그림 보존), 독립 Fusion Single 밸런스 실험실, canonical 서버 실제 레벨 스탯 조회, 임시 override, 몬스터 HP/속도/수/간격, 고정시간 DPS·유효피해·초과피해·TTK·반복·비교·저장을 추가했다. PM 실제 조회→실험→기준 고정→JSON/CSV저장→Hub 복귀 확인. Battle/Shared 관측 연동은 사용자 승인 범위이며 기존 피해 공식·운영 밸런스·맵/아트 및 BattleWaveStateAuthority 생체변이 정책은 변경하지 않는다. 정식 Battle 프로필 바인딩은 후속. 기존 UI/Photon 미커밋 보존, 커밋·푸시 없음. [사용법/경계](BALANCE_LAB_GUIDE.md) · [검증 기록](test-reports/P0-11-SHOWROOM-BALANCE-LAB.md).

> 강화 보유 아이콘·문구 간소화(2026-11-12): **Unity 1007/1007·강화 UI 34/34 및 독립 표시 리뷰 PASS, 필수수정0**. 보유 요약 조각/DNA 아이콘 추가, 필요 재료는 `17 / 5`처럼 숫자만 표시하고 하단 사용 예정 설명 제거. 기존 합계·비용·Flow·성장세포/MAX 유지. NO HTTP 9:16/3:4 표시 확인, 실제 클릭/소비/사람 인수 잔여. 커밋/푸시 없음. [검증 기록](test-reports/UI-UPGRADE-LAB-2026-11-12.md).

> 강화 보유량·합산 표시 후속(2026-11-12): **Unity 1007/1007·강화 UI 34/34 PASS, 독립 표시 범위 PASS/Approve·필수수정0**. 필요 재료 위에 해당 유닛 조각·공용 왹져DNA 보유량 분리, 필요 조각 칸에 합산/필요량 및 실제 사용 예정 조각+DNA 표시. 서버 요구 DNA·성장세포 구간·MAX·비용·Flow·버튼 가용성 유지. NO HTTP 9:16/3:4 캡처 확인. 실제 클릭·소비·실기기·사람 인수 잔여, 커밋/푸시 없음. [검증 기록](test-reports/UI-UPGRADE-LAB-2026-11-12.md).

> 강화 재료 표시 후속(2026-11-12): **Unity 1003/1003·강화 UI 30/30 PASS, 독립 표시 범위 PASS/Approve·필수수정0**. 조각 충분 시 조각+골드, 부족 시 같은 칸에 서버 요구 DNA 대체량, 0조각 시 DNA 아이콘/명칭으로 전환. 성장세포는 required>0만, MAX는 재료 없음 안내. 서버·비용·Flow·버튼 가용성 불변. NO HTTP 9:16/3:4 화면 및 캡처 확인, 실제 클릭 성공·소비·실기기·사람 인수는 잔여. Play=false·원래 비율 복원, 커밋/푸시 없음. [검증 기록](test-reports/UI-UPGRADE-LAB-2026-11-12.md).

> 강화 연구실 UI 후속(2026-11-12, 기준7824ef2): **Unity 최종988/988·서버572/572 PASS, 독립 최종 PASS/Approve·필수수정0**. 승인 시안에 맞춰 전용 연구실 Hero/기존 유닛 그림/4행 현재→다음 스탯/4재료/입체 cyan CTA와 비활성 라벨 대비 적용. 사용자 승인으로 기존 계산기 기반 next-stats 표시용 응답만 추가, 공식·비용·차감·요청잠금 보존. 실제 격리HTTP9:16·3:4·19.5:9 상세 및 뒤로가기, NOHTTP부족 비활성 확인. 실제 강화 소비·짧은click누락 원인·기기터치·최종사람인수는 잔여. Playfalse/원래Galaxy비율/선행Scene별표 보존, 자체서버종료. v9 포함 미커밋·미푸시. [변경·최종XML·캡처](test-reports/UI-UPGRADE-LAB-2026-11-12.md).

> v9 상세·강화·교배·튜토리얼·인증 UI 후속(2026-11-12, 기준7824ef2): **컴파일·전체966/966·전용19/19 PASS, 독립 리뷰 PASS/Approve(native5장·XML 확인)**. 기존 Midnight 표현 재사용, 데이터/콜백/활성조건·비용·요청 정책 보존, 서버/Shared/Battle/ScenePrefab 무변경. PM9:16 상세·교배·튜토리얼 열기/닫기·조합표 휠 및3:4 교배 비겹침 확인. 로그인/로딩은 NO HTTP preview만 검증, 실제 인증 성공 증거 아님. 실제 강화/교배/계정연동·터치드래그·반복터치 원인확정·사람 인수 잔여. Hub 등록, v9 미커밋/미푸시. Playfalse·원래9:16·선행Scene별표미저장보존, 작업용서버PID34644종료. **직전v8는7824ef2로커밋/원격feature푸시완료**, 아래v8의 미커밋 표기는 당시 이력. [최신 범위·증거](test-reports/UI-MIDNIGHT-2026-11-11.md).

> 최신 v8 콘텐츠·클랜·퀘스트 후속(2026-11-12, baa482d): **social-v8-final.xml 전체947/947·Social19/19 PASS, 독립 최종 리뷰 PASS/Approve(XML·native3장 직접확인).** 콘텐츠2개 준비중 카드/disabled CTA, 클랜 공통 버튼/목록·팝업, Quest 정보분리/3탭/닫기/활동도·보상/scroll 및 후속 불투명배경 보정.9:16 콘텐츠·클랜미가입/생성팝업·Quest3탭/닫기,3:4 배치·휠스크롤·닫기/콘텐츠비겹침 PASS. 짧은click 누락으로1px held 이동 검사 사례가 있어 사람반복터치·긴drag 미확인 잔여. 가입후클랜전수/실제보상수령 미실행. 서버/경제/Shared/Battle/ScenePrefab/수기meta 변경 없음, 기존Hub fixture재사용·신규Scene없음. sourcefreeze·diff--checkPASS·미커밋/미푸시, 최종사람인수잔여. PM Play=false/Galaxy1080×1920복원/Scene저장명령없음 확인, 자체server session30451 Ctrl+C종료·PID23172부재확인·사용자8080불변. 아래928PASS는 직전v7 이력. [최종XML·캡처·검증경계](test-reports/UI-MIDNIGHT-2026-11-11.md).

> 최신 v7 보급 표시 후속(2026-11-12): **reference-v7-supply-label.xml 전체928/928·전용101/101 PASS, 독립 최종 PASS.** SUPPLY 미구매 카드의 `남은 N회`만 숨김. 실제 한도3/2/3·데이터·가격·callback 및 구매완료/한도0차단, LUCKY·주간할인·광고리롤 잔여 유지. 실제9:16 상점 휠 스크롤로 보급7카드 문구제거/가격유지 확인, 실제구매없음. Playfalse/원래9:16/Scene선행별표미저장보존, 작업용서버41716만종료·8080불변. 소스freeze·diff--checkPASS·커밋푸시없음. 구매/광고소모·터치드래그·사람인수잔여 유지, 전체UI완료아님. 아래927/100은 직전v6 기준선. [최종XML·실화면·검증경계](test-reports/UI-MIDNIGHT-2026-11-11.md).

> v6 마무리 상태: PM 확인 Play=false, 원래 Galaxy1080×1920 복원, SampleScene 선행별표 미저장 보존. 작업용 ShopPersistenceUiServer PID41472만 신원 확인 후 종료, 사용자8080 불변. 최종 diff--check exit0.

> 최신 v6 최종 판정(2026-11-12): **`reference-v6-chip-final.xml` 전체927/927·전용100/100 PASS, 독립 최종 리뷰 PASS.** PM 최종1080×2160 native에서 표시1~5·Gacha8점·할인4점 long-slant 확인. 정상 refresh숨김→작업용18085 종료→조회실패 노출→동일DB resume→기존refresh클릭 복구/숨김 PASS. 원래1080×1920 복원 후 휠 스크롤로 하단 가격 버튼 접근 확인; 첫 화면에 전상품을 압축하지 않는 기존 구조 유지. 실제 구매/광고 소모·모든+·터치드래그·Legacy전환·사람인수는 잔여이며 UI전체완료 아님. sourcefreeze·diff--checkPASS·커밋푸시없음. [최신XML·캡처·복구검증](test-reports/UI-MIDNIGHT-2026-11-11.md).

> v6 구현 범위/1차 이력: 사용자 표시1~5 및 Gacha만 보정. Shop 전용8점 사선 뽑기/rounded 광고·가격 버튼, 간결한 실제잔여 N회, 정상 refresh숨김과 오류 명시 recovery 노출, 실제 XP 계약이 없어 빈 track·—/— 표시(기존 Slider 값/listener·이름/레벨/아바타 보존). null level에서는 placeholder를 만들지 않거나 숨긴다. hero/제목/상품그림/nav/HUD+/비상점 버튼/실데이터·경제·callback은 유지. 1차 `reference-v6-final.xml`926/926·99/99 PASS 뒤 할인badge만 decorative long-slant로 보완하고 회귀1건 추가하여 위 최종927/100 PASS로 재검증했다. 아래916/916은 직전v5 이력이다. 서버/DTO/Scene/Prefab/수기meta 변경 없음.

> 최신 UI v5 후속(2026-11-11): **최종전체916/916·전용89/89 PASS**, 실패0/스킵0(reference-v5-final.xml). 독립최종리뷰가소스/XML/실제이미지7장직접확인 **PASS/Approve·필수수정0**. 사용자 v4실화면 거부에 따라 1:2 승인시안과 재대조했고 **상단status/유닛그림 유지, UI만 재작업**. 공식OFL BlackHanSans 제목/CTA, 사선bevel/메인대칭hex, 투명hero추적마스크, nav5형상/실선택색, 작은pictogram 적용. 최종제목120/hero890/nav225/content245. 실제data/callback/disabled/portrait/canonical 불변. 최신1080×2160 상점/내유닛/메인 캡처, Shop/Collection/Main 전환·상점휠/hero마스크·컬렉션최하단·기존Legendportrait 확인PASS, 컬렉션19.5:9/9:16 확인. 상세/Back은PM관찰PASS(별도캡처없음). 자동drag가click으로잡혀 touchdrag미확정, +구매/실재화소비 재실행안함, Legacy실행미확인, Clan/Content실화면전수·사용자시각인수잔여. Playfalse/9:16복귀/Scene기존별표미저장. sourcefreeze·커밋푸시없음. [최신결과·캡처·검증경계](test-reports/UI-MIDNIGHT-2026-11-11.md).

> v5 정밀 보정 이력: 실제1:2 초안에서 제목/hero위치·상품가격 잘림을 보정했다. 결정은 별도제한마스크에서 scroll placeholder1개만 추적한다. 첫초안content270/전용87은 최종245/89로 대체되었고 위최신검사로 검증했다. 초기 import/reflection14FAIL은 정확7PNG재임포트와 명시VertexHelper시그니처로 해소했다.

> 최신 UI v4 시안 정합 후속(2026-11-11): 사용자 승인으로 **상단 status/+ 출력은 유지**하고 상점·내유닛·메인 버튼/색감/크기를 승인3화면 시안에 맞춰 재작업. 상단 이전 mesh 경로 보존, 나머지 버튼 softblue gradient/얇은edge와 교배purple 유지. RESOURCE+DAILY는 원DTO/category/callback 그대로 4열 보급에 시각 통합하고 일일 표식/리롤 범위 안내, LUCKY별도. 신규 shop2×2 atlas와 main장식배경 사용, 실제portrait/경제/게임데이터 불변. 메인 전투disabled·미연동 안내 유지. 소스freeze·diff--checkPASS·전용69건 작성, **Unity 자동/실화면3장/독립 리뷰 대기**. 아래 PASS는 과거 이력이며 이번 작업 승인 결과가 아니다. 기존dirty/ScenePrefab/상단headeratlas 보존, 커밋푸시없음, 사람인수잔여 유지. [상세범위·에셋·검증](test-reports/UI-MIDNIGHT-2026-11-11.md).

> Battle canonical hash 후속(2026-11-11): 사용자 명시 승인으로 `BattleCanonicalBalanceTests`의 오래된 버전/해시 기대값 **2줄만** 현행화. 서버/Unity 26JSON+manifest 바이트 동일 및 SHA/size/aggregate 재계산PASS. runtime/수치/generated/Scene/Prefab/meta 변경 없음. Unity 전체877/877·Canonical26/26·BalanceTool84/84 PASS. 독립 최종XML직접확인 PASS·Approve·필수수정0, PM diff검토/diff--checkPASS. Play=false·기존Editor별표미저장보존. 미커밋·미푸시. 과거FAIL은 이력으로 보존하며 UI/실플레이/사람인수 잔여 해소로 간주하지 않는다. [상세검증](test-reports/BATTLE-CANONICAL-HASH-2026-11-11.md).

> 최신 버튼 표면 후속(2026-11-11, `247f519` 기준): **UI-MIDNIGHT 버튼 광택 자동/화면/독립 최종 리뷰 PASS**. GUI TestRunner gloss-v1 전체876/877 PASS·전용50/50 PASS(기존 Battle canonical hash1 FAIL). 독립 리뷰가 최신 XML/실제캡처2장 직접 확인, 코드 필수수정0. 실제 버튼만 DrawButton opt-in으로 상단 반사·bevel·하단 깊이·정적 사선facet 추가, 매트 Draw/Clan/Card/장식badge와 중앙글자영역 유지. rect/hit/data/callback/disabled 상태 불변, 새asset/기능 없음. 상점1080×2340 native 및9:16에서1회/10회 광택·라벨 대비PASS, diff --check PASS. Play=false; Editor별표가 있어 저장/닫기 없이 열어두고 작업용 격리서버PID44188만 종료. 후속 미커밋이며 기존 입력WARNING/사람인수 잔여 유지. [최신결과·캡처·검증경계](test-reports/UI-MIDNIGHT-2026-11-11.md).

> 최신 UI 후속(2026-11-11, `ea45c16` 기준): **UI-MIDNIGHT v3 코드·시각 리뷰 PASS / 입력 WARNING·사람 인수 대기**. satin-v2 컴파일 성공, 전체870/871 PASS·전용44/44 PASS(기존 Battle hash 1 FAIL). 독립 소스 및 1080×2340 최신 native 메인/내유닛/상점 3장 시각 PASS, 상점 9:16/3:4 HUD 겹침·잘림 없음. 프로필 재디자인 명시 승인에 따라 compact HUD/투명6-icon atlas/매트 rounded 표면 적용, 실제 참조·콜백과 상위 transform 보존. XP 계약이 없어 Slider 전체를 숨기되 객체/값/listener 유지. Clan 전layer alpha0/.5 회귀 PASS. + 시각44×44/클릭44×88은 Canvas 단위로 44dp 보장 아님. 일반 click 입력은 놓쳤고 1px holding pointer로 탭 전환만 확인. 내유닛 wheel/325px drag 이동 미확인(원인 미확정, v3 ScrollRect diff 없음)은 WARNING. 재료+ 입력은 auto-review가 구매 가능성으로 차단해 재시도 없이 사람 승인/검증 잔여. viewport clip을 스크롤 성공으로 간주하지 않으며 기능 전체 완료/시안100%동일 아님. placeholder·메인미연동·전수 기능/사람 인수 잔여 유지. 아래 v2는 과거이력. [범위·에셋·최신 캡처/검증](test-reports/UI-MIDNIGHT-2026-11-11.md).

> 사용자 지정 UI 작업(2026-11-11): **UI-MIDNIGHT v2 사람 인수 대기**. 최신 full-v5 컴파일 성공, 전체856/857 PASS·전용30/30 PASS(기존 Battle hash 1 FAIL 유지). 독립 최종 리뷰에서 최신 테스트와 최종 메인 캡처 직접 확인 PASS·Approve·필수수정0. v3 glyph 테스트의 terminal-quad 가정과 v4 NUnit API 오타는 수정 후 v5에서 해소했다. 과거 v1 결과는 보고서에 이력으로 구분한다. 적용 전 미커밋 상태 포함 백업 7,491개 byte/hash 확인. 프로필·상위 부모, 서버/Shared/Battle/경제·인증 동작 보존, Scene/Prefab 직접 저장 없음. v2 제목/버튼/히어로/메뉴 보완 및 `02 미드나잇 관측소` 제거. Quest/계정 연동 겹침·재화 + 라벨·RESOURCE 3상품 전폭 배치 수정 후 19.5:9/9:16/3:4 화면 PASS. 교배 진입/뒤로, DNA+ 상품 focus, 목록 최하단/스크롤, Gold 확인→취소, Quest 열기/닫기 PASS. 메인 진행 문구 대비는 9:16/19.5:9 재캡처·확인 완료. PM Play=false 및 SampleScene 저장 변경 별표 없음 확인. 일부 첫 클릭 원인 미확정으로 반복 터치 사람 인수 유지. 미등록 portrait의 문자 placeholder는 유지하고 메인 진행/전투/일일 진입은 미연동 준비 중이며 임의 기록/하트 차감/Battle 직행 금지. 로그인/Legacy 복귀 실동작·모든 +/팝업·실구매·최종 사람 인수는 미검증으로 전체 완료 아님. 커밋·푸시는 PM 담당. [구현·복귀·검증 및 최신 캡처](test-reports/UI-MIDNIGHT-2026-11-11.md).

> 상점 프로세스 재시작 후속(2026-11-02): 격리 파일DB 테스트 하네스와 안전한 fresh/resume를 추가했다. 신규10/10·전체서버567/567 및 독립 리뷰 PASS. 실제 서버/Client OS 재시작 후 계정·지갑·구매상품·광고잔여 보존, API 동일 영수증 재전송 무차감 확인. 실제 로비 EXE 빌드 error0/warning0. Windows 창 선택 overlay가 입력을 막아 뽑기 연출/복귀·UI pending 재시도 등은 여전히 대기이며 전체 완료가 아니다. [상세 및 검증 경계](test-reports/CLAN-SHOP-JWT-FOLLOWUP-2026-11-02.md). 커밋/푸시 없음.

> 잔여검증·JWT 후속(2026-11-02): 거부 Access Token의 다음 명시 재시도 갱신, 세션 교체 중 stale credential 저장 차단, 상점·교배 계정/endpoint scope 보호를 보완했다. 실제 격리 HTTP 화면에서 클랜 승인·부클랜장 임명/권한, 상점 골드/DNA/성장세포/10회뽑기/일일조각 구매, JWT401 후 동일 요청 재시도, 모의 광고 취소·완료 및 구매상품 보존을 확인했다. 집중Unity148/148·서버557/557·Balance84/84 PASS, 전체Unity826/827 PASS(기존 Battle hash1 실패). 나머지 클랜 위험 동작·실사용 드래그·로비 연출·기기/사람 인수·운영 인증 유예를 유지하며 전체 완료가 아니다. 이번 변경 미커밋. [검증 기록](test-reports/CLAN-SHOP-JWT-FOLLOWUP-2026-11-02.md).
> Battle 표현 디테일 후속(2026-11-24): 실제 Battle에 9행성 상세 Terrain, 중앙 ID/Monster 수·한글 상태/Boss 행·UFO Kidnap, 밝은 합성짝 이중선/한글 라벨·권위 승인 효과, 3종 Monster 보행/포탈/피격/사망 표현을 연결했다. 집중143/143, 전체950/951(기존 Balance hash fixture1 FAIL), 최종 Development/production compile build 성공·C#/Shader0, 독립 리뷰 필수0. 동일PC 실제 두 Standalone W009/W010 및 Boss 처치·소멸/최종 한글 표시를 확인했고 kinggusi가 효과·이동을 PASS로 회신했다. 최종 양쪽 사람 비주얼 인수·Elite 다수/장시간·실제2PC는 별도이며 **부분 완료/검증 대기**를 유지한다. [검증 기록](test-reports/BATTLE-PRESENTATION-POLISH-20261124.md). commit/push 없음.

> Battle 조작·합성 표시·매트 맵 보완(2026-11-24): HUD 반복 canonical 조회를 세션/선택 상태 캐시로 변경하고 Board registry·공유 picking/pose와 권위 위치를 유지하는 drag preview를 적용했다. 실제 종·등급 기준 배지/선택/Merge 짝,32장 원본을 보존한 sampler/AA 개선과9행성 새 matte Terrain·공통 SF atlas를 반영했다. 최종 집중264/264 PASS, 전체928/929(기존 Balance 고정 hash fixture1 FAIL), Dev/production compile build exit0, 독립 리뷰 필수0. 동일PC 두Client의 Kidnap/복제·짝 표시와 양쪽 move/merge/swap31건 일치, kinggusi의 실제 이동·Merge 부드러움 PASS 확인. jjangash 조작 및 양쪽 최종 비주얼 인수 전 **부분 완료/검증 대기**. [검증 기록](test-reports/BATTLE-INTERACTION-MATTE-20261124.md). 커밋/푸시 없음.

> 후속 보안 보완(2026-11-02): 사용자 승인으로 뽑기·교배 난수원을 서버 SecureRandom으로 교체하고 교배 중복 조각의 int 상한 초과를 409/원자적 rollback으로 차단했다. 확률·가격·보상·게임 데이터 불변. 집중149/149·서버557/557·Balance84/84 PASS, 독립 리뷰 PASS(필수0), PM 범위 수락. 운영 인증·매칭 유예는 유지하며 운영 보안 전체 완료가 아니다. [검증 기록](test-reports/JWT-ECONOMY-HARDENING-2026-11-02.md). 커밋/푸시 없음.

> 후속 사용자 지정 디자인(2026-11-02): **P3-1-3 클랜 화면 시안 반영**. 큰 외곽 네온/상단 빈 공간을 제거하고 저채도 남색 검색·추천 카드와 가입 후 identity/공지/멤버 통합 홈으로 재구성했다. 기존 마스코트·전체보기·관리/설정/권한/멱등 유지, 프로필·하단 탭·Battle/Shared 변경 없음. 집중61/61 PASS, 최종 전체817건 실행/기존 Battle hash1 실패 유지, 독립 코드리뷰 승인(필수0), Missing Script0. 실제 상세/공지/설정/관리 열기·닫기·휠스크롤/2비율 및 새 디자인 HTTP 생성→자유가입→MEMBER 표시 확인. 실사용 드래그·나머지 HTTP/로비 통합·최종 사람 디자인 인수 전 **부분 완료**다. Play 종료·SampleScene 복귀·임시 서버 종료. 커밋/푸시 없음. [검증 기록](test-reports/P3-1-3-CLAN-UI.md).

> 후속 사용자 지정 작업(2026-11-02): **P3-1-3 클랜 UI 구현·검증을 진행했다(최종 인수 전 부분 완료)**. 기존 클랜 탭에 실제 서버 정책·계정 상태·생성/가입/신청/관리/위임/탈퇴·해산을 연결하고 동일 요청 재시도와 계정 전환 보호를 적용한다. UI 전용/실제 HTTP 격리 씬을 Feature Test Hub에 분리 등록하며 실제 개발 계정·DB는 건드리지 않는다. 서버 집중41/41·전체552/552·Balance84/84·클랜UI49/49 PASS, 독립 코드 리뷰 승인(필수0). 최종 전체 Unity805 중804 PASS/기존 Battle hash1 FAIL이다. 실제 상세/닫기/멤버/휠스크롤 및 HTTP 생성·신청·승인/골드차감/MEMBER 권한을 확인했고, 여러줄 입력 불일치는 사용자 승인으로 한줄 UI로 바꾼 뒤 실제 저장까지 재검증했다. 자동 drag는 held 이동 프레임 미전달을 관측했으며 UI 이벤트 계약 PASS와 실사용 드래그 미검증을 구분한다. 실제HTTP 역할변경·위임·추방·탈퇴·해산 등 나머지와 최종 사람 인수는 별도다. Play 종료·SampleScene 복귀·격리 서버 종료 완료, 커밋/푸시 없음. **아래 P3-1-1/2 완료 기록은 서버 범위의 이전 결과이며 전체 클랜 완료가 아니다.** [UI 검증 기록](test-reports/P3-1-3-CLAN-UI.md).

> 현재 사용자 지정 작업(2026-11-02): 승인된 클랜 정책에 따라 **P3-1-1 정책·P3-1-2 서버 1차를 완료**했다. 가입Lv10/생성accountGold50,000/정원30/자유·승인제/1계정1소속/탈퇴·추방24h/3역할·위임·해산/검색·소개·공지·목록을 적용하며 출석·기부·채팅·Boss·클랜상점·시즌은 제외한다. [클랜 정책](policies/CLAN_POLICY.md)에 핵심 승인 정책과 구현 기본값을 분리한다. 집중38/38·전체서버549/549·Balance84/84 및 독립 리뷰 PASS(필수 수정0), PM 서버 범위 수락. **다음은 P3-1-3 Unity 클랜 UI 연결·화면 조작·사람 인수**이며 아직 대기다. 전체 클랜 UI·운영 출시 완료가 아니다. 기존 튜토리얼·상점 잔여 검증과 운영 인증 유예를 유지하며 기존 Unity Battle hash는 이번에 변경·재검증하지 않았다. [검증 기록](test-reports/P3-1-CLAN-SERVER.md).

> 이전 사용자 지정 작업(2026-10-15): 상점 변경 커밋·푸시 후 튜토리얼 정책 승인에 이어 **P2-7-2·3 User/System 1차 실제 구현**을 진행했다. 무료 연습·일반 보상/Quest 분리·강화 비소비 안내·나중에 하기·기존 계정 선택 진입·계정당 신화 1·2 해금을 적용했다. 서버 진행/멱등 보상과 로비 안내 UI는 구현하되 Battle 연습 Adapter는 기본 unavailable/fail-closed다. [튜토리얼 정책](policies/TUTORIAL_POLICY.md)과 [검증 기록](test-reports/P2-7-TUTORIAL.md)을 따르며 실제 완주 E2E·사람 인수 전 전체 완료로 처리하지 않는다. 상점 잔여 검증·운영 인증 유예·클랜 별도 Task는 유지한다.

> 이전 작업 우선순위 조정(2026-10-15 사용자 확정): **P2-6-1 상점 1차 검증·리뷰 마감**을 진행했다. 상점 변경은 `deb00df`로 커밋·푸시했으며 잔여 검증은 유지한다. P1-5-7의 Google/Apple 실제 연동·모바일 보안 저장소·production 영속 매칭/Photon identity 및 운영 E2E는 실오픈 준비 시점까지 착수를 유예한다. 이미 구현된 게스트/JWT와 계정 보호는 유지하며 상태는 `부분 완료`다. 유예는 공개 서비스 승인이나 운영 fail-closed 해제가 아니다. 공개 서비스 전 P1-5-7의 운영 게이트를 반드시 완료한다. 튜토리얼은 P2-7-1~3, 클랜 본기능은 P3-1-1~3으로 별도 관리한다.

> 로컬 영속 저장·개발 계정(2026-09-18): 사용자 요청으로 `local`을 H2 파일 DB + `update`로 변경하고 개발 계정 `jjangash`/`kingusi`, Editor 전용 계정 선택·비밀번호 로그인, Windows DPAPI 고정 JWT 키 실행 스크립트를 추가했다. 서버 450/450, BalanceTool 82/82, Unity 694/694 PASS. 실제 서버 재시작 후 두 계정 ID·기존 Access·저장 Refresh 유지 확인. 재화/유닛/교배 보존은 격리 파일 DB 재시작 테스트 PASS. 비밀번호 입력 창 수동 확인·상점 실제 구매 후 재시작은 후속이며 운영 DB/매칭 완료가 아니다. 다음 사용자 지정 작업은 상점이며 신규 상품 가격·제한은 정책 확정 후 구현한다. [저장 검증](test-reports/LOCAL-PERSISTENCE-2026-09-18.md). 과거 기록의 미커밋 표시는 해당 기록 당시 상태다.

> P1-5-7 계정 인증·시작 UI 1차(2026-09-18): 게스트 로그인/복구, JWT·회전 Refresh·Principal 보호 API, Unity Windows DPAPI·인증 HTTP, SF 시작/로딩 UI와 테마·Prefab 교체 경계를 구현했다. 서버 437/437, BalanceTool 82/82, Unity 664/664 및 독립 리뷰 차단 없음. Windows local 동일 계정 재접속·동시 GET 갱신, 실제 업적/닫기/내 유닛 스크롤/교배 진입 확인. 후속 사용자 승인으로 게스트 프로필은 실제 서버 계정 번호 `Guest-{userId}`를 표시하며 디자인·내부 username은 유지한다. 표시/폰트 회귀 6개 추가 후 Unity 670/670 및 독립 리뷰 PASS. Google/Apple 실제 SDK·검증기, iOS/Android 저장소, production 영속 매칭·2클라이언트 E2E와 사용자 인수는 남아 **부분 완료**를 유지한다. [인증 검증](test-reports/AUTH-STARTUP-2026-09-18.md) / [UI 교체 가이드](AUTH_STARTUP_UI_GUIDE.md). 미커밋 merge와 이번 변경은 커밋/푸시하지 않았다.

> 기존 코드 보완 및 P1-5-7 준비(2026-09-18): 최신 `origin/dev` `5322150`을 현재 feature 작업에 통합 중이다(미커밋 merge). Quest 정산의 일일/주간 주기를 단일 처리 시각으로 고정하고, 개발 API/Adapter 및 익명 Snapshot을 prod/production 혼합 Profile에서도 차단했다. SampleScene 투명 재화 Image 3개의 누락 Sprite만 Unity API로 제거했다. 서버 403/403, BalanceTool 82/82, Unity EditMode 655/655 및 서버/UI 독립 리뷰 PASS. 실제 일일·주간 Quest 진입/전환은 확인했으며 나머지 화면 조작은 사용자 PC 사용으로 일시 보류했다. 이후 사용자가 게스트 시작 + Google/Apple 연동 및 기존 유저 Host 유지로 확정했다. 전용 서버 전환은 운영 테스트에서 안정성·조작 위험·실측 비용을 보고 재판단하며 도입/계약은 보류한다. P1-5-7 production 구현·E2E는 아직 완료가 아니다. 상세는 [보완 검증 기록](test-reports/USER-HARDENING-2026-09-18.md)과 [JWT 운영 고려사항](JWT_OPERATION_CONSIDERATIONS.md)을 참고한다.

> 커밋 준비 재검증(2026-09-18): 누적 Quest/업적·Balance·로비 UI/아이콘·레전더리 일러 변경을 선별했다. Unity EditMode 587/587, 서버 391/391, BalanceTool 82/82 재실행 PASS. 독립 리뷰는 개발 브랜치 반영 가능(WARNING)이며 최종 사람 디자인 인수는 계속 대기한다. 운영 프로필 혼합 방어, Quest 자정 처리 경계, 기존 GUI Kit 투명 Image의 누락 Sprite 참조는 [커밋 검토 기록](test-reports/USER-LOBBY-COMMIT-2026-09-18.md)에 남겼다. 아래 과거 기록의 커밋/푸시 없음은 각 작업 당시 상태다.

> 사용자 지정 로비 디자인 검증(2026-09-07): SampleScene 내 유닛 4열·미보유 포함 전체 카드와 네온 카드/강화·교배·Quest 팝업을 적용했다. CanvasRenderer 누락 및 동적 슬롯 배경 정리 문제를 수정했다. 후속으로 등급별 저채도 테두리, DNA/성장세포 아이콘·`+` 구매 안내를 추가했다. Unity EditMode 534/534, 서버 376/376, BalanceTool 82/82 및 compileJava PASS. 실제 클릭·스크롤·탭·팝업 재진입을 확인했다. Quest HTTP 500은 local 프로필 누락과 404 오분류를 확인하여 handler/실행 설정을 보완했으나 기존 H2 서버 재시작은 승인 대기다. 재료 판매 정책 미확정으로 실제 구매는 비활성화이며 최종 사용자 디자인 인수도 대기한다. 범위·증거·제한은 [로비 UI 검증 기록](test-reports/LOBBY-NEON-COLLECTION.md)을 참고한다.

### PM 자동 오케스트레이션

> 레전더리 컬렉션 일러스트 적용(2026-09-08): 승인된 01~07 PNG를 canonical LEGEND 1~7(ID 1~7)에 연결했다. 원본·투명 배경 보존, 런타임 512px 임포트, 기존 카드 정보/프레임/프로필/Scene/Prefab 유지. 전체587/587 EditMode 및 독립리뷰PASS, 실제 내 유닛 스크롤·7종 표시·카드 선택/복귀 확인, Console error0. 상세창/Battle 외형은 이번 범위 제외. 사용자 디자인 인수 대기, 커밋/푸시 없음.

> 카드 선 축소 누락 보완(2026-09-08): finalStyle Card의 외곽·내곽·수량 구분선 최소 두께를 보완하고 반대편대칭/8변폐쇄/축소픽셀커버리지 회귀검사를 추가했다. 프로필 및 재화/교배 Panel/Button 두께는 유지. 전체577/577 EditMode·독립리뷰PASS. 이번 사용자 요청으로 화면 조작/스크린샷 검증 생략, 시각 인수는 별도. Scene/Prefab/게임로직 변경 및 커밋/푸시 없음.

> 하단 제공 아이콘 적용(2026-09-08): 상점/전투(홈)/클랜/콘텐츠의 제공 활성·비활성 Sprite를 실제 탭에 연결했고, 원본 마스코트의 외곽 흰 배경 제거 및 초록/회색 선택 표시를 적용했다. 프로필·메뉴 이벤트·경제 로직 유지. 전용5/5·전체560/560 EditMode, 독립 리뷰 PASS. 실제5탭 클릭·선택표시·투명배경 확인, Console error0. SampleScene 저장 완료, 사용자 디자인 인수 대기, 커밋/푸시 없음. 상세는 로비 UI 검증 기록 참조.

> 최종 시안 내 유닛 UI 반영(2026-09-08): 기존 프로필·공통 부모 배치를 보존하고 재화 정렬, DNA/성장세포 2행 패널, 신화 교배/완료배지/화살표 분리, 첨부 우주선 배경, 4열 세로 카드와 지정 HEX, 실제 탭 상태의 아이콘/밑줄을 적용했다. Unity EditMode 555/555 및 독립 리뷰 PASS. 실제 재료 안내·교배·유닛 상세·5개 탭·목록 끝 스크롤과 3개 화면비를 확인했다. 원본 마스코트 JPG 흰 배경의 비파괴 투명 처리 승인 및 최종 사람 인수는 대기. 구매 로직·경제·Battle 변경 없음, 커밋/푸시 없음. 상세/화면 증거는 로비 UI 검증 기록 참조.

> 미스틱 컬렉션 구역·초기 테스트 보유(2026-09-08): 하트 빨간색/공통 배경 저장 복구, 재화 수량 우측정렬 및 `+` 간격, 보유 목록/미해금 Mythic 별도4열 구역 구현. local/dev opt-in으로 Mythic1·2만 멱등 기본 해금하고 향후 튜토리얼 보상으로 분리. Unity542/542·서버391/391 및 독립 리뷰 PASS. 별도18080 서버로 실제 보유/미해금 상세·스크롤 확인, error0. 기존8080 데이터 유지, 사용자 서버 재시작/최종 디자인 인수 대기. 커밋/푸시 없음.

> 재화 HUD 디자인 보완(2026-09-08): 하트/코인 선명도 조정, 세 재화 바를 기존 코인 폭·여백 비율로 통일, 상단3개·재료2개 `+` 정사각형 적용. 전용21/21 및 전체537/537 두 번 연속 PASS, 독립 리뷰 PASS. 실제 DNA/성장세포 버튼 클릭·닫기 확인, error0. 사용자 최종 디자인 인수 대기, 경제 정책 변경·커밋/푸시 없음.

> 로비 UI 오류 보완(2026-09-08): Quest 상단 고정/보상-목록 겹침 수정, 닫기 영역 확대·포인터 회귀 검증, 재화 `+` 우측 여백, 컬렉션 내부 클리핑, 기존 젬 Sprite 연결. 전용29/29·EditMode537/537 PASS. 실제 탭 전환/닫기 반복/목록 끝 스크롤 확인 및 독립 리뷰 필수수정 없음. 사용자 최종 UI 인수 대기.

> 로비 디자인 후속(2026-09-07): 컬렉션 좌우 패딩 36·4열 유지, DNA/성장세포 카드 테두리 및 상단 레벨/하트/골드/젬 네온 테마 통일. 중첩 재화 프리팹 배치 문제를 Unity API로 보완하고 EditMode 536/536·독립 재리뷰 PASS. 실제 목록/재료 팝업 클릭 확인, 사람 디자인 인수 대기. 현재 Quest API HTTP 200 확인. 상세는 로비 UI 검증 기록 참조.

이 문서는 User/System Codex와 Battle Codex가 공통으로 사용하는 작업 관리 기준이다. 사용자가 `작업하자`라고 말하면 현재 Codex는 아래 절차를 자동으로 수행한다.

#### 1. 담당 역할 판별

다음 순서로 현재 작업의 담당 역할을 판별한다.

1. 사용자가 Task 또는 담당을 명시했으면 그 지시를 따른다.
2. 현재 브랜치가 `feature/user-*`이면 `jjangash(User/System)` 담당으로 판별한다.
3. 현재 브랜치가 `feature/battle-*`이면 `kinggusi(Battle)` 담당으로 판별한다.
4. 관련 역할 문서가 명시되어 있으면 `docs/ai/User.md` 또는 `docs/ai/Battle.md`를 따른다.
5. 그래도 모호할 때만 사용자에게 담당 역할을 한 번 확인한다.

#### 2. 다음 Task 선택

현재 담당자의 Task 중 아래 기준을 모두 만족하는 가장 앞 Task를 선택한다.

1. 우선순위는 `P0 → P1 → P2` 순서다.
2. 같은 우선순위에서는 Task ID가 빠른 항목을 먼저 선택한다.
3. 상태가 `부분 완료`인 Task를 먼저 마감하고 그다음 `대기` Task를 선택한다.
4. 모든 선행 Task가 완료됐거나 현재 Task 수행에 필요한 수준까지 준비되어 있어야 한다.
5. `정책 선행` Task는 정책이 확정되기 전에는 구현 Task로 선택하지 않는다.
6. 상위 Task가 차단되면 차단 원인을 기록하고 다음으로 수행 가능한 Task를 제안한다.

Task를 선택한 뒤 사용자에게 다음 네 가지만 짧게 보고한다.

- 선택 Task와 담당
- 지금 선택한 이유
- 완료 목표
- 영향을 받는 도메인

#### 3. 계획 보고서 단계

PM Codex가 별도 구현 Thread 또는 Subagent를 생성하고 먼저 계획 보고서만 요청한다. 사용자는 구현 Subagent를 직접 만들거나 보고서를 옮기지 않는다. 이 단계에서는 파일을 수정하지 않는다.

계획 보고서 필수 항목:

1. 현재 코드 구현 상태와 사용처
2. 정책·문서·코드의 불일치
3. 변경 예정 파일과 변경 이유
4. 도메인 및 Shared 계약 영향
5. 구현 순서
6. 테스트 계획
7. 호환성, 회귀, 네트워크 위험
8. 구현 전에 확정할 질문

#### 4. PM 계획 검토 단계

PM Codex가 구현 Thread의 보고서를 직접 읽고 다음을 확인한다.

- Task 범위를 벗어난 수정이 없는가
- User/System과 Battle 소유권이 충돌하지 않는가
- Shared 계약 변경 주체가 올바른가
- `docs/99_MASTER.md` 정책과 일치하는가
- 기존 구현을 중복하거나 우회하지 않는가
- 테스트가 완료 기준을 충분히 검증하는가

문제가 있으면 PM Codex가 구현 Thread에 수정된 계획을 직접 전달한다. 사용자는 보고서를 복사해 전달하지 않는다.

#### 5. 구현·검증 단계

PM 검토를 통과한 뒤에만 같은 구현 Thread에 구현을 지시한다.

구현 Thread는 다음 결과 보고서를 제출한다.

1. 실제 변경 파일
2. 핵심 구현 내용
3. 컴파일 결과
4. 자동 테스트와 수동 확인 결과
5. 미해결 경고와 위험
6. 후속 Task 또는 Shared 요청

Unity Scene, Prefab, UI 또는 상호작용을 변경하는 Task는 추가로 다음을 보고한다.

1. Unity MCP 호출 가능 여부와 연결된 프로젝트
2. 사용한 Task 전용 테스트 Scene 또는 자동 테스트
3. Feature Test Hub 등록 여부
4. Missing Script/Reference 확인 결과
5. 테스트 Scene의 Production Build 제외 여부

#### 6. 독립 리뷰 단계

구현 Thread는 자기 구현을 최종 승인할 수 없다. PM Codex는 구현 완료 후 별도의 읽기 전용 리뷰 Thread 또는 Subagent를 생성한다.

독립 리뷰 필수 항목:

1. 실제 Diff와 Task 범위 일치 여부
2. 도메인 소유권과 Shared 경계
3. 정책 및 네트워크 권한 위반
4. 테스트 누락과 회귀 위험
5. Unity Scene/Prefab 안전, Missing Reference, Build 포함 여부
6. `PASS`, `WARNING`, `FAIL` 판정과 필수 수정 사항

독립 리뷰 Subagent는 파일을 수정하지 않는다. 수정은 원래 구현 Subagent만 수행한다.

#### 7. PM 결과 검토와 수정 반복

PM Codex는 구현 및 독립 리뷰 보고서만 믿지 않고 실제 Diff와 관련 코드를 확인한다. 문제가 있으면 같은 구현 Thread에 수정 지시를 보내고 아래 순환을 반복한다.

```text
계획 보고서 → PM 검토 → 구현 → 자체 테스트 → 독립 리뷰 → PM 코드 검토
     ↑                                                    ↓
     └──────────────── 수정 필요 시 재지시 ─────────────────┘
```

#### 8. Unity 사람 검증 단계

Unity UI, Scene, 입력, 연출 또는 2인 네트워크 상호작용 Task는 AI 검토 통과 후에도 바로 완료하지 않는다.

1. PM Codex가 `docs/04_TEST_STRATEGY.md` 형식으로 검증 체크리스트를 만든다.
2. Task 상태를 `검증 대기`로 변경한다.
3. jjangash와 kinggusi가 Feature Test Hub 또는 지정 Scene에서 각각 테스트한다.
4. 두 사람의 `PASS`가 기록돼야 `완료`로 변경한다.
5. 한 명이라도 `FAIL`이면 원래 구현 Subagent에 수정 지시하고 독립 리뷰부터 반복한다.

커밋과 Push는 `AGENTS.md`에 따라 사용자의 명시적 승인 후 수행한다. 다른 담당자의 사람 검증에 원격 브랜치가 필요하면 검증용 Push 승인을 먼저 받는다.

#### 9. Thread 도구가 없는 환경

별도 Thread를 만들거나 읽을 수 없는 Codex 환경에서는 동일한 절차를 유지하되, 다음 단계에 전달할 완성된 Prompt를 출력한다. 이 경우에만 사용자가 Prompt를 복사한다.

#### 10. 사용자 단축 명령

| 사용자 명령 | Codex 동작 |
|---|---|
| `작업하자` | 현재 역할의 다음 수행 가능 Task를 선택하고 자동 오케스트레이션 시작 |
| `jjangash 작업하자` | 다음 User/System Task 선택 |
| `kinggusi 작업하자` | 다음 Battle Task 선택 |
| `현황 보여줘` | 역할별 완료·진행·대기·차단 Task 요약 |
| `Task ID 작업하자` | 지정 Task의 선행조건을 검사한 뒤 진행 |
| `커밋푸시해` | 검토 통과한 변경만 커밋하고 현재 기능 브랜치에 Push |

### 담당 표기

- **jjangash(User/System)**: 게임 규칙, 경제, Alien, Kidnap, Merge, Mutation, StatCalculator, Spring Boot, Fusion 시스템 상태
- **kinggusi(Battle)**: Monster, Boss, Wave, Target, Projectile, Hit, Battle Scene, NetworkTransform
- Shared 파일의 실제 수정자는 **jjangash(User/System)**로 고정하고 kinggusi는 검토 의견만 전달한다.

### 상태 표기

- `완료`: 현재 코드에 구현과 검증 기반이 존재한다.
- `검증 대기`: AI 구현·독립 리뷰는 통과했으나 필수 사람 검증이 남았다.
- `부분 완료`: 타입이나 로컬 기반은 있으나 Fusion 통합 또는 최종 정책 반영이 남았다.
- `대기`: 본 구현이 필요하다.
- `정책 선행`: 구현 전 정책 확정이 필요하다.

### 브랜치 원칙

- jjangash: `feature/user-*`
- kinggusi: `feature/battle-*`
- 한 브랜치에는 이 문서의 Task 한 개 또는 강하게 결합된 연속 Task만 포함한다.
- Shared 변경이 필요하면 kinggusi가 직접 수정하지 않고 필요한 필드·이유·사용처를 보고한다.
- 각 작업은 최신 `dev`를 기준으로 시작한다.
- 커밋과 Push는 사용자 승인 후에만 수행한다.

---

## 1. P0 — 2인 멀티 전투 성립

P0가 완료되어야 실제 2클라이언트 협동 매치를 처음부터 Settlement까지 실행할 수 있다.

### P0-1 Shared 전투 계약

| Task ID | 담당 | 상태 | Codex 작업 | 완료 기준 |
|---|---|---|---|---|
| P0-1-1 | jjangash | 완료 | 기존 `PlayerBattleState`, `MatchState`를 정책과 대조하고 `PlayerConnectionState` 추가 | 전투 상태와 연결 상태가 분리된 Shared Enum 및 테스트 |
| P0-1-2 | jjangash | 완료 | `BattleSessionSnapshot` DTO 설계 | Player, Wave, Gold, 보드 복구 필드 포함 |
| P0-1-3 | jjangash | 완료 | `LegendaryChoiceState` DTO 설계 | 재료 ID, 후보 3종, 리롤, 선택 상태 포함 |
| P0-1-4 | jjangash | 완료 | 서버 Settlement DTO와 Unity `BattleSummary`를 대조해 공통 `BattleSettlementSummary` 계약 작성 | Unity와 Spring 필드가 1:1 대응 |
| P0-1-5 | kinggusi | 완료 | P0-1-1~4 계약의 Battle 사용처를 읽기 전용으로 검토 | 누락 필드, 불필요 필드, 사용처 보고서 제출 |
| P0-1-6 | jjangash | 완료 | kinggusi 검토 결과를 Shared 계약에 반영 | 양쪽 컴파일 및 계약 테스트 통과 |

> P0-1-1은 Battle API 정합화(`MonsterStat.InitializeBattleContext`, Lane별 `RegisterMonsterKilled`)와 `SharedBattleStateContractTests`를 포함한 Unity EditMode 전체 회귀 테스트 242/242 통과를 확인해 `완료`로 승격했다.

> P0-1-4는 Unity/Spring 필드명·타입 계약, nullable `eliminatedWave` 전용 JSON 직렬화, Settlement 결과값 검증, Spring JSON 역직렬화 테스트를 포함한다. Unity EditMode 252/252와 Spring 265/265 통과를 확인해 `완료`로 승격했다.

진행 순서:

```text
P0-1-1~4 → P0-1-5 → P0-1-6
```

### P0-2 Fusion 2인 Battle Session

| Task ID | 담당 | 상태 | Codex 작업 | 선행 |
|---|---|---|---|---|
| P0-2-1 | jjangash | 완료 | Fusion Runner 생성·종료 관리 구현 | P0-1-6 |
| P0-2-2 | jjangash | 완료 | Player 1/2 참가, PlayerRef와 User ID 연결 | P0-2-1 |
| P0-2-3 | jjangash | 완료 | 기존 `BattleSessionContext`를 Fusion Battle Session ID 및 MatchState와 연결 | P0-2-2 |
| P0-2-4 | jjangash | 완료 | 2인 준비 완료 후 전투 시작 처리 | P0-2-3 |
| P0-2-5 | kinggusi | 검증 대기 | Battle Scene이 Session 정보를 받는 Adapter 완성 | P0-2-3 |
| P0-2-6 | kinggusi | 검증 대기 | 두 개인 필드와 공용 Lane을 Session 기준으로 초기화 | P0-2-5 |

### P0-3 Networked Wave·Monster·Boss

| Task ID | 담당 | 상태 | Codex 작업 | 선행 |
|---|---|---|---|---|
| P0-3-1 | kinggusi | 완료 | 현재 `BattleWaveExecutor`를 Fusion State Authority 구조로 분리 | P0-1-6 |
| P0-3-2 | kinggusi | 완료 | 현재 Wave와 Wave 진행 상태를 `[Networked]`로 구현 | P0-3-1 |
| P0-3-3 | kinggusi | 완료 | Monster를 `Runner.Spawn`으로 생성 | P0-3-2 |
| P0-3-4 | kinggusi | 완료 | 기존 Runtime Identity·HP·사망 기반을 Fusion Network 상태와 연결 | P0-3-3 |
| P0-3-5 | kinggusi | 완료 | Boss NetworkObject Spawn 구현 | P0-3-3 |
| P0-3-6 | kinggusi | 완료 | Monster·Boss NetworkTransform 적용 | P0-3-3 |
| P0-3-7 | jjangash | 완료 | Wave 시작·종료 시 MatchState 검증 API 제공 | P0-2-3 |

### P0-4 탈락·관전·매치 상태

| Task ID | 담당 | 상태 | Codex 작업 | 선행 |
|---|---|---|---|---|
| P0-4-1 | kinggusi | 완료 | 개인 필드별 살아 있는 Monster 수를 authoritative하게 집계 | P0-3-4 |
| P0-4-2 | kinggusi | 완료 | 80/90 경고 이벤트와 100마리 탈락 이벤트 발생 | P0-4-1 |
| P0-4-3 | jjangash | 완료 | 탈락 이벤트를 받아 Networked PlayerBattleState 변경 | P0-4-2 |
| P0-4-4 | jjangash | 완료 | 탈락 플레이어의 Kidnap·Merge·Mutation·강화 차단 | P0-4-3 |
| P0-4-5 | kinggusi | 완료 | 탈락 필드 신규 Monster Spawn 중단 | P0-4-3 |
| P0-4-6 | kinggusi | 실제 2창·솔로 회귀 통과, 사람 인수 대기 | 탈락 플레이어 관전 카메라·UI 전환 | P0-4-3 |
| P0-4-7 | jjangash | 검증 대기 | 두 플레이어 탈락 시 MatchState를 `FAILED`로 변경 | P0-4-3 |
| P0-4-8 | jjangash | 검증 대기 | 80 Wave 완료 시 MatchState를 `CLEARED`로 변경 | P0-3-7 |

### P0-5 State Authority Kidnap·Merge·Gold

| Task ID | 담당 | 상태 | Codex 작업 | 선행 |
|---|---|---|---|---|
| P0-5-1 | jjangash | 검증 대기 | 플레이어별 Networked inGameGold 구현 | P0-2-3 |
| P0-5-2 | jjangash | 검증 대기 | canonical killGold를 두 플레이어의 독립 개인 지갑에 동일하게 권위 지급 | P0-5-1 |
| P0-5-3 | jjangash | 완료 | State Authority Kidnap 요청·검증 RPC 구현 | P0-5-1 |
| P0-5-4 | jjangash | 검증 대기 | 기존 24칸·첫 빈칸·누적 비용 규칙을 Fusion 검증으로 이전 | P0-5-3 |
| P0-5-5 | jjangash | 검증 대기 | State Authority 일반 Merge 요청·검증 RPC 및 동일 종·등급 권한 검증 구현 | P0-5-1 |
| P0-5-6 | jjangash | 검증 대기 | 동일 종·등급 머지는 다음 등급 풀로 승급하고, 머지 불가 점유 슬롯은 서버 권위로 교환 | P0-5-5 |
| P0-5-7 | jjangash | 부분 완료 | Injector·계승 DNA 즉시 적용. 미해금 Mythic은 Injector 거부·DNA 봉인 | P0-5-6 |
| P0-5-8 | kinggusi | 검증 대기 | authoritative Monster 사망 이벤트를 개인/팀 Gold 장부와 Kill 통계에 전달 | P0-3-4, P0-5-2 |

### P0-6 Boss Timer·공용 Lane

| Task ID | 담당 | 상태 | Codex 작업 | 선행 |
|---|---|---|---|---|
| P0-6-1 | kinggusi | 검증 대기 | Boss 제한시간을 Fusion `TickTimer`로 변경 | P0-3-5 |
| P0-6-2 | kinggusi | 검증 대기 | 기존 공용 Lane 경로를 NetworkTransform과 연결 | P0-3-6 |
| P0-6-3 | kinggusi | 검증 대기 | authoritative Boss 처치 이벤트 구현 | P0-6-1 |
| P0-6-4 | kinggusi | 검증 대기 | authoritative Boss 시간 초과 이벤트 구현 | P0-6-1 |
| P0-6-5 | jjangash | 검증 대기 | Boss 시간 초과 시 MatchState를 `FAILED`로 변경 | P0-6-4 |
| P0-6-6 | jjangash | 검증 대기 | Boss 처치 후 다음 Wave 진행 승인 | P0-6-3 |

### P0-7 Legendary 후보·리롤

| Task ID | 담당 | 상태 | Codex 작업 | 선행 |
|---|---|---|---|---|
| P0-7-1 | jjangash | 검증 대기 | Legendary Merge 재료 잠금 상태 구현 | P0-5-7 |
| P0-7-2 | jjangash | 검증 대기 | 개인 해금 수와 무관하게 전투용 풀에서 후보 3종 생성 | P0-7-1 |
| P0-7-3 | jjangash | 검증 대기 | Networked 후보 3종과 남은 리롤 횟수 저장 | P0-7-2 |
| P0-7-4 | jjangash | 검증 대기 | 후보 전체 리롤 RPC 구현 | P0-7-3 |
| P0-7-5 | jjangash | 검증 대기 | 최종 Mythic 선택 RPC 구현 | P0-7-3 |
| P0-7-6 | jjangash | 부분 완료 | 해금 Mythic의 계승 효과 무료 즉시 적용, 미해금은 DNA 보존·효과 봉인 | P0-7-5 |
| P0-7-7 | jjangash | 검증 대기 | Legendary 후보 선택 Unity UI 구현 | P0-7-3 |
| P0-7-8 | kinggusi | 실제 2창 잠금·해제 통과, 사람 인수 대기 | 선택 대기 중 잠긴 재료 Alien의 공격·이동 중단 | P0-7-1 |

### P0-8 Damage·Projectile·Hit

| Task ID | 담당 | 상태 | Codex 작업 | 선행 |
|---|---|---|---|---|
| P0-8-1 | jjangash | 검증 대기 | 기존 DamagePayload에 최종 Hit·Mutation 필드 확정 | P0-1-6 |
| P0-8-2 | jjangash | 검증 대기 | StatCalculator 결과로 AlienAttackSnapshot 생성 | P0-8-1 |
| P0-8-3 | kinggusi | 검증 대기 | Target Search를 State Authority 기준으로 전환 | P0-3-4 |
| P0-8-4 | kinggusi | 검증 대기 | Networked Projectile Spawn 구현 | P0-8-3 |
| P0-8-5 | kinggusi | 검증 대기 | Projectile 충돌 시 DamagePayload 적용을 authoritative하게 처리 | P0-8-1, P0-8-4 |
| P0-8-6 | kinggusi | 검증 대기 | 기존 Kill Deduplicator를 Kill·Support Kill 이벤트와 연결 | P0-8-5 |
| P0-8-7 | jjangash | 검증 대기 | Kill·Support Kill을 골드가 아닌 통계 장부에 기록 | P0-8-6 |

### P0-9 재접속과 복구

| Task ID | 담당 | 상태 | Codex 작업 | 선행 |
|---|---|---|---|---|
| P0-9-1 | jjangash | 검증 대기 | PlayerConnectionState와 연결 종료 감지 | P0-2-2 |
| P0-9-2 | jjangash | 검증 대기 | 연결 종료 중 Session·Gold 장부 유지 | P0-9-1 |
| P0-9-3 | jjangash | 검증 대기 | 보드·Alien·Injector Snapshot 생성 | P0-5-7 |
| P0-9-4 | jjangash | 검증 대기 | Legendary 선택·Mutation 상태 Snapshot 생성 | P0-7-6 |
| P0-9-5 | kinggusi | 검증 대기 | Wave·Monster·Boss Snapshot 제공 | P0-3-6 |
| P0-9-6 | kinggusi | 검증 대기 | Boss TickTimer 복구 정보 제공 | P0-6-1 |
| P0-9-7 | jjangash | 검증 대기 | 동일 User ID 슬롯 예약과 Fusion 권위 상태 재동기화 조정 | P0-9-3~6 |
| P0-9-8 | kinggusi | 검증 대기 | 복구된 Board·Monster Object의 시각 상태 재생성 | P0-9-7 |

### P0-10 Settlement

| Task ID | 담당 | 상태 | Codex 작업 | 선행 |
|---|---|---|---|---|
| P0-10-1 | kinggusi | 검증 대기 | 기존 BattleSummary에 Wave·Monster·Boss Kill 장부 연결 | P0-8-6 |
| P0-10-2 | kinggusi | 검증 대기 | 플레이어별 Kill·Support Kill·Boss Kill 집계 완성 | P0-10-1 |
| P0-10-3 | jjangash | 검증 대기 | 플레이어별 Gold 초기·획득·소비·최종 장부 구현 | P0-5-2 |
| P0-10-4 | kinggusi | 검증 대기 | Match 종료 시 서버 DTO와 일치하는 BattleSettlementSummary 생성 | P0-10-1~3 |
| P0-10-5 | jjangash | 검증 대기 | Settlement 서버 전송 클라이언트와 명시적 Retry 경계 구현 | P0-10-4 |
| P0-10-6 | jjangash | 완료 | 기존 Settlement 서버의 검증·멱등 저장 완성 | P0-10-5 |
| P0-10-7 | jjangash | 완료 | 이탈·관전·미복귀 보상 자격 판정 | P0-10-6 |

> P0-10 implementation update (2026-08-01): Fusion State Authority snapshots per-player initial/earned/spent/final in-game Gold, canonical Kill/Support/Boss Kill audit, and disconnect-derived `abandoned`. `BattleSettlementCoordinator` builds the shared Spring DTO, posts once at Match termination, retains a failed request as pending, and permits only explicit Retry. Server validation and idempotent persistence tests are complete; real Match termination HTTP observation remains in the P0 integration gate.

> P0-10 final-wave/reward correction (2026-08-01): Settlement `finalWave` now uses the Networked `HighestClearedWave`, not the currently attempted Wave. Therefore a failure during Wave 70 settles Wave 69. An empty Battle Scene map setting resolves to the canonical first planet `NEPTUNE`. Disconnect reward exclusion uses a Networked 120-second grace timer; a short disconnect is not immediately marked `abandoned`, and reconnect clears the timer.

### P0-11 Unity Feature Test Hub

모든 기능을 하나의 거대한 Scene에 합치지 않는다. Task별 테스트 Scene은 격리하고, 중앙 Hub가 목록·실행·검증 기록을 연결한다. 상세 기준은 `docs/04_TEST_STRATEGY.md`를 따른다.

| Task ID | 담당 | 상태 | Codex 작업 | 선행 |
|---|---|---|---|---|
| P0-11-1 | kinggusi | 완료 | 기존 1차 Scene·테스트 Scene·Editor 테스트를 조사하고 Task 연결 가능 여부 목록 작성 | 없음 |
| P0-11-2 | jjangash | 완료 | Feature Test Case 메타데이터, Catalog, Task ID·담당·Scene 경로·체크리스트 계약 구현 | P0-11-1 |
| P0-11-3 | kinggusi | 완료 | Unity MCP 또는 Editor API로 중앙 `FeatureTestHub` Scene과 격리 Scene 실행 UI 구현 | P0-11-2 |
| P0-11-4 | kinggusi | 완료 | 기존 `TestGameScene`과 Battle 검증 Scene을 정리하고 Catalog에 등록 | P0-11-3 |
| P0-11-5 | jjangash | 완료 | Catalog 경로·중복 Task ID·Missing Scene·Production Build 포함을 검사하는 Editor 테스트 구현 | P0-11-3 |
| P0-11-6 | jjangash | 완료 | Fusion 2클라이언트 기능 검증 실행 절차와 테스트 데이터 초기화 방식 구현 | P0-2-4, P0-11-3 |
| P0-11-7 | jjangash | 검증 대기 | Hub와 `docs/P0_INTEGRATION_TEST_SCENARIO.md`로 공동 Smoke Test를 수행하고 검증 기록 확정 | P0-11-4~6 |

| Task ID | 담당 | 상태 | 작업 | 선행 |
|---|---|---|---|---|
| P0-11-SHOWROOM-CHARACTER | kinggusi | 부분 완료 | 캐릭터 비교와 카메라 조작. 종별 에셋과 Animation Clip 연결은 제공 후 검증한다. | P0-11-3 |
| P0-11-SHOWROOM-COMBAT | kinggusi | 부분 완료 | 오프라인 Fusion Authority 전투 명령 및 프리셋 검증. 임의 보드·해금 시드와 2클라이언트 격리 검증에는 User/System·Shared 계약이 필요하다. | P0-11-3 |
| P0-11-SHOWROOM-CONTENT | kinggusi | 부분 완료 | 행성·Daily Profile, 실제 Lane·Waypoint, 격리 Wave 시작 검증. | P0-11-3 |
| P0-11-SHOWROOM-BALANCE-V2 | jjangash | 부분 완료 | 상/하 보드·소환·이동/합성/Injector·레벨/사거리·적/보스·활동/구간 DPS·독성·TTK·결과 저장·양쪽 보드 프리셋. 공식/서버/수동 수치 구분 및 실제 Wave2 검증. 정식 포즈 등록·실제 포인터/원격 RPC·사람 인수 잔여. [가이드](BALANCE_LAB_GUIDE.md) | P0-11-3, 사용자 지정 |

계획과 실행 증거는 [Battle 쇼룸 검증 기록](test-reports/BATTLE-SHOWROOM.md)에 남긴다.

> 2026-11-24 표현 연결: 쇼룸 후보 16종 포즈의 외곽 matte를 정리하고, 48칸 SF 타일·9행성 페인트 배경·Development 실제 Battle 외형 alias를 연결했다. 집중 EditMode 116/116, Battle Development/Production 컴파일 검사 및 새 쇼룸 빌드 성공. 동일 PC 두 Standalone의 외형 복제와 W080 Boss 처치 확인. 정식 캐릭터 ID/고유 스킬, Editor Host 및 실제 2PC·장시간·사람 비주얼 인수는 별도이며 기존 부분 완료 상태를 유지한다. commit/push 미수행.

> 2026-11-24 행성 지표형 맵 후속: 사용자의 그림체 분리 지적에 따라 9행성 각각의 지표·타일·실제 Lane·테두리 아트 18 PNG와 Profile을 적용했다. 공통 Battle.unity/4×6/Waypoint/전투 규칙은 유지한다. 최종 집중 EditMode 200/200, 쇼룸·Battle Development·Production 컴파일 검사 및 독립 리뷰 PASS. 최종 9행성 Unity 렌더와 동일 PC 새 2클라이언트 NEPTUNE W009 완료/유닛 복제를 확인했다. 실제 2PC·장시간·사용자 최종 비주얼 인수·정식 ID/고유 스킬 연결은 미완료이며 위 세 쇼룸 항목은 부분 완료를 유지한다. 변경/증거/실행법은 Battle 쇼룸 검증 기록의 마지막 절에 있으며 commit/push는 하지 않았다.

> 2026-11-24 실제 Battle HUD 후속: 사용자 요청으로 메인 UI 참조의 남색/금속/청록 디자인을 기존 Battle.unity 상단·Kidnap·전투 Gold·변이/공명·신화 후보에 적용했다. 9행성 원화/4×6/권위 요청/수식은 보존했다. 집중 EditMode 282/282, 독립 리뷰 PASS, Battle-only Development/Production 빌드 성공. 동일 PC 실제 두 창에서 납치 비용/가격 갱신·복제·공명·Mutation 활성화를 확인하고, R4에서 제품/개발 drawer 배타와 가로·세로 배치를 재검증했다. World 직접 드래그는 자동 조작에서 확인되지 않아 사용자 확인 대기이며 최종 사람 디자인 인수도 미완료다. 기존 Task 완료로 승격하지 않는다. 상세/실행법은 [Battle HUD 보고서](test-reports/BATTLE-HUD-20261124.md). commit/push 미수행.

### P0 자동 검증 체크포인트 (2026-08-01)

- Latest Unity EditMode regression: **335/335 passed**, failed 0, skipped 0.
- P0-9 reconnect snapshot correction: Mythic `freeRerollsRemaining` / `paidRerollsRemaining` now store canonical remaining counts rather than used counters.
- Fusion join failure cleanup: pending User ID reservations are cleared on shutdown, disconnect, and connection failure.
- `P0-8-2` implementation is present: Spring exposes canonical per-player permanent-level attack snapshots, and Fusion State Authority validates the manifest/version before injecting damage, attack rate, and range into runtime Units. The task remains `검증 대기` until the final user integration gate.

- Unity EditMode: `328/328` 통과.
- Server: `286/286` 통과, BalanceTool `70/70` 통과.
- canonical generated JSON과 Battle generated JSON 연속 2회 변환 SHA 동일.
- Unity MCP: `Battle.unity` Loaded=true, Dirty=false, validate issue 0, Missing Script 0, Broken Prefab 0.
- 실제 Fusion Host/Standalone Client: 같은 `MyDefense-Dev` 세션에 Player 1/2 등록, 양쪽 Lane Monster 10마리, 플레이어별 Gold 100,000, canonical/battle hash 일치, NetworkTransform 이동 확인.
- 실제 재접속: Client 종료 시 Player 2 `DISCONNECTED`와 Gold/User ID 보존, 같은 `dev-client` 재실행 시 slot 2·Gold·alive count 복구, Standalone Runtime Error 0 확인.
- 사용자 통합 게이트: uGUI 포인터 입력(Kidnap/Drag/Merge/Mythic 선택), Boss 처치·시간 초과, 재접속, Match 종료 Settlement는 `docs/P0_INTEGRATION_TEST_SCENARIO.md`로 최종 확인한다.
- P0-8-2 실동작 증거: 실제 Fusion Host/Standalone Client에서 양쪽 player catalog 48종을 서버로부터 로드했고, Kidnap된 Unit이 서버 계산 snapshot을 적용했다. Fusion 전투에서는 유효 snapshot 전까지 공격하지 않으며 Battle Runtime은 계산식을 복제하거나 임시 피해 fallback을 사용하지 않는다.
- 릴리스 전 보안 위험: 현재 프로젝트 전반에 인증 계층이 없어 기존 username을 요청 파라미터로 위조할 수 있다. anonymous 개발 identity 허용은 `local` profile에만 한정했지만, 운영 배포 전 인증 principal과 playerId 바인딩이 필요하다.
- 운영 설정 안전장치: base 설정에는 default profile을 두지 않는다. local 개발은 `SPRING_PROFILES_ACTIVE=local`, 운영은 production profile을 반드시 명시하며, profile 생략/prod에서는 local roster Controller와 Adapter가 생성되지 않는 통합 테스트를 유지한다.
- 복구성 위험: attack catalog HTTP 실패는 현재 세션에서 fault latch로 고정된다. 자동 Retry를 금지하는 현재 P0 정책에는 맞지만, 후속 단계에서 사용자 명시 Retry 또는 제한된 재시도 UX를 결정해야 한다.

---

## 2. P1 — Mutation·강화·보상

### P1-1 Mutation

2026-12-23 미해금 Mythic은 계승 DNA만 보존한다. 입장 시 해금한 Mythic과 Normal~Legendary는 즉시 효과를 적용한다. 기준은 [마스터 정책](99_MASTER.md), 절차는 [P0](P0_INTEGRATION_TEST_SCENARIO.md)·[P1 통합 시나리오](P1_INTEGRATION_TEST_SCENARIO.md)를 따른다.

| Task ID | 담당 | 상태 | Codex 작업 |
|---|---|---|---|
| P1-1-1 | jjangash | 검증 대기 | 순수 Mythic Mutation 버튼 상태 구현 |
| P1-1-2 | jjangash | 검증 대기 | 최초 Mutation 300골드 차감·랜덤 추첨 |
| P1-1-3 | jjangash | 검증 대기 | 재변이 비용 `600→1,200→2,400→4,800` 구현 |
| P1-1-4 | jjangash | 검증 대기 | 현재 Mutation을 재추첨 후보에서 제외 |
| P1-1-5 | jjangash | 부분 완료 | 해금 Mythic의 Injector 무료 적용·기존 변이 교체, 미해금 사용 거부 |
| P1-1-6 | kinggusi | 부분 완료 | 활성 변이만 외형·Animation·Effect 연결 및 확인 |

### P1-2 Mutation StatCalculator

| Task ID | 담당 | 상태 | Codex 작업 |
|---|---|---|---|
| P1-2-1 | jjangash | 검증 대기 | 8종 Mutation 스탯 데이터 스키마 정의 |
| P1-2-2 | jjangash | 검증 대기 | 공격력·공격속도·사거리 계산 구현 |
| P1-2-3 | jjangash | 검증 대기 | 지속 피해·경제형·도박형 계산 계약 구현 |
| P1-2-4 | kinggusi | 검증 대기 | 지속 피해 Hit 적용 |
| P1-2-5 | kinggusi | 검증 대기 | 상태 이상 이동·공격 효과 적용 |
| P1-2-6 | kinggusi | 검증 대기 | 광역·단일 Boss형 공격 메커니즘 구현 |

### P1-3 영구·인게임 강화

| Task ID | 담당 | 상태 | Codex 작업 |
|---|---|---|---|
| P1-3-1 | jjangash | 완료 | 영구 강화 레벨·공격 성장 공식 최종 확정 |
| P1-3-2 | jjangash | 완료 | 레벨별 Gold·조각·성장 세포 Balance 최종 조정 |
| P1-3-3 | jjangash | 완료 | 영구 강화 서버 검증·Transaction 마감 |
| P1-3-4 | jjangash | 검증 대기 | 일반 공명 인게임 강화 구현 |
| P1-3-5 | jjangash | 검증 대기 | 신화 공명 인게임 강화 구현 |
| P1-3-6 | kinggusi | 검증 대기 | 강화된 Snapshot을 공격 동작에 적용 |

### P1-4 행성·Monster·Boss 밸런스

| Task ID | 담당 | 상태 | Codex 작업 |
|---|---|---|---|
| P1-4-1 | kinggusi | 완료 | 수성~태양 Monster·Boss 구성안 작성 |
| P1-4-2 | kinggusi | 완료 | 행성별 HP·속도·Boss 패턴 초안 작성 |
| P1-4-3 | jjangash | 완료 | Battle·Monster·Wave Balance JSON 스키마 기반 제공 |
| P1-4-4 | jjangash | 완료 | Battle Excel 변환·검증·Manifest 기반 제공 |
| P1-4-5 | kinggusi | 완료 | Canonical Balance를 Battle 실행기에 최종 연결 |
| P1-4-6 | kinggusi | 검증 대기 | 권장 스펙 기준 전투 난이도 플레이 테스트 |

### P1-5 Settlement 보상

| Task ID | 담당 | 상태 | Codex 작업 |
|---|---|---|---|
| P1-5-1 | jjangash | 완료 | 클리어·패배 보상 계산 정책 구현 |
| P1-5-2 | jjangash | 완료 | 행성별 accountGold 보상 테이블 작성 |
| P1-5-3 | jjangash | 완료 | 관전·이탈·미복귀 자격 판정 구현 |
| P1-5-4 | jjangash | 완료 | 영구 재화 지급 Transaction 구현 |
| P1-5-5 | jjangash | 완료 | 기존 멱등 저장을 영구 보상 중복 지급 방지까지 확장 |
| P1-5-6 | kinggusi | 완료 | 실제 전투 종료 결과와 서버 응답 대조 테스트 — local/dev Host/Client terminal·동일 payload 멱등 재처리 PASS |
| P1-ALPHA-LOOP | Shared | 부분 완료 | 개발용 자동·초대 매칭 → 전투 → 정산·복귀. 호스트 생존 시 참가자 재접속, 명시적 포기·무소환 종료·호스트 만료 경로 적용. 행성 9종 로비·새 행성 보기·보상 표시 반영. 실제 2인 최종 클리어·원격 기기·사람 인수 대기. P1-5-7 운영 매칭과 별개. |
| P1-5-7 | Shared | 부분 완료 | local/dev roster 완료. 게스트/JWT·계정 Principal·Windows 인증 UI/HTTP 구현·검증. Google/Apple 실제 연동·모바일 저장소·production 영속 matchmaking/Photon identity Adapter와 E2E는 남음. **2026-10-15 사용자 결정으로 잔여 운영 작업은 실오픈 준비 시점까지 착수 유예, 공개 서비스 전 필수 완료.** 기존 인증·운영 fail-closed 유지. 유저 Host 유지, 전용 서버는 운영 테스트 후 별도 결정 |

> 8-1 보상 정책 구현 메모: 행성별 80 Wave를 기준으로 `highestClearedWave`(마지막으로 완전히 클리어한 Wave)에 따라 패배/재클리어 Gold를 계산한다. Wave 10~80 체크포인트는 최초 1회만 Gold·Universal Piece를 지급하고, Wave 80 최초 클리어는 행성별 Diamond를 1회 지급한다. 관전자와 연결이 유지된 탈락자는 지급 대상이며, 명시적 이탈/120초 초과 미복귀는 지급하지 않는다. 보상 Balance는 `BattleReward` Excel 시트와 `battle-reward.json`으로 관리한다. Settlement 서버는 Runtime이 확정한 `abandoned` 플래그를 영속화한다. local/dev 실제 2인 terminal Summary·저장·멱등 재처리는 P1-5-6에서 완료했고, production 인증 roster와 장시간 이탈·복귀 운영 검증은 P1-5-7 및 출시 전 2PC 통합 게이트로 유지한다.

> P1 자동 구현·검증 기록(2026-08-02 당시 상태): Mutation 활성화/재변이/Injector, 8종 전투 효과, 영구 강화 Balance, 일반·신화 공명, 9행성·80 Wave·10 Wave 간격 Boss, Settlement HTTP 계약을 구현했다. Boss 공통 패턴 템플릿은 모든 canonical Boss Wave ID로 확장되며 Spawn 시 phase 1, HP 50%에서 이동속도 1.35배가 적용된다. Settlement는 신뢰된 matchmaking/session authority가 사전 등록한 2인 roster와 canonical 완료 Wave별 Spawn/Kill 총계를 대조한 뒤에만 영구 보상을 지급한다. 공개 Attack Snapshot API는 roster를 등록하지 않으며, 신뢰된 provider가 없는 현재 런타임에서는 안전하게 보상을 거부한다. 이미 저장된 동일 정산은 roster 만료·서버 재시작 후에도 기존 결과를 멱등 반환한다. Server 296/296, BalanceTool 70/70, Unity EditMode 359/359, Battle Scene validate issue 0을 통과했다. 실제 Fusion Host/Standalone Client에서의 Mutation·공명·행성 난이도는 `docs/P1_INTEGRATION_TEST_SCENARIO.md` 사용자 통합 게이트로 남기며, 정상 Settlement E2E는 P1-5-7 선행 후 수행한다.

> P1-5-6/7 구현 기록(2026-08-24 당시 상태): Unity Settlement는 `IBattleSessionRosterRegistration` 교체 경계에만 의존한다. local/dev에서는 Fusion State Authority의 두 참가자를 loopback 개발 API로 Spring trusted roster에 원자 등록하고, 등록 성공 후 Wave와 Settlement를 진행한다. 자동 E2E는 roster 등록 → Wave 80 Summary 저장 → 두 사용자 영구 Gold/Universal Piece/Diamond 지급 → 동일 요청 재전송 무중복 지급을 검증한다. Spring Profile 생략/prod에서는 개발 Adapter가 생성되지 않는다. `FUTURE_AUTH_REPLACEMENT` 표식은 production에서 JWT principal + matchmaking 검증 Adapter로 바꿀 위치이며, 운영 Adapter가 없으면 fail-closed한다. Server 310/310, BalanceTool 77/77, Unity EditMode 378/378, Battle Scene validate issue 0. 실제 Fusion Host/Standalone Client 종료 검증 전까지 P1-5-6은 `검증 대기`, production 인증 Adapter 전까지 P1-5-7은 `부분 완료`다.

> P1-5-6 실제 종료 검증(2026-08-27): 최신 `dev`의 Windows Development Build에서 Host=`dev-host`, Client=`dev-client`가 새 non-P1VAL Session으로 W010 Boss timeout `DEFEAT`를 생성했다. Roster 등록은 W001보다 먼저 1회 성공했고, 실제 Summary는 `finalWave=9`, Normal Kill 256, Kill Gold 5,120으로 Spring canonical 검증을 통과했다. 최초 응답은 `ACCEPTED/alreadyProcessed=false`, 캡처한 동일 payload 재전송은 `alreadyProcessed=true`였으며 Settlement 1건·Player 2건·0원 Claim 2건과 양 사용자 영구재화 불변을 확인했다. timeout 뒤 Boss가 남는 결함은 권위 Despawn으로 수정하고 전체 Unity EditMode 439/439 및 실제 Host/Client W010 소멸 스모크를 통과했다. 따라서 P1-5-6을 `완료`로 승격하고 production JWT Adapter는 P1-5-7에 유지한다.

---

## 3. P2 — 후속 콘텐츠

| Task ID | 담당 | 상태 | Codex 작업 |
|---|---|---|---|
| P2-1-1 | jjangash | 완료 | 행성 Stage 해금·입장·보상 서버 구현 |
| P2-1-2 | kinggusi | 검증 대기 | 단일 `Battle.unity`의 `PlanetContentProfile + 환경 Prefab` 기반 행성 Presentation 구현 — P2-1-1 local/dev 입장·roster `mapId` 연결 호환 및 자동검증 PASS, Shared Snapshot `mapId`·production Adapter·jjangash 사람 비주얼 검증 대기 |
| P2-2-1 | jjangash | 완료 | 일일 콘텐츠 횟수·초기화·보상 서버 구현 |
| P2-2-2 | kinggusi | 부분 완료 | 배양 구역 5 Stage와 Daily 문맥 보호. 11월 개발용 Gold로 일반 Kidnap S1~S5 완주, CLEARED·FAILED 후 반복 요청에도 Gold·횟수·보드 불변 확인. 9월 S5 NONE 시간 초과와 GIANT 추가 완주는 별도 기록. 정상 시작 재화 난이도·사람 검증·trusted Daily Result E2E 대기. [검증 기록](test-reports/P2-2-2.md) |
| P2-2-3 | kinggusi | 부분 완료 | 변이 연구소 S1~S5 일반 Kidnap 완주·P1 Lane Boss·상태 복원 확인. 9월 S5 TOXIC 113 Tick·GIANT 49 Splash HP 대조, 11월 S4~5 재검증. 다중 Collider·사망·치명 적중은 Fusion Single로 검사. 일반 재화 난이도·사람 검증·실기기 성능·trusted Daily Result E2E 대기. [검증 기록](test-reports/P2-2-3.md) |
| P2-3-1 | jjangash | 검증 대기 | Settlement 기반 Quest 사실 장부, KST 일일·주간 진행/초기화, 개별·활동도 보상 멱등 수령 API, 메인 로비 Quest UI 구현 — 사용자 UI 수동 검증 대기 |
| P2-3-2 | kinggusi | 부분 완료 | 미완료 Wave Spawn·Kill 장부와 로컬 2인 FAILED 정산·재전송 확인. 11월 8일 `54e3ee7` 서버 회귀 72/72 통과. Quest 처리기 연결·멱등성·개발 및 검증 세션 제외 확인. P1-5-7 이후 운영 인증·매칭과 Quest E2E 대기. [검증 기록](test-reports/P2-3-2-BATTLE-SETTLEMENT-LEDGER.md) |
| P2-3-3 | jjangash | 검증 대기 | 영구 Achievement 27종, 단계형 누적 진행·멱등 보상 API, Quest 화면 업적 탭 구현 — 사용자 UI 수동 검증 대기 |
| P2-4-1 | jjangash | 정책 선행 | 무한 Wave 시즌·랭킹·구간 보상 서버 구현 |
| P2-4-2 | kinggusi | 정책 선행 | 무한 Wave 전투 모드 구현 |
| P2-4-3 | kinggusi | 정책 선행 | 무한 Wave 난이도 증가 공식 구현 |
| P2-5-1 | jjangash | 검증 대기 | Breeding Unity UI·API 연결 — 190조합 Excel/JSON·공개 조합표, 서버 조합 추첨·3슬롯·사용자 단위 요청 멱등 이력·가속 구현. Unity API로 정식 Screen/Shortcut Prefab을 생성하고 Unit 탭 전용 진입, 보상 준비 상태, 조합표를 연결했다. NORMAL~LEGEND 28종 기본 보유, 24시간 타이머, 10분당 Diamond 100 가속 계약을 반영했다. Server 310/310, BalanceTool 77/77, Unity EditMode 396/396, Scene validate 0. 실제 계정의 부모 선택·시작·가속·수령 Play 검증과 최종 아트 적용이 남음 |
| P2-6-1 | jjangash | 부분 완료 | Shop 1차 서버493/493·Balance84/84·상점38/38 PASS(10/15 재실행). Unity 전체732개 실행 중 Battle 고정 hash 기대값1건 실패(담당 승인 대기). 승인된 화면 겹침/옛 가격/스크롤 보완, 9/19 실제 구매·휠·복귀 검증 및 10/15 UI Fixture 휠·럭키 확인/취소·모의 광고 완료 검증. 드래그 이벤트 경로 PASS/네이티브 드래그 미확인. 실행 JAR 교체 오류 복구 및 고유 실행 복사본 보호 추가. 정책 SHOP_POLICY.md, 검증 test-reports/SHOP-P2-6-1-2026-09-19.md. 실제 광고 SDK·스킨·패스·현금 상품 후속, 사람 인수 대기 |
| P2-6-2 | kinggusi | 대기 | 스킨·Projectile·처치 Effect 적용 |
| P2-7-1 | jjangash | 부분 완료 | 기본 흐름/추가 정책 승인 및 1차 기술 기본값 기록. 무료 연습·강화 비소비 안내·나중에 하기·기존 계정 선택 진입·계정당 1회·보유 보존 확정. 연습 완료 증거/보드 재개 정밀도는 Battle 합의 후속. policies/TUTORIAL_POLICY.md |
| P2-7-2 | jjangash | 부분 완료 | JWT principal-only 진행 API·단계/revision 검증·requestId 영속 멱등 장부·계정 잠금·Mythic 29/30 missing-only 원자적 해금 구현. 18개 서버 집중 테스트(파일DB context 재시작·동시 수령·부분 실패 rollback 포함) PASS. trusted TutorialPracticeVerifier 기본 unavailable로 실제 연습 완료 차단, Battle 증거 Adapter 후속 |
| P2-7-3 | jjangash | 부분 완료 | 전투 탭 선택 진입·안내/닫기/재개/조회 복구·보상/교배 위치 UI 및 Editor-only NO HTTP Fixture/Feature Hub 등록. 프로필·실제 강화/교배 소비 유지. ITutorialPracticeLauncher 기본 미연결, 실제 연습 완주 E2E·최종 사람 인수 대기. test-reports/P2-7-TUTORIAL.md |

> P2-1 정책 확정(2026-08-27): 행성 자체를 Stage로 사용하고 서버가 trusted roster에서 확정한 canonical `mapId`를 Fusion Session/Snapshot/Settlement까지 고정한다. Battle은 단일 `Battle.unity`와 공통 Board/Lane/Waypoint/Boss Runtime을 유지하며 `PlanetContentProfile`과 presentation-only 환경 Prefab으로 배경·재질·조명·Particle/환경 Effect만 교체한다. Additive Scene과 행성 고유 기믹·Boss 패턴·컷신은 1차 범위에서 제외한다. 알 수 없거나 비활성인 mapId, canonical PlanetBattle 대비 Profile 누락·중복·비활성은 fallback 없이 Wave 시작 전에 fail-closed한다. local/dev 구현은 진행하되 production 완료 판정에는 P1-5-7 JWT/matchmaking Adapter와 실제 2클라이언트 Smoke Test가 필요하다.

> P2-1-2 local/dev 구현 기록(2026-08-27): authoritative `NetworkString<_16>` mapId 최초 고정, Client 복제 대기·불일치 fail-closed, Spawn 초기화 race 차단, 9개 canonical Profile/환경 Prefab/Material/Effect placeholder 및 presentation allowlist 검증을 구현했다. PlanetContent targeted 14/14, Unity 전체 EditMode 455/455, compile error 0, 독립 리뷰 Blocker 0/Major 0으로 PASS했다. 현재 Shared `BattleSessionSnapshot`에는 mapId가 없으므로 Snapshot schema 확장은 Shared 담당 후속 의존성으로 남긴다. 최종 상태는 사람 비주얼 검증, 실제 2클라이언트 Smoke, P1-5-7 production Adapter 전까지 `검증 대기`다.

> P2-1-2 최신 dev 동기화 기록(2026-08-31): 완료된 P2-1-1의 local/dev 행성 입장·trusted roster `mapId` 계약과 PlanetContent의 authoritative Fusion `mapId` binding을 함께 유지한다. 서버가 승인한 canonical `mapId`가 Session Adapter를 통해 동일 Profile로 적용되고, 알 수 없거나 불일치하는 값은 Wave 시작 전에 fail-closed한다. 최신 `origin/dev` `3816fae` 병합 후 집중 EditMode 72/72, 전체 EditMode 478/478, Battle Scene 자동 검사, `Battle.unity` 단독 Windows Development Build를 통과했고 독립 리뷰 차단 0으로 판정됐다. 남은 완료 게이트는 Shared `BattleSessionSnapshot.mapId` 계약, P1-5-7 production JWT/matchmaking Adapter, 실제 production 경계 2클라이언트 Smoke, jjangash 사람 비주얼 PASS다.

> P2-1-2 Snapshot v3 후속(2026-09-02): PR #110이 병합된 `origin/dev` `e422255` 기준으로 Shared `BattleSessionSnapshot.mapId` 의존성을 해소했다. Battle reconnect Snapshot 캡처는 spawned State Authority의 `AuthoritativeMapId` 누락 및 `BattleSessionContext.MapId`와의 ordinal exact 불일치를 fail-closed하고, 검증된 authority 값을 Snapshot에 투영한다. 서버 권위 `SessionSource`는 Unity Snapshot에 추가하지 않는다. PlanetContent·Session Adapter·State Authority·reconnect 집중 EditMode 72/72, Unity 전체 EditMode 504/504, compile error 0을 통과했다. 호출 가능한 Unity MCP 도구는 0개였고 Scene/Prefab은 변경하지 않았다. 남은 완료 게이트는 P1-5-7 production JWT/matchmaking Adapter, 실제 production 경계 2클라이언트 reconnect Smoke, jjangash 사람 비주얼 PASS다.

> P2-3-2 Shared 선행 계약 보정(2026-08-30): FAILED 매치에서 `finalWave + 1` 미완료 Wave의 실제 Spawn과 처치를 분리 검증하도록 Unity/Spring `BattleSettlementSummary`에 `waveSpawnFacts`와 `partialWaveKills`를 확정했다. 두 장부는 `spawnGroupId`, canonical Spawn row/ordinal, `fieldOwnerPlayerSlot`을 공유하고 Kill 귀속은 `killerPlayerSlot`/`supportPlayerSlot`으로 표현한다. `killedAtTick`과 사용자 ID 기반 귀속은 전송 계약에서 제거했다. Fusion `ulong runtimeMonsterId`는 decimal string으로 전송하며 두 배열을 unsigned 정렬한다. `summaryHash`는 해당 속성 자체를 제외한 canonical JSON의 SHA-256으로 Unity/Spring 동일 fixture를 고정한다. Battle State Authority의 실제 장부 투영과 Quest 영속 Processor 연결은 후속 구현·2클라이언트 검증 전까지 남아 있어 `부분 완료`다.

> P2-2-1 구현 기록(2026-08-30): `CULTIVATION_ZONE`과 `MUTATION_LAB`은 각각 KST 자정 기준 하루 3회, Stage 1~5 순차 해금, 입장 즉시 차감, 일반 실패 소모, trusted 매칭·Session·서버 장애 반환 정책을 사용한다. 최초 클리어는 기본 보상과 같은 양을 1회 추가하고 클리어 Stage만 소탕한다. 사용자별 request ID와 operation/payload를 함께 저장해 입장·결과·반환·소탕을 멱등 처리하며 동일 사용자 병렬 요청은 pessimistic lock으로 직렬화한다. Excel `DailyContent` 시트에서 `daily-content.json`을 생성하고 성장 세포·변이 촉매를 영구 재화로 지급한다. local/dev 결과 API는 loopback으로 제한하고 production JWT principal Adapter 전에는 공개 Controller를 fail-closed한다. 실제 두 던전 전투는 P2-2-2·P2-2-3에서 연결한다. Server 전용 11/11, 전체 351/351, BalanceTool 77/77, Unity EditMode 461/461 및 독립 리뷰 P0/P1 0을 기준으로 완료 처리했다. 로비 재화 카드의 최종 해상도·아트는 사용자 시각 검증이 남는다.

> P2-2-2·3 Shared/User-System 선행 계약(2026-09-02): 두 일일 전투를 솔로·단일 `Battle.unity`·Player 1 Board/Lane 전용으로 확정하고 Stage 1~5를 각각 3/4/5/6/7 Wave, 120/150/180/210/240초로 정의했다. Excel `DailyBattleStage` 50행에서 `daily-battle-stage.json`을 생성해 Spring Registry와 Unity canonical loader가 동일 수치를 검증한다. Shared `DailyBattleSessionContext` schema v1은 `runId`, `battleSessionId`, `contentType`, `stage`, canonical `mapId`, Balance version/hash를 Unity/Spring 공용 fixture로 고정하고 `sessionSource`는 서버 소유로 제외했다. 배양 구역은 일반 Monster·상태 이상 없음, 변이 연구소는 일반/Elite·Wave 상태 이상·마지막 Wave Boss를 사용한다. Server 363/363, BalanceTool 82/82, Unity 계약 집중 32/32 및 전체 EditMode 506/506, `convertBalance`, Unity sync, compile error 0을 통과했다. 실제 State Authority 실행·Daily Result trusted Adapter·placeholder 환경 Profile은 kinggusi의 P2-2-2·3 Battle 구현 범위이므로 두 Task는 `대기`다.
> P2-3-2 Battle 장부 구현(2026-08-30): canonical `spawnGroupId`를 Wave runtime까지 보존하고 State Authority가 성공적으로 생성한 Monster의 Runtime ID, Spawn group/row/ordinal, owner slot을 세션 장부로 기록한다. FAILED에서 `finalWave + 1`의 실제 Spawn 전체를 `waveSpawnFacts`, 그중 실제 Kill만 `partialWaveKills`로 투영하며 player ID는 trusted Summary의 slot 1/2로 변환한다. 두 배열은 `ulong` 숫자 순서로 정렬하고 개인/팀 Kill·Support·Boss·KillGold 및 Player Gold 장부식을 Settlement 생성 전에 재검증한다. VICTORY는 두 배열을 비우며 Unity/Spring v2 hash fixture `d48e3596480b89baa9b17e71acb8e9a833cfc1eb42fe8d46aa8653250e0bb2a6`, Battle 집중 EditMode 45/45, 전체 EditMode 462/462, Battle-only Windows Standalone Build를 통과했다. 새 non-P1VAL Session의 Host/Client 접속 및 trusted roster 등록도 통과했으나 자동 실행 보드가 비어 terminal 상태가 발생하지 않아 실제 FAILED POST·응답 대조는 남았다. User/System Quest 영속 Processor 연결과 해당 Smoke 전까지 상태는 `부분 완료`로 유지한다.

> P2-3-2 최신 dev 동기화 기록(2026-08-31): PlanetContent PR #102와 P2-1-1이 포함된 `origin/dev` `f2ff276`을 충돌 없이 병합했다. authoritative Fusion `mapId` 고정·불일치 fail-closed와 State Authority Spawn/Kill audit·FAILED Settlement projection을 함께 보존했다. Settlement/PlanetContent/StateAuthority 집중 EditMode 160/160, 전체 EditMode 481/481, Battle Scene 검사(Missing Script 0, Broken Prefab 0), `Battle.unity` 단독 Windows Development Build를 통과했다. 실제 terminal FAILED POST·응답 대조와 User/System Quest 영속 Processor 연결은 아직 남아 있으므로 상태는 `부분 완료`다.

> P2-3-2 미완료 Wave Settlement 스모크 보완(2026-09-01): non-P1VAL Development Session의 State Authority가 `RUNNING`, `currentWave == highestClearedWave + 1`, 실제 Spawn/Kill audit과 미해소 Spawn을 확인한 뒤 기존 terminal 경로로 `FAILED`를 정확히 한 번 확정하는 수동 스모크 진입점을 추가했다. Production Build와 P1VAL에서는 컴파일 또는 실행되지 않는다. Fixture 규칙 29/29, 관련 집중 EditMode 117/117, 전체 EditMode 493/493, `Battle.unity` 단독 Windows Development Build(error 0), 독립 리뷰 차단 0을 통과했다. 실제 Session `P23-PARTIAL-20260901-225458`에서 `DEFEAT/finalWave=2`, Wave 3 Spawn fact 4건과 Partial Kill 2건을 전송해 최초 `ACCEPTED/alreadyProcessed=false`, Unity/Spring SHA-256 일치, 동일 payload 재전송 `alreadyProcessed=true`, H2 Settlement 1건/Player 2건을 확인했다. Battle 측 실제 HTTP 게이트는 완료됐으며 User/System Quest 영속 Processor 연결 전까지 상태는 `부분 완료`를 유지한다.

> P2-3-1 Quest Settlement 기반 구현(2026-09-02): trusted roster가 서버에서 부여한 `SessionSource(PRODUCTION/LOCAL_DEVELOPMENT/VALIDATION_FIXTURE)`를 Settlement에 영속하고, `PRODUCTION` 정산만 Quest 영구 진행에 반영한다. `QuestSettlementProcessor`는 저장된 Player Settlement 총계에서 참가·승리·행성 승리·완료 Wave·Kill·Support Kill·Boss Kill 사실을 만들며 `(settlementId, userId, questConditionId)` unique 장부와 사용자 잠금으로 동시 재처리까지 정확히 한 번 반영한다. FAILED의 미완료 Wave Kill/Support Kill은 이미 검증된 Player 총계에 포함되므로 partial 배열을 다시 더하지 않는다. Shared `BattleSessionSnapshot`은 authoritative `mapId`를 추가해 schema v3로 올리고 Builder 투영·누락 거부와 Unity/Spring 공용 JSON fixture를 검증한다. 기존 Settlement null source는 production으로 추정하지 않고 Quest에서 제외하며 운영 Migration 순서는 `docs/DATABASE_MIGRATION_POLICY.md`에 고정했다. Server 357/357, BalanceTool 77/77, Unity Shared 21/21 및 전체 EditMode 496/496를 통과했다. 일일/주간 Quest 정의·보상·초기화·조회 API/UI와 production JWT/matchmaking Adapter 및 production E2E가 남아 `부분 완료`다.

> P2-3-1 일일·주간 Quest 완성(2026-09-02): Excel `Quest`/`QuestMilestone`을 canonical `quest-balance.json`으로 변환하고 일일·주간 각 4개 Quest와 활동도 25/50/75/100 보상을 정의했다. Settlement의 production 사실은 KST 일자/월요일 주차별 진행도에도 정확히 한 번 반영되며, 이전 주기 데이터 삭제 없이 새 cycle key를 사용한다. 조회 API는 서버 시간·다음 초기화·진행도·수령 상태를 반환하고, 개별 Quest 및 활동도 보상은 `(userId, rewardKey)`와 `(userId, requestId)` unique 장부로 중복 지급을 차단한다. 메인 로비에 일일/주간 탭, 활동도 게이지, 구간 보상, 개별 보상 수령 UI와 알림 배지를 추가했다. Server 370/370, BalanceTool 82/82, Unity EditMode 512/512를 통과했고 Unity MCP PlayMode에서 일일/주간 각 Quest 4개·활동도 보상 4개 렌더링과 탭 전환, 신규 오류 0건을 확인했다. 사용자 화면·실제 수령 버튼 수동 검증 전까지 `검증 대기`로 유지한다.

> P2-3-3 영구 Achievement 완성(2026-09-03): Excel `Achievement` 시트에 전투 참가·승리·완료 Wave·Monster/Boss/Support Kill의 단계형 업적과 해왕성~태양 행성 승리 업적을 합계 27종 정의하고 기존 canonical `quest-balance.json`에 함께 생성한다. 서버가 승인한 `PRODUCTION` Settlement 사실만 기존 영구 `quest_progresses`에 누적하며, 일일·주간과 달리 초기화하지 않는다. ABORTED 결과와 이탈 참가자는 영구/주기 진행 모두에서 제외한다. 업적 보상은 `ACHIEVEMENT:<achievementId>` reward key와 requestId unique 장부로 정확히 한 번 지급한다. 메인 로비 Quest 화면에 일일/주간/업적 3개 탭과 합산 알림 배지를 연결했다. Settlement 최초 승인·동일 payload 재전송, 영구/주기 진행 동시 반영, ABORTED 제외, 업적 미완료·미존재 거절을 포함해 Server 374/374, BalanceTool 82/82, Unity EditMode 513/513을 통과했다. Unity MCP PlayMode에서 실제 API의 업적 27개, 영구 누적 표기, 주기 패널 숨김, 탭 전환 후 신규 앱 오류 0건을 확인했으며 사용자 화면·실제 보상 수령 수동 검증 전까지 `검증 대기`로 유지한다.

---

## 3.1. P3 — 소셜·장기 운영

`99_MASTER.md` §17과 [클랜 정책](policies/CLAN_POLICY.md)에 따라 클랜 본기능을 분리한다. 기존 로비 클랜 탭은 본기능 완료를 의미하지 않는다. 2026-11-02 승인된 생성·가입·권한·검색·소개·공지·목록을 1차 범위로 하며 출석·기부·채팅·클랜 Boss·클랜 상점·시즌 경쟁은 제외한다.

| Task ID | 담당 | 상태 | Codex 작업 | 선행 |
|---|---|---|---|---|
| P3-1-1 | jjangash | 완료 | 사용자 승인 핵심 정책 및 구현 기본값 분리 문서화, 독립 리뷰 PASS | 사용자 정책 승인 |
| P3-1-2 | jjangash | 완료 | 클랜 서버 1차·영속화·Principal 권한·멱등/경합 완료. 집중38/38·전체서버549/549·Balance84/84·독립 리뷰 PASS. UI·운영 DB 출시는 별도 | P3-1-1 |
| P3-1-3 | jjangash | 부분 완료 | UI/API·정책/견적/재시도 및 격리 Fixture 구현. 한줄UI·raycast/drag계약 포함49/49·후속 독립리뷰 승인. 실제HTTP 생성·신청·승인/50000골드차감·수정후한줄소개/공지·MEMBER권한 확인. 역할변경/위임/추방/탈퇴/해산 등 실제HTTP 나머지·실사용드래그/사람인수 잔여. 전체Unity805중기존Battle hash1실패 유지 | P3-1-2 |

---

## 4. 권장 실행 순서

### 현재 적용 순서 — 2026-11-02

1. 승인된 클랜 정책·서버 1차(P3-1-1/2)는 완료했고 **P3-1-3 UI는 부분 완료**다. 확장 후 서버552/552·Balance84/84·클랜UI49/49 및 독립 코드 리뷰를 통과했다. 최종 전체Unity805 중804 PASS/기존Battle hash1 FAIL이다. 실제HTTP 생성/신청/승인/한줄설정/일반멤버 권한은 확인했다. 다음 게이트는 역할변경·위임·추방·탈퇴·해산 등 실제HTTP 잔여/실사용 드래그/최종 사람 인수다. 자동drag 입력이 held 이동을 전달하지 못함을 확인했으며 서버·자동 테스트 완료를 UI 인수 완료로 간주하지 않는다.
2. 상점 1차는 `deb00df` 커밋·푸시 후 잔여 검증을 유지한다. P2-7-2·3 튜토리얼 User/System 1차는 당시 서버511/511·Balance84/84·Unity24/24 통과, 실제 로비 시작/닫기/Play 재시작 복구를 확인했다. Battle 연습 Adapter·완주 E2E·최종 사람 인수는 남긴다. 상점 자동 검증과 최종 사람 인수도 구분한다.
3. 클랜 회귀 당시 `BattleCanonicalBalanceTests`의 고정 Balance hash 검사가 실패했다. 11월 8일 Battle 검증용 작업 폴더에서 현행 bundle을 대조해 Unity 879건 통과를 확인했다. 통합 브랜치의 후속 조치는 위 11월 11일 Battle canonical hash 기록을 따른다.
4. 새로 발견한 화면 오류나 계획과 다른 동작은 사용자에게 보고하고 수정 승인을 받은 뒤 재검증한다. 클랜 출석·기부·채팅·Boss·상점·시즌 및 상점 후속 광고 SDK·스킨·패스·현금 상품은 이번 완료 범위에 포함하지 않는다.
5. P1-5-7 잔여 운영 구현은 실오픈 준비 시점에 재개하며, 공개 서비스 전에 외부 로그인·모바일 보안 저장·trusted matchmaking/Photon identity·운영 E2E 게이트를 완료한다. 유예 기간에도 production Adapter 미구성 시 거부하는 경계는 유지한다.

아래 1~4차 순서는 기존 전투 기반 구현의 선행 관계를 보존한 기록이다.

### 1차: 계약 고정

1. jjangash: `P0-1-1`
2. jjangash: `P0-1-2`
3. jjangash: `P0-1-3`
4. jjangash: `P0-1-4`
5. kinggusi: `P0-1-5`
6. jjangash: `P0-1-6`

### 상시 QA 기반 작업

- kinggusi: `P0-11-1 → P0-11-4`
- jjangash: `P0-11-2, P0-11-5 → P0-11-7`
- `P0-11`은 제품 기능 구현을 대체하지 않으며, Scene/Prefab 편집과 충돌하지 않는 시점에 순차 진행한다.

### 2차: 첫 병렬 작업

- jjangash: `P0-2-1 → P0-2-4`
- kinggusi: `P0-3-1 → P0-3-6`

첫 통합 목표:

> 두 클라이언트가 같은 방에서 같은 Wave·Monster·Boss를 본다.

### 3차: 규칙과 전투 병렬 작업

- jjangash: `P0-5 → P0-7`
- kinggusi: `P0-6 → P0-8`

두 번째 통합 목표:

> 두 플레이어가 Kidnap·Merge하고 같은 Monster를 공격하며 탈락 상태가 일치한다.

### 4차: 복구와 정산

- jjangash: `P0-9-1~4, P0-9-7, P0-10-3, P0-10-5~7`
- kinggusi: `P0-9-5~6, P0-9-8, P0-10-1~2, P0-10-4`

최종 P0 통합 목표:

> 2인 입장부터 80 Wave 종료, 재접속, Settlement 저장까지 한 흐름으로 동작한다.

---

## 5. Codex 작업 요청 템플릿

### jjangash(User/System)용

```text
docs/98_IMPLEMENTATION_TASKS.md의 [Task ID] 작업을 수행해줘.

목표:
[해당 행의 Codex 작업]

반드시 읽을 문서:
- AGENTS.md
- docs/99_MASTER.md
- docs/98_IMPLEMENTATION_TASKS.md
- docs/ai/User.md
- docs/ai/Shared.md

담당:
- User/System

금지:
- Battle 담당 파일 수정 금지
- Scene/Prefab YAML 직접 수정 금지
- 임의 GUID/.meta 생성 금지
- commit/push 금지

작업 전:
- 계획
- 예상 변경 파일
- Battle/Shared 영향 보고

완료 후:
- 변경 파일
- 컴파일 결과
- 테스트 결과
- 위험과 후속 Task 보고
```

### kinggusi(Battle)용

```text
docs/98_IMPLEMENTATION_TASKS.md의 [Task ID] 작업을 수행해줘.

목표:
[해당 행의 Codex 작업]

반드시 읽을 문서:
- AGENTS.md
- docs/99_MASTER.md
- docs/98_IMPLEMENTATION_TASKS.md
- docs/ai/Battle.md
- docs/ai/Shared.md

담당:
- Battle

금지:
- Economy, Kidnap, Merge, Mutation 규칙 수정 금지
- Spring Boot 비즈니스 로직 수정 금지
- Shared 계약 직접 변경 금지
- Scene/Prefab YAML 직접 수정 금지
- commit/push 금지

Shared 변경이 필요하면:
- 필요한 필드
- 사용 위치
- 변경 이유
- Breaking Change 여부만 보고

작업 전:
- 계획
- 예상 변경 파일
- User/System/Shared 영향 보고

완료 후:
- 변경 파일
- Unity 컴파일 결과
- 테스트 결과
- Missing Reference 여부
- 위험과 후속 Task 보고
```

---

## 6. 작업 완료 갱신 규칙

각 Task 완료 후 해당 행의 상태를 갱신한다.

```text
대기 → 부분 완료 → 검증 대기 → 완료
```

완료로 변경할 조건:

1. 담당 도메인 컴파일 성공
2. 관련 자동 테스트 성공
3. Shared 변경이면 양쪽 컴파일 성공
4. Unity 작업이면 Missing Script/Reference 확인
5. 코드 변경은 독립 읽기 전용 리뷰에서 필수 수정 사항 없음
6. Unity 기능이면 Task 전용 자동 테스트 또는 테스트 Scene과 Feature Test Hub 등록
7. Unity UI·Scene·입력·연출·2인 상호작용이면 jjangash와 kinggusi 모두 PASS
8. 후속 Task가 사용할 공개 API 또는 인수인계 기록 작성

Task 상태만 바꾸는 커밋은 구현 커밋에 함께 포함할 수 있다.

---

## Battle 비주얼 개선 후속 기록

현재 Battle 네트워크 검증은 기능·동기화 우선으로 진행한다. 이후 별도 비주얼 작업에서 다음 방향을 적용한다.

- 2.5D 캐릭터형 Alien/Monster 표현으로 교체
- 기존 Grid 기반 구조를 유지하면서 3D 맵 타일의 높낮이·재질·테두리·그림자 개선
- 유닛 idle/attack 애니메이션과 공격 이펙트 추가
- 카메라 원근감 및 조명으로 필드 깊이감 강화
- 공용 Boss Lane 전용 연출 추가
- Fusion NetworkObject는 상태·위치 동기화에 집중하고 모델/애니메이션은 로컬 표현으로 분리

이 항목은 현재 네트워크 연결·필드 관점 구현 완료 후 진행하는 후속 작업이며, 이번 단계에서는 구현하지 않는다.

---

## Battle P0-2/P0-5 현행화 (2026-07-23)

- **P0-2-5 / P0-2-6: 검증 대기**
- 완료된 범위: Battle Scene 세션 Adapter, 자동 Host/Client 연결, 개인 필드·공용 Lane 초기화, 플레이어별 Networked inGameGold, canonical Kidnap Pool, 24칸 첫 빈 슬롯 배치, 누적 소환 비용, 네트워크 보드 점유 상태, 드래그 이동.
- 추가 구현 범위: Alien ID·등급·Mutation 메타데이터의 Networked 보존, 동일 종·등급 Merge, 다음 등급 결과, Legendary Mythic 후보/리롤 상태, Mutation Injector, 머지 불가 점유 슬롯의 State Authority 교환.
- 자동 검증: Unity EditMode 및 서버/Balance 회귀 테스트는 기존 통과 기록을 유지한다. Standalone은 빌드 환경 Assertion으로 최신 fallback 수정 반영 여부를 별도 확인해야 한다.
- 현재 수동 검증 대기: Host/Client 양쪽 소환, Gold 독립 차감, 빈 슬롯 이동, 정상 Merge, 서로 다른 등급·종 드래그 시 Swap, Injector 적용, 두 화면의 상대 필드 표시, 반복 이동 후 위치·크기 유지.
- 기존 로비 `/game/merge` API는 Battle Runtime 경로에서 사용하지 않는다. Battle Merge/Swap은 Fusion State Authority가 판정한다.
- P0-2-5/P0-2-6과 P0-5-1/P0-5-4~7은 코드 구현 후 사람 수동 검증이 남은 `검증 대기` 상태다. 검증 완료 전 다음 P0 기능을 완료로 승격하지 않는다.

## P0 자동검증 미완료 목록 (2026-07-23)

현재 서버/Balance 자동검증은 통과했지만, 아래 항목은 Unity Editor/MCP 또는 실제 Fusion 2클라이언트 실행이 필요해 자동검증 완료로 처리하지 않는다.

### Unity Editor·MCP 미검증

- MCP Bridge 재기동 및 Codex 연결: Codex 설정은 `http://127.0.0.1:8081/mcp`를 사용하지만 현재 8081 리스너가 없어 연결 확인 불가.
- Unity 최신 변경분 스크립트 컴파일: 배치 EditMode 실행은 열린 프로젝트 충돌로 결과 XML을 생성하지 못함.
- Unity EditMode 전체 회귀 테스트: 실제 Unity Test Runner 결과 미확인.
- SampleScene/Battle Scene 로드·Dirty·Validate·Missing Script·Broken Prefab 검증 미완료.
- FeatureTestHub 및 격리 검증 Scene: 아직 구현·등록·실행 검증 전(P0-11).

### Fusion 2클라이언트 미검증

- P0-2-5/P0-2-6: Host/Client 양쪽 Session Adapter 초기화와 두 개인 필드·공용 Lane 초기화.
- P0-5-1: 플레이어별 Networked in-game Gold의 독립 차감 및 동기화.
- P0-5-2: Lane과 마지막 공격자에 관계없이 canonical `killGold`를 두 플레이어의 독립 개인 지갑에 동일하게 지급.
- P0-5-4: 24칸 첫 빈 슬롯·누적 비용 Kidnap 권위 검증.
- P0-5-5/P0-5-6: 동일 종·등급 Merge, 다음 등급 승급, 불가 조합 Swap.
- P0-5-7: 당시 검증 대상은 Mutation Injector 사용과 Pending DNA 계승이었다. 현행 검증은 위 P0-5-7과 P0 통합 시나리오를 따른다.
- P0-5-8: Monster 사망 이벤트와 Gold 장부 연결.
- P0-6 Boss Timer·공용 Lane: TickTimer, Boss 처치/시간초과, MatchState 전환.
- P0-8 Damage/Projectile/Hit: 네트워크 Projectile, 권위 충돌, DamagePayload, Kill/Support Kill 장부.
- P0-9 재접속/복구: 연결 종료, Snapshot, Boss Timer 복구, 재접속 재적용.
- P0-10 Settlement: Unity Summary 생성·전송과 서버 정산의 실제 런타임 연동.

### 자동검증 완료로 인정된 범위

- Spring 서버 테스트: 175건 통과.
- BalanceTool 테스트: 38건 통과.
- `compileJava`, `convertBalance`, Balance JSON 결정성, `git diff --check`: 통과.
- 위 결과만으로 P0 전체 완료 또는 Unity/Fusion 통합 완료로 판정하지 않는다.

### 완료 조건

1. MCP Bridge를 8081로 복구하거나 Codex 연결 포트를 실제 Bridge 포트와 일치시킨다.
2. Unity EditMode 결과 XML과 컴파일 로그를 확보한다.
3. P0-2~P0-10의 Feature Test Case를 P0-11 Hub에 등록하고 자동 실행한다.
4. Host/Client 실제 통합 테스트를 통과시킨다.
5. 독립 리뷰에서 P0/P1 지적이 없음을 확인한 후에만 해당 Task를 `완료`로 승격한다.

## 통합 검증 운영 계획 (2026-07-23)

- P0~P2를 하나의 거대한 상태 공유 Scene으로 묶지 않는다. Task별 격리 Scene/Fixture와 공통 Feature Test Hub를 사용한다.
- 각 Task는 순수 단위 테스트 → Unity EditMode/Server 테스트 → MCP 읽기 검증 → 필요한 경우 PlayMode 2인 Smoke Test 순서로 진행한다.
- Fusion 2인 검증은 Host와 Standalone Client를 별도 프로세스로 실행하고, 세션·User ID·Gold·보드·Wave 상태를 양쪽 로그와 화면에서 대조한다.
- MCP는 Unity Editor의 Scene 열기, PlayMode 전환, 버튼/입력, Hierarchy·Console·Networked 상태 읽기를 자동화할 수 있다. 실제 두 프로세스의 모든 입력과 외부 네트워크 조건은 환경에 따라 사람이 최종 확인한다.
- 자동 통합 검증을 위해 P0-11 Feature Test Hub가 필요하다. 각 Case에는 Task ID, 격리 Scene, 초기화 Fixture, 기대 상태, 정리 절차를 등록하며 Production Build에는 포함하지 않는다.

### 처치 Gold 계약 현행화

- `monster-spec.json.killGold`가 인게임 Gold의 유일한 수치 원천이다. 클라이언트 입력이나 계정 Gold를 처치 이벤트에 사용하지 않는다.
- `EACH_FIELD`와 `BOSS_SHARED` 모두 canonical `killGold`를 두 플레이어의 개인 지갑에 각각 동일하게 1회 지급한다.
- `fieldOwnerPlayerId`와 `killerPlayerId`는 지급 대상 결정에 사용하지 않고 필드·처치 통계와 감사 정보에만 사용한다.
- 지급 중복 키는 `(battleSessionId, runtimeMonsterId)`이고 State Authority에서만 소비 처리한다. 기존 레거시 `/game/enemy/kill`은 신규 Battle 흐름에서 사용하지 않는다.
- 현재 P0-5 구현의 중복 키 보관은 State Authority 메모리 장부이며, Host migration/재접속 이후 복구는 P0-9 Snapshot에서 영속화한다. 그 전까지 동일 Session의 Authority 교체는 최종 통합 검증에서 명시적으로 제외하고 위험으로 기록한다.
- 처치 Gold 소비는 플레이어별 개인 지갑에서 독립적으로 처리하며, `TeamInGameGold`는 처치 보상에 사용하지 않는다.
- P0/P1/P2 전체 통합 완료 기준은 단위·회귀 테스트 통과만이 아니라, 변경 Task의 독립 리뷰와 Host/Client 수동 Smoke Test 기록까지 포함한다.

## Codex 작업 오케스트레이션 및 기록 규칙 (2026-07-23)

- PM 메인 Thread는 이 문서에서 가장 높은 우선순위의 실행 가능한 Task를 선택하고, 의존성·소유권·변경 범위를 먼저 보고한다.
- 구현 Thread는 지정된 Task의 코드, Unity MCP 작업, 단위 테스트를 수행한다. Unity `.unity`/`.prefab` YAML은 직접 수정하지 않는다.
- 독립 리뷰 Thread는 읽기 전용으로 diff, 정책, 소유권, 테스트 누락과 위험을 검토한다. 구현 Thread는 자기 작업을 승인할 수 없다.
- 구현 완료 후 순서는 `단위 테스트 → 영향 범위 회귀 테스트 → Unity MCP 검증 → 독립 리뷰 → 필요한 사용자 통합 테스트`이다.
- Unity UI, Scene, Fusion 2인 상호작용은 사용자 통합 테스트 전까지 `검증 대기`로 기록한다.
- 자동 테스트·회귀·MCP 검증·독립 리뷰가 통과하고 사용자 검증이 필수가 아닌 Task는 별도 추가 승인 없이 기능 파일만 명시적으로 stage하여 Task 단위 commit/push를 수행한다.
- 사용자 통합 테스트가 필수인 Task는 자동 commit/push하지 않고 `검증 대기`로 보고한다. 사용자 테스트가 통과하면 해당 Task의 상태와 검증 기록을 갱신한 뒤 commit/push한다.
- 기존 로컬 변경, MCP/Packages/ProjectSettings/Photon 변경, 임시 빌드 산출물은 기능 commit에 포함하지 않는다.
- 각 Task 완료 기록에는 Task ID, 구현 요약, 변경 파일, 자동 테스트, MCP 결과, 리뷰 결과, 사용자 검증, commit SHA, push 결과, 잔여 위험과 다음 Task를 포함한다.
- P0~P2 통합 테스트 실행 절차는 별도 `docs/P0_INTEGRATION_TEST_SCENARIO.md` 문서로 관리하고, 공통 테스트 원칙은 `docs/04_TEST_STRATEGY.md`를 따른다.

## P0-8 Damage·Projectile 현행화 (2026-07-27)

- **P0-8-4: 검증 대기** — `BattleProjectileNetworkState`, `BattleProjectileSpawner`, `BattleProjectileSpawnData`와 Fusion `NetworkObject`/`NetworkTransform` 기반 `BattleProjectile.prefab`를 추가했다. State Authority 전용 Spawn, canonical ProjectileSpec 검증, RuntimeProjectileId 중복 방지, Lifetime TickTimer를 적용했다.
- **P0-8-5: 검증 대기** — Projectile의 Trigger/Collision 충돌을 State Authority에서만 처리하고, 대상 `NetworkObject`와 `IDamageable`을 확인한 뒤 `DamagePayload`를 1회 적용한다. 동일 대상 중복 Hit, Pierce, DestroyOnHit, 소비/Despawn 정책을 유지한다.
- 자동 검증: Projectile 전용 EditMode 5/5, Unity EditMode 전체 298/298, Battle Scene validate issue 0, Missing Script 0, Broken Prefab 0, 신규 Console Error 0, Windows 개발 빌드 errors 0.
- 독립 리뷰: canonical Prefab과 State Authority 경계는 PASS. 실제 Fusion 2클라이언트 Spawn/충돌 및 lifetime·pierce 런타임 검증과 일부 세부 테스트는 후속 P1 보강으로 남아 있다.
- 현재 사용자 검증 대기: Host/Client 실제 Projectile Spawn, Monster 충돌 Damage 반영, 중복 Hit 방지, Pierce/DestroyOnHit, Lifetime 만료 Despawn.
- **P0-8-6 진행 현행화** — State Authority의 Monster 사망 경로에서 `BattleKillDeduplicator`를 사용하고, `(battleSessionId, runtimeMonsterId)` 중복 키와 `BattleKillAuditRecord`를 연결했다. `MonsterStat.LastDamageAttackerId`로 권위 DamagePayload의 공격자 정보를 보존한다. Support Kill 세부 이벤트와 실제 2클라이언트 장부 검증은 남아 있으므로 상태는 `부분 완료`다.
- 다음 구현 우선순위: **P0-6 Boss Timer/결과 전환**의 남은 부분을 마무리한 뒤 P0-4 관전·종료 상태와 P0-7 Mythic 선택 흐름을 진행한다. P0-8-4/5/6은 사용자 통합 검증 전까지 `완료`로 승격하지 않는다.

### P0-6 Boss Timer·결과 전환 구현 현행화 (2026-07-27)

- `BattleWaveStateAuthority`는 State Authority에서 Boss 제한시간을 Fusion `TickTimer`로 생성하고, 만료 시 `TryResolveBossTimeoutFromAuthority()`를 호출한다.
- Boss 처치/시간초과 이벤트는 `BossTimer`를 같은 권위 이벤트에서 즉시 초기화하여 원격 피어에 stale timer가 남지 않게 한다.
- 시간초과는 `MatchState.FAILED`로 전환하고, canonical Wave Catalog이 더 이상 다음 Wave를 제공하지 않으면 하드코딩 라운드가 아닌 Catalog 종료를 기준으로 `MatchState.CLEARED`로 전환한다.
- Boss 처치 후에는 `ValidateWaveStart`를 통과한 State Authority만 다음 Wave를 시작할 수 있다. 중복 처치/시간초과는 executor의 one-shot 상태 guard로 차단한다.
- Boss 처치/시간초과 public 진입점도 `HasWaveAuthority()`를 확인하여 비권위 피어의 로컬 호출을 거부한다. 오프라인 EditMode fixture는 NetworkObject가 없는 경우 기존 검증 경로를 유지한다.
- 자동 검증: P0-6 관련 `BattleWaveExecutorStateTests` 35/35, `BattleWaveStateAuthorityTests` 13/13, `BattleWaveExecutorBalanceTests` 19/19, Unity EditMode 전체 303/303 통과. Battle Scene validate issue 0, Missing Script 0, Broken Prefab 0.
- 독립 리뷰: P0 차단 없음, 조건부 PASS. 실제 live Fusion Runner에서 TickTimer 만료를 직접 재현하는 검증은 수동 통합 테스트로 남아 있다.
- 사용자 검증 대기: Boss Wave 진입 → Timer 만료 `FAILED`, Boss 처치 → 다음 Wave 승인, 최종 Catalog 종료 → `CLEARED`.

### P0-4-6 관전 카메라·UI 구현 현행화 (2026-07-27)

- `BattleSpectatorCameraController`를 Battle Scene의 `Main Camera`에 Unity MCP로 연결했다.
- 로컬 플레이어 상태가 `ELIMINATED` 또는 `SPECTATING`이면 상대 필드(`GridManager`/`EnemyGridParent`)를 관전 대상으로 삼고, 상태가 복귀되면 원래 카메라 Transform을 복원한다.
- Fusion Networked 속성은 `BattleWaveStateAuthority.IsSpawnedForAccess`가 true인 경우에만 읽도록 보호하여 Spawn 전 접근 예외를 차단한다.
- 자동 검증: 관전 전용 EditMode 2/2, Unity EditMode 전체 303/303, Battle Scene validate issue 0, Dirty=false.
- 독립 리뷰: 조건부 PASS. 실제 2클라이언트 탈락 전환/카메라 이동과 Overlay 입력 차단은 사용자 통합 검증으로 남아 있다.
- 현재 사용자 검증 대기: 한 클라이언트 ELIMINATED 전환 → 생존자 필드 관전 및 `SPECTATING` Overlay → 원격 입력 차단 → 재접속/상태 복귀 시 카메라 복원.

### P0-4-7 전체 탈락 FAILED 전환 현행화 (2026-07-27)

- `BattleWaveExecutor`는 두 개인 필드가 모두 탈락한 순간을 한 번만 보고하고 `MatchState.FAILED`로 권위 전환한다.
- 한 명만 탈락한 경우에는 `MatchState.RUNNING`을 유지하며, 탈락 필드의 신규 Spawn만 차단한다.
- `BattleWaveStateAuthority`는 권위 이벤트에서 Networked `MatchStateValue`와 양쪽 탈락 상태를 동기화한다.
- 자동 검증: `BothPlayerLimits_FailMatchOnce`, `BothPlayersEliminated_StillFailsMatchOnce` 포함 기존 Unity EditMode 전체 303/303 통과.
- 사용자 검증 대기: 두 클라이언트에서 양쪽 필드의 100번째 생존 Monster 조건을 재현하고 양쪽 UI에 `FAILED`가 동일하게 표시되는지 확인한다.

### P0-4-8 Catalog 완료 CLEARED 전환 현행화 (2026-07-27)

- `BattleWaveExecutor`는 다음 Wave를 canonical Wave Catalog에서 찾지 못한 시점에 Catalog 종료를 기록하고 `MatchState.CLEARED`로 전환한다.
- 종료 이벤트는 one-shot guard로 중복 보고를 막으며, 종료 후 다음 Wave 시작 요청은 거부한다.
- 하드코딩된 Wave 번호가 아니라 실제 활성 Catalog의 마지막 Wave 이후를 기준으로 판정한다.
- 자동 검증: `CatalogExhausted_IsReportedOnceAndFutureStartIsRejected` 포함 Balance/State 테스트 통과, Unity EditMode 전체 303/303 통과.
- 사용자 검증 대기: 마지막 Wave 완료 후 양쪽 클라이언트에 `CLEARED` 상태가 표시되고 추가 Wave가 생성되지 않는지 확인한다.

### P0-6-2 BOSS_SHARED NetworkTransform 연결 현행화 (2026-07-27)

- Boss Spawn은 State Authority의 `NetworkRunner.Spawn` 경로를 사용하고 `BattleMonsterRuntimeIdentity`에 `BOSS_SHARED` Lane과 공용 소유자(null)를 기록한다.
- 네트워크 Monster Prefab에 `NetworkObject`와 `NetworkTransform`이 모두 없으면 실시간 Spawn을 거부하도록 보호한다.
- `BattleMonsterMovement`는 State Authority에서만 공용 Lane 경로를 진행하고, 원격 피어는 NetworkTransform 결과를 수신한다.
- 자동 검증: Boss Shared Spawn/NetworkTransform 관련 테스트와 Unity EditMode 전체 303/303 통과.
- 독립 리뷰: 조건부 PASS. 실제 Fusion 2클라이언트에서 Boss 위치가 양쪽에 동일하게 복제되는 수동 검증이 남아 있다.
- 현재 사용자 검증 대기: BOSS_SHARED Boss 1마리 Spawn, 두 클라이언트 위치 동기화, 공용 Waypoint 순회 확인.

### P0-7 Legendary 후보·리롤 구현 현행화 (2026-07-27)

- `BattleWaveStateAuthority`가 Legendary Merge 후 canonical Mythic 후보 3종을 결정하고 Fusion Networked 상태에 저장한다.
- 무료/유료 리롤 횟수·비용·선택 타이머는 `mythic-choice-balance.json`에서 읽으며, 유료 리롤은 State Authority가 개인 인게임 Gold에서 차감한다.
- 선택 RPC와 리롤 RPC는 State Authority에서만 상태를 변경하고, 타이머 만료 시 첫 후보를 자동 선택한다.
- 선택 대기 중 Kidnap 버튼·로컬 드래그·Move/Merge/Injector 요청을 차단하고, 선택 완료 후 다시 허용한다.
- 자동 검증: `BattleWaveStateAuthorityTests` 14/14, Unity EditMode 전체 304/304, Battle Scene validate issue 0.
- 독립 리뷰: 조건부 PASS. 실제 Fusion 2클라이언트 후보 동기화, 리롤 Gold 차감, 타이머 만료, 선택 후 조작 복구 수동 검증이 남아 있다.
- 현재 사용자 검증 대기: Legendary 2개 Merge → 후보 3종 → 무료/유료 리롤 → 선택/타임아웃 → 선택 후 보드 조작 복구.

### P0-7 Mythic 후보와 봉인 DNA 정책 (2026-07-27 당시 기록)

아래는 당시 구현 기록이다. 현행 판정은 [마스터 정책](99_MASTER.md) 6~7절을 따른다. 하위 등급은 즉시 적용하고, 미해금 Mythic의 봉인 판정은 전역 isLocked가 아니라 플레이어별 입장 스냅샷을 사용한다.

- Legendary Merge의 Mythic 후보 풀은 현재 해금 여부와 무관하게 canonical Mythic 후보를 사용한다. 후보 확률의 공정성을 위해 미해금 Mythic도 후보로 제시할 수 있다.
- Mutation Injector는 미해금/잠금 Mythic에 직접 사용할 수 없다. State Authority가 canonical `AlienSpec.isLocked`를 현재 해금 프록시로 확인하고 요청을 거부한다.
- Legendary Merge에서 계승된 DNA가 잠금 Mythic에 도착하면 DNA 문자열은 보존하되 `SEALED` 상태로 저장한다. 잠금 상태에서는 스탯·공격·연출 효과를 활성화하지 않는다.
- 해금된 Mythic에 계승된 DNA는 `ACTIVE`, Mythic 이전의 DNA는 `PENDING`, 인젝터 자체는 `INJECTOR` 상태로 보존한다. 동일 DNA를 삭제하거나 재추첨하지 않는다.
- 사용자별 해금 스냅샷이 Battle Entry 계약에 포함되면 `isLocked` 프록시를 사용자별 해금 판정으로 교체한다. 해금 이후 SEALED DNA의 활성화 시점과 UI는 후속 P1 Mutation 작업에서 확정한다.
- 현재 P0 구현에는 사용자별 Mythic 해금 목록이 Fusion에 전달되지 않으므로 `isLocked=false`인 전역 공개 Mythic을 해당 플레이어가 실제로 미해금인 경우까지 판별할 수 없다. Battle Entry 해금 스냅샷 연결 전까지 이 제한을 수동 검증 항목으로 유지하며, 임의로 DNA를 폐기하거나 전역 잠금으로 오판하지 않는다.
