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
- 컴파일·자동 검사 및 독립 리뷰: 결과 대기. 미승인 상태를 우회하거나 실제 인증값을 로그에 남기지 않는다.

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
