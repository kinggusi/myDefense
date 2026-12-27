# B54 · 전투 유닛의 발밑 등급 효과

2026-12-28 · Battle · `feature/battle-board-and-augment` · **검증 대기**

## 변경 범위

`71e1d6f` 이후 B49까지 반영한 작업 트리에서 B53의 빛 + 불티 시안을 적용했다. 이전 작업과의 비교 기준은 로컬 검증 폴더의 `B54Checks/before`에 있다.

- `BattleBoardInteractionPresentation.cs`에서 양쪽 진영의 등급과 발 위치를 읽는다. 드래그 중에는 미리보기 이동량만 반영한다. 빈칸과 인젝터에는 표시하지 않는다.
- `BattleGradeFootlights.cs`와 `GradeFootlight.shader`에서 두 진영의 최대 48칸을 메시 하나와 재질 하나로 그린다. 노말은 흰빛만, 에픽·유니크·레전더리·미스틱은 각각 보라·금색·초록·분홍빛과 1~4쌍의 불티를 사용한다. 전용 셰이더를 쓸 수 없는 환경에서는 경고를 남기고 기존 발밑 표시를 사용한다.
- 선택과 합성 가능 표시, DNA 아이콘, 원화, 판정, 전투 규칙, 네트워크 및 User/System 코드는 유지했다.
- Unity MCP는 이 작업 세션에서 호출할 수 없었다. 씬과 프리팹 변경 없이 격리한 Unity 에디터에서 새 리소스를 임포트했다.

## 자동 검증과 검토

검증 폴더는 `_localbuild/P2Validation/B18-Augment/`다. Unity 6000.3.4f1, Windows D3D11을 사용했다.

- `B54First`에서 기존 선택 조명 테스트가 첫 번째 렌더러를 선택해 실패했다. 조명 이름으로 대상을 구분하도록 고치고 48칸의 색·수량·재사용·해제 검사를 추가했다.
- `B54Regression/tests.xml` 선별 296건 모두 통과. `BattleBoardInteractionPresentationTests`와 `BattleBalanceShowroomPlayTests`에서 양쪽 보드, 인젝터 제외, 드래그 취소, 합성 직후 등급 변경, 판매 후 제거, 표시 비활성화를 확인했다.
- `B54Checks/Live01`에서 캡처 도구가 선택 상태 갱신 전에 상세창을 검사했다. 도구의 갱신 순서를 바로잡고 `Live02.xml`에서 2건 모두 통과했다. `Assets/Scenes/Tests/Battle/BattleBalanceShowroom.unity`에서 전투 표시를 켜고 34기와 48기를 렌더링했다. `B54-Footlights.mp4`는 20fps 50프레임이고 `Merge.jpg`, `crowd.jpg`는 선택과 밀집 배치 캡처다.
- `B54Windows01/Client.exe` 전투 전용 Windows 개발 빌드 성공. `Assets/Scenes/Battle.unity`만 포함했다. 작업 트리와 빌드 프로젝트의 변경 파일 7개가 일치했고 새 셰이더 컴파일 및 포함을 확인했다. 관련 로그에 누락 스크립트·참조 오류는 없었다. 변경하지 않은 `OrbitalDeck.shader` 75행의 초기화 경고와 Unity 라이선스 토큰 갱신 경고가 남았다.
- 독립 읽기 전용 검토 PASS. 필수 수정 사항 없음. PM 판정은 구현·자동 검증 통과, 실기 검증 대기다.

## 실기 확인

두 PC에서 같은 빌드로 협동 전투에 접속하고 각자 역할을 바꿔 확인한다. 휴대폰에서는 여러 등급을 인접하게 배치한 뒤 양쪽 48칸을 채운 상태에서 가독성과 프레임 유지 여부를 살핀다.

| 담당 | 확인 항목 | 결과 |
|---|---|---|
| jjangash | 선택·합성·판매·인젝터 조작과 상태 표시, 빈칸에 남은 효과가 없는지 확인 | 대기 |
| kinggusi | 양쪽 시점의 등급색과 발 위치, 드래그·복귀, 밀집 시 시인성 및 성능 확인 | 대기 |
