# 개발용 2인 전투 루프 · 2026-12-19

> 이 문서는 최초 구현 시점의 기록이다. 이후 dev 통합, 무소환 종료, 참가자 재접속 및 최신 테스트 절차는 [후속 검증](ALPHA-RECOVERY-2026-12-19.md)을 따른다.

상태: **부분 완료**. 로컬 Windows 개발 빌드 기준. 운영 인증·매칭 승인이나 사람 인수 완료를 의미하지 않는다.

## 요청별 구현

1. feature/user-alpha-loop (시작 0ab3e35). 기존 수정본을 유지하고 .local/alpha-base-0ab3e35-1219에 tracked.patch와 extra.tar로 로컬 백업. 캡처 폴더는 원위치 유지. 백업에는 로컬 설정이 포함되어 외부 공유 금지. 확인한 origin/dev d73b49f와 기존 변경의 공통 경로가 21개라 전체 병합하지 않았다. BattleRunnerLifecycle 및 해당 테스트의 비중복 변경만 선반영. 이 브랜치만 체크아웃해서 현재 미커밋 상태를 재현할 수 없다.
2. EditorBuildSettings에 SampleScene → Battle 순으로 등록. 테스트 씬 제외. BattleAutoSessionStarter, BattleSceneSessionAdapter, BattleRunnerLifecycle, BattlePlayerIdentity, AlphaBattleSession/Overlay, BattleWaveStateAuthority·Executor, FusionKidnapBoardView, BattleSettlementCoordinator로 티켓 전달·준비·스냅샷·정산·복귀 연결.
3. MidnightLobbyPresentation과 LobbyBattleFlow/View: 좌우 행성 선택, 미해금 차단, 본인 최고 기록과 웨이브 상한. PlanetProgressionService/DTO 및 BattlePlayerSettlementRepository에서 완료 기록 반영. 로비 배경은 기존 해왕성 관측소 이미지 공용.
4. AlphaMatchController/Service/Dtos: JWT 본인 계정, 같은 행성 자동 대기·6자리 친구 방·취소·양측 준비·호스트 전투 수치 및 정산 제출. 양쪽 준비 완료 시 하트 사용. 기존 직접 등록·환불·정산 경로에서 알파 세션 우회 차단. 루프백 local/dev 메모리 대기열로 운영·LAN 매칭 아님.
5. BattleReceiptService 및 BattleSettlementController/DTO·저장소: 본인 승인 원장만 표시하고 재화와 행성 기록 재조회. 정산 요청 무한 대기 방지(40초), 미확정 재확인·재시도, 이전 매칭 해제 재시도. 계정·서버 전환 시 대기 화면 정리. 앱 종료 후 미해제 예약 자동 복구는 별도.

## 확인 결과

- 서버 Gradle test 612/612, balanceToolTest 84/84. AlphaMatchIntegrationTest의 80웨이브 승리 요청으로 두 사용자 원장 각 10건·골드 25,250·다음 행성 해금·중복 정산 방지 확인. 실제 80웨이브 플레이와 구분.
- Unity EditMode 1,299/1,299. 빌드 대상 두 씬 스크립트 누락 0 (228/91 오브젝트). Windows 64비트 Development Build 성공. 이후 변경한 AlphaLoopSmoke는 에디터 제외, 최종 플레이어 재빌드·실행 확인.
- 격리 H2 dev 서버에서 게스트 2명 HTTP 친구 방 생성·참가·취소 → 상대 CANCELLED. 서버는 검증 후 종료했다.
- 실제 동일 PC의 두 Windows 플레이어, 서로 다른 임시 게스트, Photon Host/Client. 최초 무소환 실행은 일반 웨이브의 잔여 몬스터 때문에 175초 제한으로 종료. 이후 자동 1회(540×960), 친구 코드 3회(540×1080) 양쪽 전투·복귀 확인. 버튼 이벤트 직접 호출로 물리 터치와 구분.
- 양쪽 Kidnap 각 5회, 1웨이브 실제 완료, 2웨이브에서 처치와 잔존 개체 확인 후 기존 개발용 부분 패배 기능 호출. 서버 ACCEPTED, 양쪽 본인 결과 표시, 마지막 실행 하트 100 → 99 / 최고 기록 0 → 1(80 중) / 골드·왹져 DNA·다이아 각 +0. 자연 승패 아님.
- 숨긴 창의 원본 캡처는 검게 출력되어 마지막 실행에서 활성 로비 Canvas를 별도 카메라로 렌더링한 후 원상 복구. 로컬 Client/_localbuild/AlphaLoop1219b/{host,guest}-{main,next,invite,result,returned}.png. 실제 기기·실사용자 검증과 구분.

