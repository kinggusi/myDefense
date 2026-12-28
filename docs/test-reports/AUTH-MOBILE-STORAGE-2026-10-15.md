# P1-5-7 모바일 계정 보안 저장소

## 판정 및 범위

**구현·공통 자동검증 통과, 모바일 실기기 검증 대기.**

아래는 2026-10-15 별도 작업 폴더에서 수행한 검증 기록이다. 통합본은 현재 Android 구현과 테스트를 유지하고 iOS 전용 저장소와 플랫폼 분리 검사를 반영한다. 당시 결과는 통합본의 iOS 빌드 또는 실기기 검증 결과가 아니다.

User/System 인증 저장소만 변경했다. Battle, 서버, Shared 전송 DTO, 게임 규칙, 로그인 화면·프로필·Scene·Prefab 및 production Build Settings는 변경하지 않았다. Unity MCP callable tool은 이번 task에서 0개였다. Unity 6000.3.4f1 CLI를 별도 프로젝트 경로로 실행해 import/compile/EditMode를 수행했으며, 새로운 .meta는 Unity가 생성했다.

## 구현

- `SecureCredentialStoreFactory`: Windows 기존 DPAPI 경로와 암호 형식 유지, 모바일 네이티브 저장소 선택. `AuthSession`의 생성 지점만 factory로 연결한다.
- `CredentialEnvelopeCodec`: 기존 StoredCredential v1 JSON, API scope, 필수 비밀 값, guest secret의 정규 Base64Url, UTF-8·크기 상한 검증.
- `NativeSecureCredentialStore`: 공통 Load/Save/Dispose 경계, 기존 항목이 손상됐을 때 덮어쓰기 차단, 임시 byte buffer 정리.
- `AndroidCredentialVault` + `Plugins/Android/com/mydefense/auth/CredentialVault.java`: AndroidKeyStore AES256-GCM/새 IV/scope AAD, backup 제외 private 디렉터리의 AtomicFile, 독점 file lease, 암호문 존재 중 키 재생성 금지, 쓰기 후 복호화 비교.
- `IosCredentialVault` + `Plugins/iOS/MyDefenseCredentialVault.mm`: Keychain generic password, bundle service와 안정적인 논리 scope, WhenUnlockedThisDeviceOnly, 동기화 제외, 항목 없음과 접근 실패 구분, 기존 항목 Update. 앱 container 절대 경로를 키로 사용하지 않는다.
- `AuthNativePluginBuild`: Unity PluginImporter 플랫폼 선택, iOS Security.framework 링크, Android `proguard-unity.txt` consumer keep 규칙. 문자열 JNI 진입점이 R8에서 사라지지 않도록 한다.
- Mac Editor 저장소는 이번 범위에 없으며 unsupported로 차단한다. iOS Player의 native 코드와 구분한다.

## 자동검증 근거

1. Unity 전체 EditMode **702/702 PASS**, failed=0, skipped=0.
   - 결과: `.local/mobile-auth-final.xml`
   - 로그: `.local/mobile-auth-final.log`
2. 새 `MobileCredentialStoreTests` 최초 8/8 PASS, 플러그인 가져오기 회귀 추가 후 **9/9 PASS**.
   - 논리 scope 분리, v1/refresh-only roundtrip, 잘못된 버전·ID·비밀 값, API 불일치, 과대/손상/UTF-8 오류.
   - 쓰기 실패 시 이전 credential 보존, 메모리 buffer 정리, 읽기 실패·손상 시 overwrite 차단, Dispose 이후 거부.
   - 기존 Windows DPAPI 파일을 새 factory로 다시 열어 계정/비밀 값 복구와 기존 파일 바이트·경로 불변 확인.
   - Java/iOS 파일을 Unity API로 ForceUpdate 후 실제 PluginImporter 여부, Any/Editor 제외, 각 모바일 대상 허용과 반대 대상 제외 확인.
   - Android 대상으로 전환한 Unity Editor에서 최신 저장소 9개 + FeatureTestCatalog 10개 **19/19 PASS**. 결과 `.local/mobile-auth-import-check.xml`, 로그 `.local/mobile-auth-import-check.log`. 이 추가 회귀 전 전체 702개 결과와 구분한다. Android 전용 빌드 callback도 이 타깃에서 컴파일됐다.
