# Android 스테이징 배포 설정

목표: `kinggusi/myDefense`의 공개 `dev`에서 Unity 변경 → 무료 표준 Linux 러너 → 서명된 APK → Firebase App Distribution의 `staging` 그룹. PC를 켜둘 필요가 없다. AWS 배포·게임 내 게스트 승인·iOS·스토어 출시는 별개다. 처음에는 자동 발송이 꺼져 있다.

## 1. 저장소 소유자 (kinggusi)

1. [GitHub 결제 설정](https://github.com/settings/billing/budgets)에서 **소유자 계정의 Git LFS와 Actions**가 무료 제공량을 넘어 결제되지 않도록 $0 중지 예산 및 초과 사용 차단을 확인한다. 알림만 켜서는 부족하다. 기존 유료 사용처에 영향을 주는 계정 공통 예산은 임의 변경하지 않는다. 차단을 확인할 수 없으면 중단한다.
2. [Environments](https://github.com/kinggusi/myDefense/settings/environments) → New environment → `android-staging`. Deployment branches and tags → **Selected branches and tags** → Branch `dev`만 추가한다. 태그·와일드카드는 허용하지 않는다. 설정 완료 전 비밀값은 넣지 않는다. dev에 직접 쓰거나 워크플로를 수정할 수 있는 사람은 비밀값에 접근할 수 있으므로 신뢰하는 사람만 허용하고 PR 리뷰로 보호한다.
3. 위 환경의 **Environment variables**에 두 항목을 넣는다.

| 이름 | 값 |
|---|---|
| STAGING_API_URL | 기존 Lightsail HTTPS 주소 끝에 `/api` 추가. 형식: `https://공인IPv4/api` |
| ANDROID_COST_GUARD | 과금 중지 확인 **후에만** `confirmed` |

이 값은 운영자 확인 표시일 뿐 GitHub 과금을 변경하지 않는다. 공개 저장소에서 표준 러너만 사용하고 캐시 유료 한도를 늘리지 않는다. Git LFS는 별도 한도다. 최초/캐시 누락 시 Client만 약 289 MB를 받는다. LFS·Unity·CLI 캐시와 하루 보관하는 암호화 중간 파일도 사용량을 확인한다. 무료량 소진 시 유료 전환 대신 빌드 중단·다음 달 재개를 선택한다.

## 2. Unity와 서명 (저장소 관리자와 기존 테스트 PC에서 1회)

같은 환경의 **Environment secrets**에 Unity Personal 사용 자격과 남은 활성화 자리가 있는 본인 Unity ID의 `UNITY_EMAIL`, `UNITY_PASSWORD`를 등록한다. 타인과 비밀번호를 공유하거나 MFA를 해제하지 않는다. 이 빌드 도구는 이메일·비밀번호로 Personal 활성화를 시도한다. SSO만 되는 계정 등에서 실패할 수 있다. 실행 로그에 비밀값을 출력하지 않는다.

**전용 테스트 키만 사용한다.** 공용 디버그 키, 운영·Play 키는 등록하지 않는다. 새 서명으로 전환하는 첫 배포에서는 기존 디버그 서명 앱에 덮어쓸 수 없다. 필요한 게스트 데이터 복구 방법을 먼저 확인하고, 첫 배포가 준비된 뒤 재설치·필요 시 게스트 재승인한다. 이후 같은 전용 키로 업데이트한다. 로컬 Unity의 기본 디버그 APK와 혼용하지 않는다.

- `STAGING_KEYSTORE_B64`: PKCS12 파일(별칭 `mydefense-staging`)의 한 줄 Base64
- `STAGING_KEYSTORE_PASSWORD`: 저장소와 개인 키 공통 암호(무작위 32바이트, 64자리 hex)
- `STAGING_TRANSFER_KEY`: 위 암호와 독립적인 임시 APK 전달용 64자리 hex
- 서명 인증서 SHA-256: `931f99c8e7b1f8218f27d9990286588479c8f3f9b8a8acc35fd3d5e17a46b989`

첫 등록은 키를 만든 **동일한 PC·Windows 사용자**에서 [GitHub CLI](https://cli.github.com/)로 저장소 소유자가 직접 수행한다. Windows 계정으로 암호화된 `password.clixml`은 다른 PC에서 복구할 수 있는 백업이 아니다. 키 파일과 복구 가능한 암호를 별도 안전한 보관소에 백업한다. 파일·암호·Base64를 채팅, 로그, Git에 남기지 않는다. 소유자 로그인은 등록 직후 로그아웃한다.

```powershell
& {
    $ErrorActionPreference = 'Stop'
    $target = 'github.com/kinggusi/myDefense'
    $owner = gh api --hostname github.com user --jq .login
    if ($LASTEXITCODE -ne 0 -or $owner -ne 'kinggusi') { throw 'Check GitHub owner' }
    $folder = Join-Path $HOME '.android/mydefense-staging'
    $key = Join-Path $folder 'mydefense-staging.p12'
    $secret = Import-Clixml -LiteralPath (Join-Path $folder 'password.clixml')
    $password = [Net.NetworkCredential]::new('', $secret).Password
    if ($password -notmatch '^[0-9a-f]{64}$') { throw 'Invalid password format' }
    try {
        $env:MD_CHECK_PASS = $password
        $cert = keytool -list -v -keystore $key -alias mydefense-staging -storepass:env MD_CHECK_PASS
        if ($LASTEXITCODE -ne 0 -or (($cert -join '') -replace ':','') -notmatch '931f99c8e7b1f8218f27d9990286588479c8f3f9b8a8acc35fd3d5e17a46b989') { throw 'Wrong certificate' }
    } finally { $env:MD_CHECK_PASS = $null }

    $dest = @('--repo', $target, '--env', 'android-staging')
    $names = gh secret list @dest --json name --jq '.[].name'
    if ($LASTEXITCODE -ne 0 -or ($names -match '^STAGING_(KEYSTORE_B64|KEYSTORE_PASSWORD|TRANSFER_KEY)$')) { throw 'Check existing secrets before continuing' }
    $random = New-Object byte[] 32
    [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($random)
    [Convert]::ToBase64String([IO.File]::ReadAllBytes($key)) | gh secret set STAGING_KEYSTORE_B64 @dest
    if ($LASTEXITCODE -ne 0) { throw 'Key upload failed' }
    $password | gh secret set STAGING_KEYSTORE_PASSWORD @dest
    if ($LASTEXITCODE -ne 0) { throw 'Password upload failed' }
    [BitConverter]::ToString($random).Replace('-', '') | gh secret set STAGING_TRANSFER_KEY @dest
    if ($LASTEXITCODE -ne 0) { throw 'Transfer secret upload failed' }
}
```

부분 실패 시 등록된 이름을 확인하고 빠진 항목만 복구한다. 키를 재생성하지 않는다.

## 3. Firebase 담당자

1. [Firebase 콘솔](https://console.firebase.google.com/) → my-DefenseGame → App Distribution → MyDefense-Staging → 테스터 및 그룹. 별칭이 정확히 `staging`인 그룹에 기존 동료를 추가한다. 초대는 APK 접근 권한만 주며 AWS 게임 로그인 승인을 대체하지 않는다.
2. 프로젝트 설정 → 일반에서 **프로젝트 ID**와 `com.mydefensegame.staging`의 **앱 ID**(`1:숫자:android:...`)를 확인한다. 프로젝트 표시명이나 패키지명과 다르다. SDK 설치, google-services.json, 유료 Blaze 변경은 필요하지 않다.
3. [Google Cloud Shell](https://shell.cloud.google.com/)에서 해당 프로젝트를 선택하고 이 폴더의 `setup-google.sh`만 업로드한다. 내용을 검토하고 아래 예시의 값을 바꾸어 실행한다. 프로젝트 관리자가 ID를 재입력하면 필요한 API, 전용 ID 풀·공급자, 서비스 계정, 출시 버전 조회/변경 역할과 연결이 만들어진다. 기존 리소스명이 겹치면 중단한다. 일부만 생성된 경우 실패한 단계부터 확인하고, 결제 연결을 요구하면 중단한다.

```bash
bash setup-google.sh '프로젝트-ID' '1:숫자:android:앱식별자'
```

4. 출력된 `FIREBASE_APP_ID`, `WIF_PROVIDER`, `WIF_ACCOUNT`를 1번의 **Environment variables**에 등록한다. 장기 키 JSON은 만들지 않는다. IAM 권한은 프로젝트 단위이므로 운영 프로젝트를 섞지 않는다.

## 4. 첫 실행과 자동 발송 켜기

워크플로가 dev에 병합된 후 [Actions → Android Staging](https://github.com/kinggusi/myDefense/actions/workflows/android-staging.yml)에서:

1. Run workflow → dev → **distribute 체크 해제**. android와 release가 모두 성공해야 한다. 이 단계는 1~2번 설정만으로 가능하다. 새로 생성한 테스트 APK의 서명·패키지·서버 주소·ARM64·밸런스를 검사하고 발송하지 않는다.
2. Firebase 설정까지 완료한 뒤 **새 Run workflow** → dev → **distribute 체크**. App Distribution에서 앱 ID, 버전 번호, staging 그룹 수신을 확인한다. 전용 키 전환 시 위의 재설치 주의를 따르고, 다음 버전에서 삭제 없이 업데이트되는지 확인한다. 로그인·상점·유닛·매칭까지 두 담당자의 실기 확인 전에는 완료로 표시하지 않는다.
3. 성공하면 [Settings → Secrets and variables → Actions → Variables](https://github.com/kinggusi/myDefense/settings/variables/actions) → **New repository variable**로 `ANDROID_STAGING_ENABLED=true` 등록. 환경 변수가 아닌 저장소 변수여야 한다. 이후 dev의 Client/Assets, Packages, ProjectSettings가 변경되면 배포한다. 서버 전용 push와 PR에는 실행하지 않는다. GitHub 경로 필터가 놓친 대규모 변경은 수동 실행한다.
4. 중단: 저장소 변수를 false로 바꾸고 이미 진행 중인 실행은 Actions에서 취소한다. 이전 버전을 재배포하지 않도록 버전 번호는 100 + 실행 번호이다. 같은 실행의 재시도는 버전이 같으므로 Firebase에 이미 올라갔으면 새 실행을 시작한다.

GitHub에서 보는 성공은 Firebase가 배포 요청을 수락했다는 뜻이다. 기기에 자동 설치하지 않으며 AWS 배포 성공을 보장하지 않는다. 서버와 데이터 계약이 함께 바뀌면 두 배포를 모두 확인한 뒤 접속한다.

## 5. 스테이징 빌드 시간과 캐시

- 기본 실행은 Android CI에만 `-myDefenseFastBuild`를 전달해 IL2CPP의 **Faster (smaller) builds**를 사용한다. 런타임 성능 차이가 있을 수 있어 실제 전투를 비교한다. 게임 씬은 매번 다시 빌드한다. 러너의 남은 공간이 70 GiB 이상일 때만 디스크 정리를 생략한다.
- 최초 성공 시 Unity의 `ArtifactDB`, `SourceAssetDB`, `Artifacts`, `ShaderCache`와 검사용 파일 수·크기 기록만 저장 대상으로 삼는다. 전체 Library, Bee, 서명 키, APK는 제외한다. Unity 버전·프로젝트 설정·패키지·임포터가 같으면 다음 빌드부터 같은 키를 재사용한다. 정확한 키가 아니거나 파일 수·크기가 다르면 이 캐시만 버리고 다시 임포트한다.
- 새 캐시의 압축 전 크기가 2.5 GiB 이하이며 [저장소 캐시 사용량](https://docs.github.com/en/rest/actions/cache#get-github-actions-cache-usage-for-a-repository)과 합쳐 8 GiB 이하일 때만 저장을 시도한다. 조회 실패 시 저장하지 않는다. 집계 지연과 다른 작업을 감안한 여유분이며 과금 차단 설정을 대신하지 않는다.
- 비교 또는 복구: **Run workflow → dev → clean 체크**로 Unity 캐시 읽기·저장과 빠른 IL2CPP 설정을 모두 끈다. LFS 캐시와 APK 검증은 유지한다. 테스트만 할 때는 `distribute`를 끈다. Actions 로그에서 `Unity imports restored`와 `Cold import`를 구분하고 캐시 저장·복원 포함 전체 시간을 비교한다. 특정 캐시 문제가 반복되면 관리자에게 해당 `android-import-linux-v1-` 키만 삭제하도록 요청한다.

참고: [Git LFS 요금](https://docs.github.com/en/billing/concepts/product-billing/git-lfs) · [GitHub 환경](https://docs.github.com/en/actions/how-tos/deploy/configure-and-manage-deployments/manage-environments) · [GameCI Personal 로그인](https://github.com/game-ci/cli/blob/v0.1.86/dist/platforms/ubuntu/steps/activate.sh) · [Google 인증](https://github.com/google-github-actions/auth) · [Firebase 권한](https://firebase.google.com/docs/projects/iam/permissions)
