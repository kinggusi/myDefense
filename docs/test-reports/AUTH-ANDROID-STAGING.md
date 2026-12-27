# P1-5-7 · Android 게스트 로그인 검증

Android 게스트 로그인과 스테이징 테스트 계정 승인만 dev 기준으로 분리했다. iOS, Google/Apple 계정 연동, Battle 로직, 운영 서버 권한은 변경하지 않았다.

## 스테이징 APK

- Unity 6000.3.4f1, Android Build Support + SDK/NDK/OpenJDK 필요. Android를 활성 빌드 대상으로 선택한다.
- Unity 실행 **전**에 환경 변수 `MYDEFENSE_API_BASE_URL=https://<스테이징 호스트>/api`를 지정한다. 인증서가 유효한 실제 호스트만 사용한다.
- `MyDefense > Build > Android Staging APK` 또는 배치 모드 `-buildTarget Android -executeMethod AndroidStagingBuild.Build`. 결과는 프로젝트의 `Builds/MyDefense-Staging.apk`이다.
- 패키지 `com.mydefensegame.staging`은 내부 테스트 전용이다. 같은 앱을 업데이트하려면 최초 빌드와 같은 서명 키를 사용한다. 기기 데이터 삭제나 앱 삭제를 계정 문제 해결 방법으로 쓰지 않는다.
- 빌드 사본의 SampleScene → Battle만 사용한다. 소스 Scene 파일은 바꾸지 않는다. Android 전용 빌드 심볼로 명령줄의 주소 재지정을 막는다. Unity Editor/Windows에서는 기존 로컬 설정과 Windows DPAPI를 유지한다.
- 인증서 검증 비활성화, 평문 HTTP 전환, 외부 8080/3306 개방 금지. [스테이징 테스트 계정](../../deploy/staging/README.md) 설정 이후 승인한 게스트로만 접속한다. HTTP 200 확인 페이지는 로그인 검증이 아니다.

## 분리 전 로컬 빌드 확인 결과 (기준 4f1e35a + 로컬 변경)

- Unity MCP: 본 프로젝트 `E:/study/MyDefenseGame/Client`, Windows 에디터, SampleScene, Play 중 아님. Unity가 신규 에셋의 메타데이터를 생성했다.
- 관련 EditMode 93/93 성공(모바일 저장소, 게스트·개발 인증, 시작·튜토리얼, URL 검증). 두 세션으로 첫 로그인 후 재시작을 모의하고, 정상 갱신과 401 시 동일 게스트 복구를 모두 확인했다. 모의 저장소 테스트는 Android OS 동작을 증명하지 않는다.
- Unity OpenJDK + Android API 35 javac 성공. 격리된 프로젝트 복사본의 Android 빌드에서 두 씬 모두 스테이징 URL 사용, 로컬 URL 없음. Gradle에 Java 플러그인 포함.
- Android ARM64 IL2CPP APK(MyDefense-Testers.apk) 빌드 성공(307,083,729 bytes). APK v2 서명, 패키지 ID, INTERNET 권한, DEX의 CredentialVault, 최종 APK의 level0·level1 HTTPS 주소 및 ZIP 무결성 확인. 표시 이름은 Client, min SDK 25. 실기기 실행은 미검증.
- 독립 리뷰 WARNING: 차단 결함 미발견, 앱 패키지·실기기 검증 필요. 저장소 복호화 실패나 최초 저장 중단 흔적이 있으면 기존 자료를 보존하고 중단한다. 개인정보나 원문 토큰을 진단 로그로 수집하지 않는다.

## 기기 확인 순서

1. 새 JAR와 테스트 계정용 HTTPS 설정 적용 후 인증 없이 `/api/auth/me`로 401, `/internal/tester-gate`로 외부 404를 확인한다.
2. MyDefense-Testers.apk를 덮어 설치하고 게스트 시작 → 승인 번호만 관리자에게 전달 → 승인 후 다시 시도 → 로비 또는 튜토리얼에서 Guest 번호와 재화를 기록한다.
3. 앱 강제 종료 → 재실행 → 같은 Guest 번호와 재화 복구. 비행기 모드 실패 후 재접속과 같은 서명 APK 업데이트 후에도 동일한지 확인한다.
4. LTE/5G와 Wi-Fi 사이를 전환해 재접속하고, 관리자가 차단한 이후 인증 요청과 재로그인이 거절되는지 확인한다. 이 테스트는 실전 매칭이나 상점 전체를 검증하지 않는다.

jjangash · kinggusi 실기기 확인: 미수행. 최종 판정: 검증 대기.
