# Battle 명중 연출 지연 측정

W079에서 양쪽 48칸과 몬스터 198개를 준비한 뒤 명중 승인, Client RPC 수신, 연출 완료 시각을 같은 공격 ID로 대조한다. Windows 두 프로세스에서 읽은 QPC와 Unity 프레임 번호를 함께 기록한다. 이 폴더의 C#은 Unity `Assets` 밖에 있으며 일반 제품 빌드에 들어가지 않는다.

## 일반 전투를 두 창으로 열기

Windows에서 JDK 17, 로컬 Fusion 설정과 Development Battle 빌드를 준비한다. 서버 JAR은 `server`에서 `.\gradlew.bat bootJar`로 만든다. 고정 Player는 주 체크아웃의 `_localbuild/P2Validation/BattlePairRuntime/Client.exe`다. 처음 준비하는 PC에서는 검증할 Development 빌드 전체를 이 디렉터리에 한 번 복사하고, 설치할 원본 빌드는 같은 `P2Validation` 아래의 다른 디렉터리에 보관한다. [설치 도구](../../Install-BattlePairBuild.ps1)는 두 실행 파일 및 네이티브 엔진이 검증된 버전과 일치할 때 게임 데이터만 교체한다.

Unity 6000.3.4f1로 빌드한 패키지를 주 체크아웃의 `_localbuild/P2Validation/MyBattleBuild`에 둔 뒤 첫 1회만 아래 명령을 실행한다. 마지막 이동은 기존 고정 경로가 있으면 실패하므로 설치된 게임을 덮어쓰지 않는다.

```powershell
$common = (Get-Item -Force -LiteralPath (git rev-parse --path-format=absolute --git-common-dir)).Parent.FullName
$qa = Join-Path $common '_localbuild/P2Validation'
$build = (Get-Item -LiteralPath (Join-Path $qa 'MyBattleBuild')).FullName
$fixed = Join-Path $qa 'BattlePairRuntime'
$stage = Join-Path $qa ('battle-pair-first-' + [guid]::NewGuid().ToString('N'))
if (Test-Path -LiteralPath $fixed) { throw '이미 설치된 고정 Player가 있습니다.' }
$reviewed = 'E3615DDFFAD813E2F638766EA79545239BF5CAF4C6AEC954787406DE2BF6146F'
if ((Get-FileHash -LiteralPath (Join-Path $build 'Client.exe')).Hash -ne $reviewed) { throw '검증된 Unity Player 버전을 확인하세요.' }
Copy-Item -LiteralPath $build -Destination $stage -Recurse -ErrorAction Stop
[IO.Directory]::Move($stage, $fixed)
```

```powershell
.\scripts\Start-BattlePair.ps1 -Build $build -Map NEPTUNE -CheckOnly
.\scripts\Start-BattlePair.ps1 -Build $build -Map NEPTUNE
```

일반 수동 실행은 **W001**이 기본이다. 이번 방에서 선택한 웨이브 하나만 진행하며 이전 웨이브의 보드와 성장 상태는 채워지지 않는다. Host에서 **Start P1 Wave 001**을 눌러 첫 웨이브의 납치와 전투를 확인한다. 다른 구간은 새 방에서 `-Wave 9`, `-Wave 10`, `-Wave 79` 중 하나를 지정한다. W079에서 빈 보드로 시작하면 초반 전력으로 후반 몬스터를 상대하게 된다.

기존 계측 명령은 `-Wave`를 생략하면 **W079**를 유지한다. `-WindowProbe` 수동 관찰은 `-Wave 1`로 초반을 지정할 수 있다. `-WindowProbe -WindowRun` 자동 실행과 `-TraceMode Stream`·`Memory` 부하 측정은 해왕성 W079만 허용한다.

