# P0-5-7 / P0-7-6 · 신화 승급 직후 DNA 계승 (2026-12-22)

상태: **부분 완료**. 기준 커밋 `98203e7`에 자동 검사만 추가했다. 전투 규칙·네트워크 계약·씬·프리팹은 변경하지 않았다.

## 재현 및 결과

Unity Test Runner의 EditMode에서 `BattleBalanceShowroomPlayTests.MythicChoiceKeepsInjectedDnaInReconnectAndFirstBasicHit`을 실행한다. 전용 씬 `Assets/Scenes/Tests/Battle/BattleBalanceShowroom.unity`에서 Play로 전환해 Fusion 단독 세션을 사용한다. 선정 검사 76/76 통과(실패·건너뜀 0, 로컬 `dna.xml`), 독립 리뷰 PASS.

1. P1의 레전더리 ID 1 두 기 중 합성으로 소모될 유닛에만 TOXIC 인젝터를 사용했다. 인젝터는 소모되고 골드는 그대로였다.
2. 합성 후 선택 대기와 선택 직후에 각각 권위 상태에서 복구 스냅샷을 생성했다. 이번 실행에서는 후보 36·37·38 중 두 번째인 37을 선택했다. 결과 칸의 활성 DNA는 두 시점 모두 TOXIC이며 보류 DNA·리롤 횟수·추가 비용은 없었다. 선택 후 후보 목록은 비었다.
3. 스탯을 수동으로 다시 적용하지 않고 신화의 첫 기본 공격을 추적했다. 첫 발 이후 추가 발사를 막은 상태에서 같은 투사체의 권위 명중과 독 피해를 확인했다. 특수기 검증은 포함하지 않는다.

## 인수 대기

복구용 스냅샷 내용만 검사했으며 실제 연결 종료·재접속은 검증하지 않았다. jjangash와 kinggusi는 각각 두 클라이언트에서 선택 대기 중과 선택 후 재접속을 재현하고, 양쪽의 후보·유닛·DNA·골드와 복귀 후 공격을 대조해 기록해야 한다.
