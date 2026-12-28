# USER-EDITOR-STAGING · Unity Editor 서버 선택

대상: `feature/user-editor-staging` 작업 트리. User/System 담당. Windows Unity Editor와 Android 스테이징 106의 협동 매칭을 확인한다. APK 재빌드, 서버 설정 변경, 기존 계정 삭제는 필요하지 않다.

## 설정과 사용

1. PC의 `Client/UserSettings/MyDefenseStaging.local.json`에 관리자가 확인한 스테이징 API 주소와 Android 빌드가 사용한 Photon Fusion App ID를 넣는다. Git 추적 제외 파일이다. 아래는 형식 예시로 실제 연결에 사용할 수 없다. 비밀번호·JWT·게스트 비밀값은 넣지 않는다.

   ```json
   {
     "apiBaseUrl": "https://staging.example.test/api",
     "photonAppId": "01234567-89ab-cdef-0123-456789abcdef"
   }
   ```

2. Unity에서 Play를 중지한 뒤 **Tools → MyDefense → Server → Staging**을 선택한다. 설정이 잘못되면 오류 안내가 나오고 기존 선택이 유지된다. 주소와 App ID는 선택 시점에 고정되므로 파일을 바꿨다면 다시 선택한다.
3. `Assets/Scenes/SampleScene.unity`를 Play하고 게스트로 시작한다. 휴대폰과 다른 PC 게스트의 승인 번호만 관리자에게 전달한다. 승인 후 같은 게스트로 다시 시도한다. 기존 개발 계정 선택과 레거시 로비는 Staging에서 적용되지 않는다. PC 계정은 기존 Windows DPAPI 저장소에서 서버별로 분리된다.
4. 휴대폰과 같은 행성을 선택해 친구 초대 또는 자동 매칭을 시도한다. 양쪽이 준비되면 각 계정에서 하트 1개를 사용한다. 같은 Photon 앱이라도 두 기기의 자동 선택 리전이나 버전이 다르면 방에 들어가지 못할 수 있다.
5. Play 종료 후 **Tools → MyDefense → Server → Local**을 선택하면 원래 설정(환경 변수·명령줄·씬 기본값과 개발 계정 선택 포함)으로 복귀한다. Editor를 닫으면 선택이 초기화된다. Staging은 기존 Android 빌드 설정이나 Photon 에셋을 수정하지 않는다.

## 검증 기록

- 자동 검사: Local에서 `LobbyBattleFlowTests.EditorStagingPinsGuestAndFusionForTheSessionOnly`, `AuthClientTests`, `DevelopmentLoginTests`, `MobileCredentialStoreTests`, `BattleRunnerLifecycleTests`를 실행한다. 신규 검사는 가상 설정과 복사본만 사용하며 외부 서버에 연결하지 않는다.
- 기존 Feature Test Hub의 `P1-5-7-AUTH`는 로그인 UI 전용이다. 실기 검증은 SampleScene → Battle에서 한다. 신규 테스트 씬이나 Build Settings 변경 없음.
- 전투 진입 보완(`feature/user-battle-ready-fix`): 개발 전용 상태 2개와 인스턴스 RPC 2개 때문에 Editor와 비개발 Android의 전투 상태 크기(1515/1513워드) 및 Kidnap 요청 번호(14/13)가 달랐다. 테스트용 강제 지급은 한 번의 권위 호출에 한정하고 테스트 RPC는 개발 빌드의 별도 정적 경로로 옮겼다. Alpha에서는 테스트 요청을 허용하지 않는다.
- 1차 수정 후 실기에서는 PC 참가 시 `PlayerRefs`, PC 방장 시 `PeerReady`에서 대기했다. 별도 컴파일 실험에서 partial 파일 입력 순서만 바꾸면 Player1Ref의 속성 인덱스가 35에서 39로, Kidnap 요청 번호가 13에서 17로 이동했다. 2차로 네트워크 속성과 인스턴스 RPC를 본체 파일에 모았다. 파일 순서를 바꾼 Editor·Android 컴파일에서도 속성 76개와 인스턴스 RPC 19개가 기준 순서와 일치했다.
- Unity 6000.3.4f1 Android 대상 EditMode 선별 369/369 통과(신규 11건), 독립 리뷰 통과. 수정 후 Editor와 기존 Windows 로컬 Android 스테이징 빌드의 컴파일된 5개 네트워크 동작 크기, 125개 속성의 타입·오프셋·크기, 21개 인스턴스 RPC의 인자·번호·방향을 비교해 차이 0건을 확인했다. 이는 GitHub에서 빌드한 APK와의 호환 확인이 아니다. 실기는 같은 수정본으로 빌드한 APK와 Editor에서 아래 절차로 확인한다.
- PC와 Android가 번갈아 방을 만들고 상대가 초대 코드로 입장한다. 각 방향에서 PC Console의 `[AlphaEntry]` 등록 완료와 양쪽 첫 Wave, Kidnap 동기화, 하트 1회 차감을 확인한다. 멈추면 `host`와 `waiting` 단계만 기록한다. `PlayerRefs`는 플레이어 복제, `Snapshots`는 호스트의 유닛 정보, `PeerReady`는 서버에서 상대의 준비 확인을 기다리는 상태다. 인증 정보는 기록하지 않는다.

### 두 담당자 공통 체크리스트

- [ ] Local 기본 로그인과 기존 개발 계정 선택이 유지된다. Staging에서 메뉴 체크 표시와 Play 중 변경 차단을 확인한다.
- [ ] 미승인 게스트는 승인 안내만 받고, 승인 후 로비에 진입한다. Play 재시작 시 같은 PC 게스트로 복구된다. 차단된 계정은 진입하지 못한다.
- [ ] Android 106과 서로 다른 승인 계정으로 같은 행성의 초대/자동 매칭을 확인한다. 호스트·클라이언트가 동일 세션, 보드와 Wave를 보고 중복 요청이나 권한 없는 요청으로 중복 처리가 없다.
- [ ] 클라이언트 재접속, 전투 종료·정산과 로비 복귀를 확인한다. 양쪽 화면비에서 입력 충돌·잘림, Console 오류, Missing Script/Reference가 없다.
- [ ] Local 복귀 후 원래 계정과 API를 사용한다. Photon 설정 에셋은 원래 상태 그대로다.

USER-EDITOR-STAGING jjangash 테스트: 미수행

- 실행 Scene / 확인 환경 / 문제:

USER-EDITOR-STAGING kinggusi 테스트: 미수행

- 실행 Scene / 확인 환경 / 문제:

최종 PM 판정: 대기. 독립 리뷰 후에도 두 담당자의 PASS 전에는 완료로 표시하지 않는다.