설치 기록이 있는 PC는 `-Build`를 생략할 수 있다. 필요하면 `-ServerJar`와 `-PhotonSettings`에 개발용 파일 경로를 지정한다. `-CheckOnly`는 전투 앱·게임 데이터·서버 JAR·로컬 Fusion 설정을 확인한 뒤 반환한다. 실제 실행은 전용 루프백 포트 18163에 매번 새 인메모리 H2 서버를 띄우고, Host와 Client의 밸런스 버전·해시를 확인한 다음 두 창을 연다. Host의 **Start P1 Wave**로 웨이브를 시작한다. 두 창을 닫으면 해당 실행의 서버도 종료한다. 포트를 다른 프로세스가 사용 중이면 스크립트가 중지된다. 기본 해상도는 390×844이며 `-Width`·`-Height`로 조정할 수 있다.

## 해왕성 W001~W010 연속 검증

두 창이 같은 전투에서 10웨이브까지 진행한다. 별도 Development 복사본에만 `--opening`을 적용한다. 일반 P1VAL의 1회 시작 제한은 그대로다. 새 검증 빌드는 해왕성 W001의 시작 시점에 두 보드와 스냅숏이 준비될 때까지 기다린 뒤 게임의 연속 웨이브 루프를 시작한다. 정산 억제, 테스트용 익명 계정, 임시 H2와 플레이어 음소거는 유지된다. 전용 빌드는 수동·W079 계측 빌드와 섞어 쓸 수 없다.

| 전략 | 초반 입력 | 이후 입력 |
| --- | --- | --- |
| Normal | W001 시작 약 1초 뒤부터 각 창에서 납치 6회 | 추가 입력 없음 |
| Growth | Normal과 동일 | W002~W009마다 각자 납치 2회, 같은 종·등급 노말 또는 에픽 한 쌍이 있으면 1회 합성 |

인젝터는 그대로 둔다. 납치는 HUD 버튼을 호출하며 합성은 해당 플레이어의 `RequestMerge`를 거친다. 자동 실행 중 두 테스트 프로세스에서만 포인터 상태 입력을 무시한다. 일반 빌드의 조작은 그대로다. 보드 이동, 자리 교환, 인젝터 적용 로그가 섞인 방은 비교에서 제외한다.

설치된 일반 개발 빌드가 있는 PC에서 저장소 루트 기준으로 실행한다. `$unity`에는 설치된 Unity 실행 파일의 절대 경로를 쓴다.

```powershell
$ErrorActionPreference = 'Stop'
$common = (Get-Item -Force -LiteralPath (git rev-parse --path-format=absolute --git-common-dir)).Parent.FullName
$qa = Join-Path $common '_localbuild/P2Validation'
$manual = (.\scripts\Start-BattlePair.ps1 -CheckOnly).Build
$target = Join-Path $qa ('opening-' + [guid]::NewGuid().ToString('N'))
$unity = 'C:\Program Files\Unity\Hub\Editor\6000.3.4f1\Editor\Unity.exe'
python -B scripts/qa/battle-hit-trace/build_fusion_player.py --opening --mode Release --unity $unity --output $target
if ($LASTEXITCODE) { throw 'Opening build failed' }
try {
    foreach ($mode in 'Normal','Growth') {
        .\scripts\Start-BattlePair.ps1 -Build (Join-Path $target 'player') -WindowProbe -OpeningRun $mode -ServerReadySeconds 240
    }
} finally {
    .\scripts\Install-BattlePairBuild.ps1 -Build $manual
}
```

각 실행기가 출력한 해당 로그 폴더를 `$run`으로 지정하고 `python -B scripts/qa/battle-hit-trace/AnalyzeWindows.py $run --expect-fusion Release`로 검증한다. 실행 당시 사용한 밸런스 데이터와 같은 버전의 체크아웃에서 수행한다.

