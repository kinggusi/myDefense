# P2-6-1-SHOP-UI · 상점 표시 검증

2026-12-25 · User/System · feature/user-lobby-main-fidelity. 메인 적용 직후 로컬 사본 기준. 기준 시안은 Wakjeo-Lobby/home.png 가운데 512×1024.

- 변경: ShopCatalogMidnightView, ShopCatalogView, MidnightLobbyPresentation, LobbyNeonGraphic, MidnightSurfaceMesh, MidnightArtworkImporter, LobbyMidnightUiTests 및 Unity가 생성한 gacha-prism-cutout-v5.png.meta의 필터·밉맵 설정. 기존 GUID·원화·결제·서버 정책 유지.
- Unity 6000.3.4f1, MCP 연결 불가. 격리 사본의 SampleScene과 로컬 메모리 DB에서 신규 게스트 사용. 실제 씬·프리팹 및 Build Settings 변경 없음. 테스트 씬을 추가하지 않아 Hub 신규 등록 없음.
- 1차: 479/480. 구매 가격 줄바꿈, 상품명과 아이콘 영역 중첩, 등급 테두리 누락으로 반려. 2차 캡처에서 보급 가격 글자 잘림도 발견. 크기·배치·세로 잘림 처리 수정, 글자 정점과 줄 수 검사 추가.
- 최종: 원본과 QA의 8개 변경 파일 일치. 컴파일 및 선택 EditMode 483/483 통과. 독립 재검토 PASS. 활성 씬 Missing Script 0, 앱 Missing Reference 예외 없음. 기존 UnityEditor.Search 인덱싱 예외 1건은 별도.
- 512×1024 뽑기 버튼 세로 범위 551–621 → 503–580, 첫 보급 가격 848–878 → 814–849. 시안과 달리 할인은 서버 잔여 N회, 구매 확인창에 정상가 병기. 광고 미연동은 준비 중. 실제 유닛·계정 데이터 표시. 결정 받침과 배경 질감은 원본과 차이 있음.
- 360×640, 390×844, 512×1024, 540×1170, 768×1024 캡처. 1회 300·10회 2,700(정상 3,000)·골드 10,000의 가격 500 확인 후 취소. 스크롤 끝과 탭 복귀 확인. 할인 소진, 광고 가능·소진, 구매 완료·럭키는 모의 데이터. 실제 결제·광고 미실시.
- 로컬 근거: `.local/LobbyMainQA/`의 shopBefore, shop3/compare.png, shop3.log 및 shopFinalTests.xml. 캡처 후 미사용 배지 함수 제거 및 검사 갱신 후 최종 테스트 재실행.

## 2026-12-25 · 글꼴·색·아이콘 추가 대조

- 직전 shop3 화면을 기준으로 ShopCatalogMidnightView, MidnightIconAtlas, MidnightShopIconAtlas, MidnightArtworkImporter, LobbyMidnightUiTests 및 Unity가 갱신한 상점·공용 아이콘 2개 가져오기 설정을 변경했다. 가격·광고·보상 데이터 변경 없음. 공용 재화 아이콘 필터는 다른 탭에도 적용된다.
- 본문·상품명·수량은 밝은 흰색과 고해상도 글자 렌더링, 뽑기 가격은 Black Han Sans 기울임꼴로 표시한다. 첫 비교에서 가격이 납작하고 아이콘 내부가 흐려 세로 비율과 축소 선명도를 재조정했다. 512×1024 표본에서 1회·10회 가격 글자 높이(시안 → Unity)는 27→28, 29→28px. 실제 글꼴은 시안보다 조금 더 굵고 코인 문양과 조각 모양은 기존 원화다.
- MCP 연결 불가. 격리된 Unity 6000.3.4f1 SampleScene·임시 메모리 서버 사용. `.local/LobbyMainQA/` 아래 typeBefore(직전 파일), shopType2/compare.png(직전·시안·수정), shopType2.log, shopType2Tests.xml. 대상 7개 파일 일치, 컴파일 및 선택 EditMode 483/483 통과, 독립 리뷰 PASS. 누락 스크립트 0건, 기존 UnityEditor.Search 시작 예외 별도.
- 5개 화면비와 탭 복귀·스크롤 확인. 768×1024에서는 이전처럼 보급 가격까지 스크롤 필요. 1회·10회·골드 확인창에서 300·2,700·500 다이아 확인 후 취소. 실제 결제·광고 및 실기기 검증 미실시.

## 2026-12-25 · 글자 굵기 및 상점 금화 재조정 (최신)

- 뽑기 가격은 제목용 서체 대신 기존 기울임 가격 서체로, 설명·상품명·수량·광고는 일반 굵기로 조정. 상점 골드 보급만 전용 투명 그림 `shop-gold-stack-v1.png` 사용. 상단 단일 코인과 강화·보상용 코인은 유지. 약간 더 따뜻한 금색이며 상품명은 시안보다 가늘다.
- ShopCatalogMidnightView, MidnightShopIconAtlas, MidnightArtworkImporter, LobbyMidnightUiTests와 신규 PNG 및 Unity 생성 메타까지 6개 파일이 QA와 일치. MCP 연결 불가로 같은 격리 사본 및 임시 게스트 사용. `.local/LobbyMainQA/`의 goldBefore, gold1/compare.png, gold1.log, gold1Tests.xml 기준 컴파일 성공, 선택 484/484 통과, 독립 재검토 PASS.
- 다섯 화면비, 스크롤, 재진입 및 300·2,700·500 다이아 확인창 취소 검증. 누락 스크립트 0, 기존 에디터 검색 인덱싱 예외 별도. 실제 결제·광고 및 실기기 수동 인수 미실시.

## 사람 검증

SampleScene → 상점 → 1회·10회와 보급 확인창 → 취소 → 목록 끝까지 터치 스크롤 → 메인 복귀. 노치·하단 안전 영역, 가격과 통화 가독성, 실제 광고 연결 시 버튼 상태를 확인한다.

- jjangash: 미실시
- kinggusi: 미실시
- PM: 주요 배치·시각 및 자동 검증 PASS, 실기기 인수 전 검증 대기.
