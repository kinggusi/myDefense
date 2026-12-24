# B19 · 전투 유닛 크기와 입체감, 미스틱 증강 화면

2026-12-24 · `feature/battle-roster-directions` · Battle · P0-7 연계 · **직접 검증 대기**

## 화면 변경

- B안 원화와 40종의 ID를 유지했다. 일반 시트를 사용하는 36종의 기준 높이는 1.075에서 1.175로, 실루엣이 좁은 크로니·버블리·스파키·리프리·프로스는 1.235로 조정했다. 각각 약 9.3%, 14.9% 확대했다.
- 위 칸을 침범하던 전용 포즈 4종은 디아드·메카론 1.20, 퍼펫티어 2종의 본체 1.11로 맞췄다. 인형은 몸 앞쪽에 두고, 쉬고 있는 자리에서 공격을 시작하게 했다. 별도 등록된 인형의 발사 기준은 유지했다.
- 원화에 맞춰 머리·장갑·날개·포대 등을 서로 다른 곡면으로 표현했다. 디아드는 두 얼굴이 독립적으로 빛을 받는다. 메시는 방향과 동작별로 캐시한다. 25도 기울기에서 얼굴이 눌리는 현상을 줄이고 상단광, 푸른 반사광, 접지 그림자를 조정했다. 거대화는 몸통 중심으로 부피가 늘도록 가장자리 확대를 제한했다.
- 등급 배지를 타일 왼쪽 위로 옮겨 조종 인형과 변이 효과를 가리지 않게 했다. 작은 화면에서는 장식 일부와 겹칠 수 있다. 인젝터 표시는 아래에 유지했다. 실험실 자동 모드는 전투와 같은 크기와 각도로 표시한다. 직접 외형을 지정해 비교하는 모드와 별도 등록 외형의 정면 보정은 유지했다.
- 증강 제목과 숫자, 안내문, 후보 이름과 대표 공격, 선택, 리롤과 잔액에 `WakjeoDisplay`를 적용했다. 기본 27자의 모양과 간격을 유지하고 전용 폰트를 총 190자로 확장했다. 금액은 기기 언어와 관계없이 쉼표로 구분한다. 메인 화면의 `MidnightSurfaceMesh`로 카드·바깥 프레임·선택 및 리롤 버튼을 그린다.
- 필드의 카메라 배율, 논리 위치, 피격 판정, 공격 공식, 변이 능력치, 해금과 후보 추첨, 리롤 비용, 서버와 공용 계약은 유지했다. 씬과 프리팹을 편집하지 않았다.

## 변경 위치

- `Client/Assets/Scripts/Battle/Presentation`의 `BattleRosterArt.cs`, `BattleSpriteArt.cs`, `BattleUnitArtView.cs`, `BattleUnitArtShot.cs`, `BattleUnitRelief.shader`, `BattleBoardInteractionPresentation.cs`
- 같은 폴더의 `BattleHudPresentation.cs`, `BattleHudGraphic.cs`, `BattleHudMeter.cs`, `BattleAugmentPlate.cs`, `FusionBattleUiController.cs`
- `Client/Assets/Scripts/Battle/Showroom/BattleBalanceShowroom.cs`의 화면 보정 경로
- `Client/Assets/Resources/Battle/Presentation/WakjeoDisplay.ttf`와 `scripts/battle-font`의 재생성 소스 2개
- `Client/Assets/Editor/Tests`의 `BattleRosterPresentationTests.cs`, `BattleBoardInteractionPresentationTests.cs`, `BattleHudPresentationTests.cs`, `BattleBalanceShowroomPlayTests.cs`

새 증강 문구에 없는 글자가 필요한 경우 `scripts/battle-font/build_font.py`의 `HUD_COPY`를 갱신한다. Node.js와 Python, fonttools 4.69.1, skia-pathops 0.9.2로 빌더를 실행하고 출력된 폰트의 글자 모양을 확인한 뒤 위 TTF를 교체한다. 범용 한글 폰트로 사용하지 않는다.

## 검증 근거

Unity 6000.3.4f1 사본에서 검사했다. 이 세션에서는 Unity MCP를 호출할 수 없었다. 검증 로그와 실행 파일은 로컬 `_localbuild/P2Validation/B18-Augment` 아래에 있다.

- B19Design05에서 152/152 통과했다. 이전 검사의 등록 인형 발사점 오류와 수동 미리보기 중심 오차를 수정하고 기존 기대값까지 재검증했다. 독립 읽기 전용 검토를 통과했다.
- B19Final에서 241/241 통과했다. 기존 전투·증강 회귀 검사, 보드 이동·합성, 인젝터, 모바일 화면 배치, 폰트 글리프 및 프랑스어 환경의 금액 표시, 검증 사본 전용 캡처 2건을 포함한다. QA 사본과 작업 트리에서 이번에 수정한 Unity 입력 파일 17개의 해시가 일치했다.
- B19Build에서 `Battle.unity` Windows 개발 빌드가 성공했다. 폰트와 셰이더의 포함을 확인했다. 빌드 로그에 C#·셰이더 오류, MissingReferenceException, 스크립트 누락이 없다.
- 로컬 Fusion 단일 실행기에서 두 보드에 20종씩 배치했다. 실제 합성 후 카드 선택, 무료·유료 리롤, 변이 계승, 시간 만료 후 자동 선택을 확인했다. 12종 초상 비교용으로는 표시 후보만 고정한 캡처도 별도로 만들었다. 320×640, 390×844, 780×1688, 844×390에서 배치와 긴 이름을 확인했다.
- `디자인 시안/전투 B19 입체감과 증강/비교.html`의 ‘유닛 크기’는 수정 전후 동일 확대율이며, ‘전투 카메라’는 해왕성 맵의 실제 카메라 배율과 등급 표시를 사용한다. 실험실에서 촬영한 자료여서 화면 가장자리와 플레이어 이름은 실제 매치와 다를 수 있다.

## 직접 확인할 항목

두 클라이언트 온라인 동기화와 실제 휴대폰 검증은 이 결과에 포함되지 않는다. jjangash와 kinggusi가 각각 아래 항목을 확인하기 전까지 검증 대기를 유지한다.

- [ ] 좁은 화면에서 좌우 타일 경계, 인형 3기, DNA, 선택 및 합성 표시가 구분되는지 확인
- [ ] 공격과 방향 전환, 드래그 후 발·그림자·발사 위치가 자연스럽게 이어지는지 확인
- [ ] 증강 카드의 이름·금액과 리롤 소진 표시, 선택·시간 만료 후 양쪽 보드 상태 확인