- 결과 중 `opening.waves`가 10개 웨이브별 결과다. 별도로 출력되는 `host.combat`과 `client.combat` 프레임 통계는 진입 웨이브 W001만 집계한다.
- Host의 `[Opening] result`는 화면에서 관측한 초 단위 경과 시간, 첫 처치, 평균·최대 개체 수명, 피해량과 장부를 제공한다. 개체 수명은 표시 준비 이벤트부터 실제 치명 피해까지다. `peak`는 양쪽 일반 필드 합계로, 공용 보스는 포함하지 않는다.
- 각 `*-window-waveNN.txt`에는 두 플레이어의 누적 납치 수, 잔액, 지출액, 24칸 상태가 있다. 분석기는 두 창의 일치 여부, 원본 출현 수·HP·골드·납치 비용, 등급, 합성으로 줄어든 칸 수, Host의 납치·합성 승인 수를 확인한다. 인젝터는 유닛 수에서 뺀다. 두 창 자동 종료만으로 검증이 끝나지 않으며 분석기 통과가 필요하다.
- W010 처치 후 두 창이 모든 기록을 비교하고 자동 종료한다. 이 검사는 실제 손 조작, 두 기기, 운영 매칭·정산 검증을 대신할 수 없다.

## 오프라인 검증

Windows에서 Python 3.9 이상과 .NET Framework 4.x C# 컴파일러로 실행한다. 저장소 루트에서 다음 명령은 게임·서버를 시작하지 않고 기록기, CSV·완료 판정, 프레임별 경과 시간과 공격 ID 대조를 검사한다. 결과는 새 임시 폴더에 저장한다.

```powershell
python -B scripts/qa/battle-hit-trace/run_checks.py
```

이전 방의 CSV를 재생할 때는 `--replay <기본 방 폴더>` 또는 `--rejoin-replay <재접속 방 폴더>`를 추가한다. 각 입력에는 `session.json`, 양쪽 `*-events.csv`, `*-done.txt`, `*-drained.txt`가 필요하다. 재접속 판정은 양쪽 `*-rejoin-restored.txt`와 `*-rejoin-done.txt`도 요구한다. 각 방의 처리 행 수, 16개 열의 순서, QPC, 파일 SHA-256을 출력한다. `--output`으로 새 결과 폴더를 지정할 수 있다. 원자료에는 기록하지 않는다.

## 실제 계측용 Development 빌드

1. 별도의 Unity 프로젝트 복사본과 **새 오버레이 출력 경로**를 준비한다. 아래 명령은 추적된 8개 전투 소스의 지문을 검사하고, 검사에 통과한 소스에만 계측을 더해 새 경로에 출력한다.

   ```powershell
   python -B scripts/qa/battle-hit-trace/prepare_fixture.py Client "$env:TEMP/BattleTraceOverlay"
   ```

2. 출력된 `Assets/Scripts`를 격리된 Unity 프로젝트 복사본에 덮어쓰고 Unity Editor에서 임포트한 후 `Battle.unity`를 포함하는 Windows Development Player를 빌드한다. 프로젝트 버전이 달라 지문이 맞지 않으면 `unity-hooks.patch`의 해당 위치를 현재 코드와 대조한 뒤 `hook-sources.json`을 갱신한다. 원본 프로젝트는 그대로 유지한다.
3. 두 피어를 같은 `P1VAL-NEPTUNE-W079-<12자리 16진수>` 방에 `dev-host`와 `dev-client`로 입장시킨다. 이 계측기는 `-env=local`, `-apiBaseUrl=http://127.0.0.1:18168/api`, `-batchmode`, `-nographics`, `-planetPairSurvey`, `-planetSurvey198`, `-pressureTrace8` 및 환경 변수 `MYDEFENSE_QA_MUTE=1`을 사용한다. 두 피어의 `-logFile`은 같은 **새 방 폴더** 아래의 절대 경로 `host.log`와 `client.log`로 지정한다. `session.json`의 `session` 값은 실제 방 이름이어야 한다.
4. 같은 QA 빌드에서 기본 스트림 모드와 양쪽 `-qaPressureTraceMemory` 모드를 번갈아 비교한다. 저프레임 시험은 Client만 `-qaPressureClientFps=15`로 실행한다. 메모리 모드는 65,536행을 미리 할당해 종료 때 쓴다. 초과·저장 실패는 해당 방을 무효로 처리한다. 두 모드 모두 `gate_drained`까지를 비교한다.
5. 메모리 모드 완료 후 `python -B scripts/qa/battle-hit-trace/ValidateResult.py --pair <방 폴더>`로 종료 장부를 검사한다. 별도의 재접속 시험에는 양 피어에 `-qaPressureRejoin`을 주고 검사기에 `--rejoin`을 추가한다. 이때 Client의 새 Runner, 양 피어의 완료 마커, 최종 48칸의 일치까지 검사한다.