3. Java 17 `javac --release 8 -Xlint:all`, 실제 Android SDK35 `android.jar` 참조로 CredentialVault.java 컴파일 PASS, 경고/오류 0.
4. 실제 Unity CoreModule/JSONSerializeModule/AndroidJNIModule DLL과 netstandard2.1 참조로 `UNITY_ANDROID`, `UNITY_IOS`를 각각 지정한 C# 저장소 컴파일 PASS, 경고/오류 0.
   - 이 검사는 Windows Editor 조건에 가려지는 C# 코드의 컴파일 확인이다. Android APK/IL2CPP 빌드나 iOS Objective-C++/Xcode 빌드 성공을 뜻하지 않는다.
5. 독립 읽기 전용 리뷰: **WARNING / 로컬 구현 반영 가능**, 필수 수정 없음. R8 보존과 AtomicFile 저장 후 읽기 확인을 보완하고 재검토했다.
6. `git diff --check` PASS. Spring/Balance 파일을 바꾸지 않아 해당 전체 테스트는 이번 task에서 재실행하지 않았다.

공통 저장소 테스트의 TestVault는 오류 경계를 검증하는 대역이다. AndroidKeyStore/iOS Keychain OS 동작이 통과한 것으로 해석하지 않는다.

## 실제 기기 검증 대기

Android SDK는 설치됐으나 `adb devices`의 연결 기기는 0대다. Windows 환경에 iOS 빌드 모듈/Xcode는 없다. 따라서 아래 항목과 실제 화면 조작·새 스크린샷은 미수행이다.

검증용 앱/fixture는 **Development Build의 별도 논리 scope `validation:secure-store-v1`과 endpoint `https://storage-smoke.invalid/api`만** 사용한다. 실제 계정 endpoint/scope/토큰에 변조·키 삭제 테스트를 하지 않는다. native 라이브러리에 운영 계정 삭제/복호화 덤프 진입점을 추가하지 않았다.

순서:

1. 정상 생성: 테스트 v1 credential을 factory로 저장 → 동일 계정/secret/refreshToken 읽기 확인. 네트워크 로그인 없이 저장소만 확인한다.
2. refreshToken 변경 저장 → 앱 강제 종료·재시작 → 변경된 값 복구. 실패·예외·민감값 없는 로그 확인.
3. 같은 scope 동시 열기 차단과 다른 profile/API scope 독립 확인.
4. 테스트 전용 암호문 손상·Android 키 소실·쓰기 실패 조건에서 기존 정보를 보존하고 새 게스트로 진행하지 않는지 확인.
5. Android Development/IL2CPP 및 release minify 빌드에서 native JNI 진입점 보존, 앱 업데이트, 백업/복원 시나리오 확인. Android bootstrap compile PASS와 구분한다.
6. iPhone Xcode 링크와 Keychain 저장/회전/재실행, 잠금·재부팅·잠금 해제, 앱 업데이트·재설치 동작 확인. 기기 변경 복구는 Google/Apple 계정 연동이 필요하다.
7. 실제 API 환경에서 게스트 로그인 → 로비 → 재접속의 통합 확인. 사용자 최종 인수는 별도다.

P1-5-7 전체의 다음 구현은 Google/Apple native 로그인 + 서버 실제 token verifier, 이후 production matchmaking/Photon identity 연결이다. 외부 제공자 설정과 HTTPS 운영 주소가 필요하다.

## 공식 구현 참고

- 비추출 키와 Keystore 사용: [Android Keystore](https://developer.android.com/privacy-and-security/keystore).
- 백업 제외 private 디렉터리: [Context.getNoBackupFilesDir](https://developer.android.com/reference/android/content/Context#getNoBackupFilesDir()).
- 원자 파일 API: [AtomicFile](https://developer.android.com/reference/android/util/AtomicFile).
- iOS 접근성 속성: [WhenUnlockedThisDeviceOnly](https://developer.apple.com/documentation/security/ksecattraccessiblewhenunlockedthisdeviceonly).
- Unity iOS plugin 연결: [iOS native plug-in](https://docs.unity3d.com/6000.0/Documentation/Manual/ios-native-plugin-create.html).
