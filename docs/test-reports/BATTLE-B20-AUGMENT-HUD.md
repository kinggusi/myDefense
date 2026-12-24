# B20 · 미스틱 증강 선택창

2026-12-24 · Battle · `feature/battle-roster-directions` · **직접 검증 대기**

## 화면과 입력

- 증강 제목과 후보 세 칸에 상단 웨이브·유저 패널의 남색 바탕, 잘린 모서리, 청록색 조명을 적용했다. 남은 시간은 20칸의 사선 눈금으로 표시한다. 작은 화면의 안내문은 “시간 종료 시 1번 후보 자동 선택”으로 줄였다.
- 선택과 리롤에 기존 `KidnapReady`와 `KidnapIdle`의 중앙 버튼만 표시한다. 납치 버튼의 상태와 무관하게 각 동작의 가능 여부에 맞춰 배경과 글자색을 바꾼다. 리롤이 소진돼도 선택은 가능하다. 카드 전체가 기존 터치 영역이다.
- 기존 `WakjeoDisplay`와 B안 원화를 유지했다. 후보 추첨, 보유 목록, 비용, 시간 제한, RPC, 서버, 씬과 프리팹은 변경하지 않았다.

## 변경 파일

- `Client/Assets/Scripts/Battle/Presentation/`의 `BattleHudPresentation.cs`, `BattleHudGraphic.cs`, `BattleAugmentPlate.cs`, `BattleHudMeter.cs`
- `Client/Assets/Editor/Tests/BattleHudPresentationTests.cs`

## 검증 기록

Unity MCP를 사용할 수 없어 별도 사본에서 Unity 6000.3.4f1 배치 모드로 검사했다. 아래 경로는 작업 PC의 `_localbuild/P2Validation/B18-Augment/` 기준이다.

- `B20Final/tests.xml` 229/229 통과. 저장소 검사 228건과 검증 사본 전용 로컬 Fusion 검사 1건을 포함한다. 무료 리롤, 유료 리롤로 300 G에서 200 G 차감, 두 번째 후보 선택과 비만 변이 계승, 다음 합성에서 시간 종료 후 첫 후보 자동 선택을 확인했다. 전용 검사는 `B20Final/CaptureFixtures/`에 보관했다.
- `B20HeldPress/tests.xml` HUD 58/58 재통과. 무료 리롤을 누른 채 유료로 바뀐 경우 이전 입력을 무효화하고 다음 탭을 허용하는지 검사를 보강했다. 이 항목은 UI 입력 처리까지 검사한다.
- `B20Build/Client.exe` Windows 개발 빌드 성공. 독립 검토 통과. 320×640, 390×844, 780×1688, 844×390의 글자와 카드, 리롤 소진 화면을 확인했다. 원화 12종 비교용 후보와 요청 처리 중 화면은 표시 상태를 고정했다.
- 로컬 비교 자료는 `디자인 시안/전투 B20 증강 HUD/증강 화면 비교.html`에 있다.

## 남은 직접 검증

- jjangash와 kinggusi가 두 클라이언트에서 합성한 쪽에만 후보가 표시되는지, 선택과 시간 종료 후 결과가 일치하는지 확인한다.
- 휴대폰에서 긴 이름, 골드와 리롤 문구, 카드 전체 터치, 리롤 직후 재입력과 전투 복귀를 확인한다.