오프라인 재생의 성공은 기록을 보존했음을 뜻한다. 프레임 시간과 명중 연출률 개선 여부는 동일 조건에서 실행한 새 두 피어의 로그로 판정한다.

빌드한 계측 Player를 `$traceBuild`로 지정하면 두 창 실행기가 위의 옵션과 피어별 출력 경로를 설정해 준다. 실행마다 주 체크아웃의 `_localbuild/P2Validation/BattlePairRuns` 아래에 새 방 폴더를 만든다.

```powershell
.\scripts\Start-BattlePair.ps1 -Build $traceBuild -TraceMode Stream -Client15
.\scripts\Start-BattlePair.ps1 -Build $traceBuild -TraceMode Memory -Client15
```

복귀 비교에는 `-Rejoin`을 추가한다. 일반 두 창으로 돌아갈 때는 일반 개발 빌드를 다시 `-Build`로 지정한다.

## W079 프레임별 비용

두 피어는 각자 198개체의 준비를 확인한 뒤 `gate_crowdready`를 쓰기 직전에 측정을 시작한다. 양쪽 `gate_drained`를 확인하면 프레임 계측을 중단하고 `host-costs.csv`와 `client-costs.csv`를 각자의 완료 장부보다 먼저 닫는다. 재접속, 결과 파일 출력, 보드 준비 시간은 측정에 포함되지 않는다. 두 모드에서 같은 구간을 비교할 때는 각 피어의 이벤트 파일에서 `gate_crowdready`와 `gate_drained`가 기록된 프레임을 찾고, 그 사이에서 전투와 입력 중지 후 대기를 구분한다.

| 열 | 해석 |
|---|---|
| `frame` | 해당 프로세스의 Unity `Time.frameCount`. 같은 피어의 이벤트와 연결한다. |
| `startMs` | 프레임에서 처음 관측한 계측 지점의 `Stopwatch.GetTimestamp()`를 밀리초로 변환한 값. 벽시계나 방 입장 이후 시간은 아니다. |
| `gc` | 첫 관측 시점의 `GC.CollectionCount(0)` 누계. 구간별 횟수는 차분으로 계산한다. |
| `warnings`, `shortProjectiles` | 메인 스레드 경고 수와 그중 동일 틱 스폰·소멸 문구가 포함된 경고 수. 고유 투사체 수와 다를 수 있다. |
| `Simulation`, `Render` | Fusion의 NetworkRunnerUpdate 및 NetworkRunnerRender 실행 시간. 전체 Unity 프레임이나 GPU 렌더 시간을 뜻하지 않는다. |
| `Despawn`, `Artwork` | 몬스터의 네트워크 소멸 처리와 해당 시각 요소 해제 처리 |
| `Release`, `Acquire` | Fusion 기본 오브젝트 제공자의 반환 및 프리팹 획득 처리 |
| `Trace` | 이벤트 기록기의 Log 호출 시간. 메모리 모드의 최종 CSV 저장은 측정 종료 후 실행한다. |

마지막 네 줄의 각 이름에는 `Ms`와 `Calls`가 순서대로 붙는다. 한 프레임 안에서 같은 구간의 총 밀리초와 호출 횟수를 저장한다. **중첩된 구간의 시간을 더하지 않는다.** 예를 들어 Simulation 안에서 Despawn이 일어나고 그 안에서 Artwork가 실행되면 바깥쪽 시간에 안쪽 시간이 포함된다. 측정값은 실제 경과 시간이므로 스레드 대기도 포함할 수 있다.

