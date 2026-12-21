# 알파 전투 통합 및 재접속 검증 · 2026-12-19

상태: 개발용 구현·자동 검증, 사람 인수 대기. 1차 알파 루프 검증의 후속 기록.

최종 결과: Unity EditMode 1,418/1,418, Windows x64 개발·일반 빌드 성공. Gradle test 619/619, balanceToolTest 84/84 (실패·건너뜀 0). 독립 검토에서 발견한 호스트 승인 경합, 명시적 포기 우회, 미확정 지급 처리 및 일반 빌드 외형 문제 수정.

## 통합

- feature/user-alpha-loop에 기존 작업 5b0725f를 보존하고 origin/dev d73b49f를 병합한 커밋 eace8ac. 충돌 14개 해소. 커스텀 등록 외형과 정식 전투 29~32번 기본 외형, 특수기 투사체 정보, 전 등급 DNA 즉시 적용 및 교체 시 기존 리롤 횟수 보존을 함께 반영.
- 개인 Photon/Unity 설정, 샘플 패키지 메타 삭제, 캡처와 로컬 백업은 제외. 공유 dev 자체는 수정하지 않았다.
- Unity MCP: E:/study/MyDefenseGame/Client, 편집 모드·비저장 변경 없는 상태 점검. 씬/프리팹 직접 편집 없음.

## 규칙과 경계

- 개발용 일반 2인 알파에서 일반 웨이브 스폰 완료 후 잔존 적이 있으며 양쪽에 전투 유닛이 하나도 없을 때만 120초 카운트. 인젝터만 있는 경우도 포함. 마지막 30초 안내, 소환 시 해제. Daily·보스·쇼룸에 적용하지 않는다. 유닛은 있으나 공격 범위 밖인 경우에는 자동 패배시키지 않는다.
- 로그인 시 본인 활성 티켓 확인. 기존 호스트가 살아 있으면 참가자는 재접속으로 보드·사용 골드를 이어받고 추가 하트를 소모하지 않는다. 명시적 포기는 확인 후 서버가 재입장 및 보상 자격을 차단한다. 임시 연결 종료는 명시적 포기로 처리하지 않는다.
- 호스트가 10초 간격으로 서버에 생존 신호를 보낸다. 마지막 신호 이후 120초 경과 시 다음 서버 조회/명령에서 양쪽 예약 만료. 등록 중 /leave는 양쪽 409. 서버가 이미 정산한 경우 기존 기록 우선. 단순 연결 소실에 하트 자동 환불 없음. 호스트 권한 이전·서버 재시작 후 복구·운영 매칭은 미지원.
- 게스트 신규 프로필로 같은 PC에서 Photon Windows 2클라이언트와 격리된 H2 dev 서버 사용. 버튼 이벤트 직접 호출이며 사용자 포인터 입력과 구분.
  - 무소환: 양쪽 30초 경고 → 강제 패배 도구 없이 1웨이브 자동 종료 → 정산 최초 승인 한 번 → 양쪽 영수증 및 로비 복귀.
  - 재접속: 1웨이브 참가자가 27번 소환, 사용 골드 50 후 프로세스 정상 종료. 같은 프로필로 다시 시작해 재접속 버튼 → 2웨이브 기존 첫 칸 27번·사용 골드 50 유지 → 둘째 칸 24번 소환 → 개발용 부분 패배 트리거 → 양쪽 승인 결과창. 실제 OS 강제 종료, 실기기 전환 및 호스트 이탈은 이 실행에서 재현하지 않았다.
  - 서버 통합 테스트에서 게스트 갱신·재등록 후 하트 99, 시간 이동으로 호스트 만료 및 재매칭, 명시적 포기 후 보상·해금·기록 제외, 중복 정산 및 이전 티켓 재사용을 검사한다.

## 재현

[기존 문서](ALPHA-LOOP-2026-12-19.md)의 격리 개발 환경과 추가 빌드 심볼을 사용한다. 무소환은 두 창 모두 -alphaLoopSmoke만 지정한다. 재접속은 호스트를 먼저 -alphaLoopSmoke -alphaPartialDefeat로 시작하고 매칭 대기 후 별도 프로필로 -alphaLoopSmoke -alphaDrop을 실행한다. 참가자 종료 후 같은 프로필로 -alphaLoopSmoke -alphaResume -alphaPartialDefeat을 실행한다. [AlphaSmoke] slot2의 두 값, 호스트의 두 번째 배치·개발용 종료 로그, 양쪽의 PASS를 함께 대조한다.

## 후속 변경 파일

- Client/Assets/Editor/Tests/BattleRunnerLifecycleTests.cs
- Client/Assets/Editor/Tests/LobbyBattleFlowTests.cs
- Client/Assets/Scripts/Battle/Runtime/AlphaBattleOverlay.cs
- Client/Assets/Scripts/Battle/Runtime/AlphaBattleSession.cs
- Client/Assets/Scripts/Battle/Runtime/BattleAutoSessionStarter.cs
- Client/Assets/Scripts/Battle/Runtime/BattlePlayerIdentity.cs
- Client/Assets/Scripts/Battle/Runtime/BattlePlayerIdentityCallbacks.cs
- Client/Assets/Scripts/Battle/Wave/BattleWaveExecutor.cs
- Client/Assets/Scripts/Battle/Wave/BattleWaveStateAuthority.cs
- Client/Assets/Scripts/FeatureTesting/AlphaLoopSmoke.cs
- Client/Assets/Scripts/Ui/Lobby/LobbyBattleFlow.cs
- Client/Assets/Scripts/Ui/Lobby/LobbyBattleView.cs
- server/src/main/java/com/denfense/server/controller/AlphaMatchController.java
- server/src/main/java/com/denfense/server/dto/battle/AlphaMatchDtos.java
- server/src/main/java/com/denfense/server/service/AlphaMatchService.java
- server/src/main/java/com/denfense/server/service/BattleSettlementService.java
- server/src/main/java/com/denfense/server/service/BattleSettlementWriter.java
- server/src/test/java/com/denfense/server/service/AlphaMatchIntegrationTest.java