## 재현 및 인수

일반 개발 플레이: dev 또는 local 서버를 루프백에 실행하고 같은 Photon 설정을 사용하는 Windows 개발 빌드 2개에 각각 다른 MYDEFENSE_AUTH_PROFILE을 지정한다. SampleScene 로그인 → 같은 행성 선택 → 전투 시작 또는 친구와 플레이에서 코드 생성·참가 → 전투 종료 후 결과 확인. 사용 중인 실계정은 검증용으로 사용하지 않는다.

자동 검증 전용: 별도 격리 서버, MYDEFENSE_ENV=dev, MYDEFENSE_API_BASE_URL=http://127.0.0.1:18379/api, 서로 다른 alpha-smoke- 접두 프로필. 추가 빌드 심볼 MYDEFENSE_ALPHA_SMOKE와 인자 -alphaLoopSmoke -alphaPartialDefeat 모두 사용. 자동 매칭은 MYDEFENSE_SMOKE_INVITE 미설정. 친구 초대는 첫 창 CREATE, 해당 실행이 남긴 smoke-invite.txt의 새 숫자 6자리를 둘째 창의 같은 환경변수에 지정한다. 별도 로컬 테스트 디렉터리에서만 실행. 운영 빌드에 포함하지 않는다.

잔여: 최신 dev와 겹치는 전투·쇼룸·서버 수정 통합 후 재검증, 무소환/강제 종료 복구 정책, 실제 승리·자연 패배 및 보상 재로그인, 기기별 UI·물리 입력·두 명 사람 인수. 운영 매칭과 Photon 계정 검증은 P1-5-7 별도.

### 통합 시 우선 대조할 경로

- Client/Assets/Editor/Tests/BattleShowroomConceptTests.cs
- Client/Assets/Editor/Tests/BattleWaveStateAuthorityTests.cs
- Client/Assets/Scripts/Battle/Combat/BattleProjectileNetworkState.cs
- Client/Assets/Scripts/Battle/Monsters/BattleMonsterNetworkState.cs
- Client/Assets/Scripts/Battle/Presentation/BattleDevelopmentArtOverride.cs
- Client/Assets/Scripts/Battle/Presentation/FusionBattleUiController.cs
- Client/Assets/Scripts/Battle/Presentation/FusionKidnapBoardView.cs
- Client/Assets/Scripts/Battle/Presentation/UnitPresentationProfile.cs
- Client/Assets/Scripts/Battle/Showroom/BattleShowroomCombat.cs
- Client/Assets/Scripts/Battle/Showroom/DevelopmentBalanceLab.cs
- Client/Assets/Scripts/Battle/Wave/BattleMergeResultResolver.cs
- Client/Assets/Scripts/Battle/Wave/BattleWaveExecutor.cs
- Client/Assets/Scripts/Battle/Wave/BattleWaveStateAuthority.cs
- Client/Assets/Scripts/Units/UnitAttack.cs
- docs/98_IMPLEMENTATION_TASKS.md
- docs/BALANCE_LAB_GUIDE.md
- server/src/main/java/com/denfense/server/game/object/InGameAlien.java
- server/src/main/java/com/denfense/server/game/session/GameSession.java
- server/src/main/java/com/denfense/server/service/impl/InGameServiceImpl.java
- server/src/test/java/com/denfense/server/GameSessionTest.java
- server/src/test/java/com/denfense/server/InGameServiceTest.java