프레임 간격은 같은 파일에서 연속한 프레임 번호의 `startMs` 차이로 근사한다. 첫 프레임과 마지막 프레임은 일부만 측정될 수 있다. 서로 다른 피어의 프레임 번호나 Stopwatch 원점을 직접 비교하지 않는다. 피어 간 이벤트 정렬에는 기존 `*-events.csv`의 QPC와 `*-projection.txt`의 주파수를 사용한다.

피어당 최대 65,536프레임의 값 타입 버퍼를 한 번 할당한다. 기록 누락이나 용량 초과, 저장 실패가 발생하면 해당 방을 제외한다. 종료할 때는 현재 PlayerLoop에서 계측용 래퍼와 로그 이벤트만 해제한다. 이 절차는 격리된 Development 오버레이용이며 Unity Profiler 캡처를 켜지 않는다.

### 명중과 제거 프레임 대조

두 프로세스가 모두 끝난 뒤 아래 명령에 실행기가 출력한 방 폴더를 지정한다. 한 PC에서 실행한 기본 W079 시험에 사용한다.

```powershell
python -B scripts/qa/battle-hit-trace/AnalyzeFrames.py $runFolder
```

분석기는 Host가 승인한 공격과 실제 피해 장부의 공격 ID·대상을 먼저 대조한다. 이후 각 피어에서 수신, 표시, 명중 연출 호출까지 확인한다. 마지막 단계는 일반 명중과 명중만 재생한 경로를 합쳐 한 번으로 센다. 화면에 실제로 그려진 픽셀은 검사하지 않는다.

출력 JSON의 `missingShots`는 단계별로 누락된 공격 ID다. 누락, 중복, 대상 바뀜, 잘린 결과는 종료 코드가 0이 아니다. `removals`는 198마리가 제거된 프레임만 모은 값이다. `elapsedMs`는 해당 프레임의 간격 합계이며, `inclusiveMs`는 각 처리 구간의 누적 시간이다. `peak.elapsed`는 제거가 발생한 최장 프레임의 밀리초다.

### Fusion 단계별 측정과 두 창용 플레이어 빌드

평소 쓰는 Unity 프로젝트를 닫거나 SDK 파일을 교체할 필요가 없다. 다음 명령은 이 체크아웃의 현재 Client와 contracts를 새 경로에 복사한다. 복사본에서만 Fusion의 공식 모드 전환 명령을 실행하고 Battle.unity 단독 Windows Development 빌드를 만든다. 여기서 Release는 Fusion 라이브러리의 종류를 가리킨다. Unity의 Development 옵션은 계속 켜져 있다.

```powershell
$unity = 'C:/Program Files/Unity/Hub/Editor/6000.3.4f1/Editor/Unity.exe'
$common = (Get-Item -Force -LiteralPath (git rev-parse --path-format=absolute --git-common-dir)).Parent.FullName
$qa = Join-Path $common '_localbuild/P2Validation'
$out = Join-Path $qa ('W079-' + [guid]::NewGuid().ToString('N'))
python -B scripts/qa/battle-hit-trace/build_fusion_player.py --unity $unity --output $out --mode Release --trace
if ($LASTEXITCODE -ne 0) { throw '빌드 로그를 확인하세요.' }
$traceBuild = Join-Path $out 'player'
.\scripts\Start-BattlePair.ps1 -Build $traceBuild -TraceMode Memory -Client15
```

- 새 폴더를 지정한다. Unity 첫 임포트와 패키지 해석에 시간이 걸릴 수 있다. 전환 로그는 `switch.log`, 빌드 로그는 `build.log`다. 복사본이 이미 해당 모드이면 전환은 생략한다.
- 비교할 때는 새 출력 경로에서 `--mode Debug`로 반복한다. 각 모드의 Runtime, Realtime, Log, Common, Sockets 파일 5개가 SDK 원본과 일치해야 한다. 설치·실행 전에 검증할 때는 실행기에 `-CheckOnly`를 추가한다.
- 로컬 Spring 초기화가 평소보다 오래 걸리면 실행기에 `-ServerReadySeconds 240`을 추가할 수 있다. 기본값은 90초, 허용 범위는 30~300초다. 이 옵션은 서버 시작 대기에만 적용된다. 준비 신호와 프로세스 및 포트 검증, 전투 시간은 유지한다.
- 일반 두 창으로 직접 플레이하려면 **새 출력 경로에서 --trace를 생략**해 다시 빌드하고 `.\scripts\Start-BattlePair.ps1 -Build (Join-Path $out 'player')`를 사용한다. 계측 빌드와 일반 빌드는 실행기에서 서로 바꿔 쓸 수 없다.
- 검증용 빌드 폴더에는 로컬 프로젝트의 복사본이 있다. 전체 폴더를 배포하거나 Git에 올리지 않는다.

새 실행기로 계측한 방은 실행 직전 고정 플레이어에 설치된 Fusion DLL 5개의 SHA-256을 `session.json`의 `fusionSha256`에 기록한다. 아래 명령은 해당 방의 영수증을 현재 SDK와 대조한다. 영수증이 없는 예전 방에는 `--expect-fusion`을 사용할 수 없다. 저장된 해시는 로컬 재현을 위한 정보다.

```powershell
python -B scripts/qa/battle-hit-trace/AnalyzeFrames.py $runFolder --require-phases --expect-fusion Release
```

`client-phases.csv`의 `frame`을 같은 Client의 `client-costs.csv`와 일대일로 연결한다. 틱 묶음별로 재시뮬레이션과 일반 진행의 시간·호출 수·틱 수를 기록한다. 예측 상태 복원과 원격 프리팹 갱신에는 시간과 호출 수를 기록한다. 원격 프리팹 갱신은 앞의 틱 묶음에 포함될 수 있어 합산하지 않는다. 재시뮬레이션이 없는 프레임은 유효하다. 제거가 발생한 프레임에서 일반 진행 또는 원격 프리팹 콜백이 누락되거나 시작·종료가 짝을 이루지 않으면 분석에 실패한다.

`client.phases.peakFrame`은 가장 긴 제거 프레임, `largestRemovalBatch`는 가장 많은 몬스터가 제거된 첫 프레임이다. `removalFrames`는 제거 프레임에서만 누적하며, `unobservedInCapture`에는 전체 구간에 호출이 없던 단계를 표시한다. `removalDelayMs`는 양쪽의 동일한 runtime ID와 NetworkId에 대해 Host 제거 기록부터 Client 제거 기록까지의 QPC 차이다. 한 Windows PC에서만 사용한다. p50과 p95는 오름차순에서 각각 50%, 95%에 도달하는 첫 표본이다. 네트워크 전송과 Client 처리·대기가 모두 들어가며 통신 지연만을 뜻하지 않는다.

## 그래픽 창에서 W079 측정하기

Windows의 고정 플레이어와 로컬 서버를 먼저 준비한다. 위에서 사용한 `$qa`와 `$unity`가 필요하다. 이 모드는 별도 폴더에 복제한 Development 플레이어에서만 사용할 수 있다. 두 창의 게임 오디오 출력만 0으로 설정한다. 다른 앱과 Windows 음량, 실제 소스의 효과음과 배경음은 유지한다.

```powershell
$window = Join-Path $qa ('window-' + [guid]::NewGuid().ToString('N'))
python -B scripts/qa/battle-hit-trace/build_fusion_player.py --unity $unity --output $window --mode Release --window-probe
if ($LASTEXITCODE -ne 0) { throw '윈도우 계측 빌드 실패' }
$player = Join-Path $window 'player'
.\scripts\Start-BattlePair.ps1 -Build $player -WindowProbe -WindowRun -WindowCapture -ServerReadySeconds 240
```

**실행 방법**

- 위 명령은 두 창이 각각 자신의 보드에 개발용 신화 유닛 ID 29~32를 순서대로 6세트씩 요청한다. 두 창 모두 48칸 배치를 확인해야 Host가 W079를 시작한다. 양쪽에서 79웨이브 클리어, 웨이브 종료, 남은 몬스터 0을 확인하면 자동 종료한다. 그래픽 검증을 위해 테스트 DB와 P1VAL을 사용한다. 정산은 비활성이다.
- 캡처 사용 시 각 창에서 첫 몬스터 관측 후 약 7초 및 21초에 Unity 게임 화면만 저장한다. 프레임 비교용으로 같은 명령에서 `-WindowCapture`를 빼고 별도 방에서 재실행한다. 캡처와 인코딩 비용이 성능에 영향을 줄 수 있다.
- 직접 검증하려면 `-WindowRun`과 `-WindowCapture`를 모두 뺀다. 각 창에서 **Show P1 Fixture**로 유닛을 배치하고 Host의 **Start P1 Wave 079**로 시작한다. 완료 후 두 창을 정상 종료한다. 수동 모드는 스스로 유닛이나 웨이브를 준비하지 않는다.
- 일반 전투 빌드, `--trace`로 만든 화면 없는 스트레스 빌드, `--window-probe` 빌드는 각각 별도다. 창 측정에서는 `-TraceMode Memory`, `-TraceMode Stream`, `-Client15`, `-Rejoin`을 사용하지 않는다. 실행기가 기본 JAR을 찾지 못하면 검증한 로컬 서버 JAR을 `-ServerJar`로 지정한다.

실행기가 출력한 방 폴더를 `$runFolder`로 지정한다. 두 플레이어가 종료된 후 아래 명령을 실행한다.

```powershell
python -B scripts/qa/battle-hit-trace/AnalyzeWindows.py $runFolder --expect-fusion Release
```

분석기는 양쪽 CSV와 종료 기록을 대조한다. 자동 모드에서는 준비·클리어 기록과 24칸씩의 유닛 수를 확인하고, 캡처 요청 시 파일 형식과 해상도도 확인한다. 실제 외형과 UI 겹침은 PNG를 열어서 확인한다.

- `observedWave`는 첫 몬스터 관측부터 마지막 생존 프레임 직후까지이며 스폰 사이 공백을 포함한다. `combat`은 연속한 두 LateUpdate에서 모두 해당 웨이브가 RUNNING이고 한 마리 이상 살아 있던 간격이다. p95는 오름차순에서 95%에 도달하는 첫 표본이다. `exitFrames`는 이 조건에서 벗어난 직후의 프레임 간격이며 일시적으로 양쪽 모두 몬스터가 없는 경우도 포함한다. 사망체의 Fade 이후 네트워크 객체 반환 시점은 별도 계측을 참고한다.
- `fps`는 관측한 Unity 프레임 간격 수, `renderedFps`는 Unity 렌더 프레임 수 증가량을 관측 초로 나눈 값이다. 모니터 표시, GPU 단독 소요 시간 및 실제 체감과는 구분한다. `focused`와 `background`는 Unity의 Application.isFocused가 해당 간격 양끝에서 같은 경우만 집계한다. 관찰하지 못한 구간은 null이다.
- 보드 유닛 수는 250ms 간격으로 읽는다. CSV는 약 1초마다 또는 버퍼가 찼을 때 기록한다. 분석에 실패한 방, 캡처 부하가 있는 방, 수동으로 중단한 방은 완주한 비교 표본과 구별한다.

### W079 긴 프레임의 구간별 시간

위 `--window-probe` 빌드로 대조 방과 계측 방을 순서대로 실행한다. 창을 닫거나 최소화하지 않는다. 각 방이 끝나면 실행기가 출력한 경로에 동일한 `AnalyzeWindows.py` 명령을 적용한다.

```powershell
.\scripts\Start-BattlePair.ps1 -Build $player -WindowProbe -WindowRun -Map NEPTUNE -Wave 79 -ServerReadySeconds 240
.\scripts\Start-BattlePair.ps1 -Build $player -WindowProbe -WindowRun -WindowTiming -Map NEPTUNE -Wave 79 -ServerReadySeconds 240
```

`-WindowTiming`은 자동 실행에서만 켤 수 있고 `-WindowCapture`와 함께 사용할 수 없다. Windows 플레이어가 방과 권한을 확인한 뒤 PlayerLoop의 일곱 구간 앞뒤에 측정용 콜백을 삽입한다. 전투 중에는 최대 65,536개 프레임을 메모리에 보관하고 종료할 때 각 창의 `*-window-timing.csv`를 쓴다. 분석기는 일반 프레임 CSV와 행을 하나씩 맞춘다. 전투 구간에 빠진 콜백이 있거나 시간 합이 프레임 간격을 초과하면 실패한다.

- 한 행은 이전 LateUpdate부터 그 행의 LateUpdate까지다. 앞 프레임의 PostLateUpdate와 다음 프레임의 TimeUpdate가 함께 들어갈 수 있다. `timing`은 `observedWave`와 같은 범위다. `slow`는 250ms 이상 간격의 합계, `longest`는 최장 5건이다. 각 간격 전후의 Fusion 틱, 두 필드의 생존 수, 포커스는 `before`와 `after`에서 확인한다. 두 표본 사이의 개별 사망이나 네트워크 객체 반환은 이 값으로 판별할 수 없다.
- `stageMs`의 순서대로 `wait`는 화면 전환 대기와 엔진 시간 갱신, `finish`와 `present`는 렌더 마감과 화면 제출, `fusionUpdate`와 `fusionRender`는 Fusion 시뮬레이션과 표시 동기화, `scripts`는 ScriptRunBehaviourUpdate, `renderers`는 UpdateAllRenderers다. 소요 시간에는 스레드 대기도 포함된다. `other`에는 그 밖의 처리와 계측 비용이 남는다. GC 횟수는 수집 시간이나 지연의 원인을 뜻하지 않는다.
- `cpuPercent`는 Windows 누적 시간의 차이로 구한다. `systemBusy`는 시스템 전체 시간 중 유휴 시간을 뺀 비율, `playerOfSystem`은 해당 창의 프로세스가 전체 CPU 용량에서 차지한 비율, `mainOfElapsed`는 해당 창의 메인 스레드 CPU 시간과 경과 시간의 비율이다. 같은 PC에서 두 번 관측한 시스템 부하는 더하지 않는다. `windows`는 프레임을 나누지 않고 1초 이상 모은 구간이다. 1초 미만 꼬리는 직전 구간에 합친다. 부하와 지연이 함께 나타나는지 살펴보는 보조 자료로 쓴다.
- 새 창 빌드는 QA 복사본의 `BattleRunnerLifecycle.cs`에서 `-WindowTiming`일 때만 `WindowMonsterProvider`를 사용한다. 기존 Fusion 제공자의 몬스터 `ReleaseInstance` 호출 시작·종료 시각을 `monsterReturns` 열에 `시작/종료|시작/종료` 형식으로 저장한다. 기준은 창 CSV의 `startMs`와 같은 Stopwatch 밀리초다. Unity의 실제 메모리 해제 완료 시각이나 HP 0 도달 시각과는 다르다. 반환 시간은 기존 프레임 시간에 포함된다.
- `timing.monsterReturns`는 웨이브 관측 구간, 250ms 이상 구간, 관측 종료 뒤의 반환 건수·프레임 수·소요 시간을 구분한다. `timing.longest`의 `returnStartOffsetsMs`는 각 간격 시작부터 반환 호출까지의 시간이다. `mainCpuMs`와 `waitMainCpuMs`는 각각 해당 간격 전체와 `wait` 내부에서 메인 스레드가 사용한 CPU 시간이다. Windows 스레드 시간은 일정 단위로 갱신되므로 단일 간격의 경과 시간에서 CPU 시간을 빼서 정확한 대기 시간으로 해석하지 않는다. 이전 CSV에는 새 수치가 표시되지 않는다.
