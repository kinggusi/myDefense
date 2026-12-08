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
.\scripts\Start-BattlePair.ps1 -Build $build -Map NEPTUNE -Wave 9 -CheckOnly
.\scripts\Start-BattlePair.ps1 -Build $build -Map NEPTUNE -Wave 9
```

설치 기록이 있는 PC는 `-Build`를 생략할 수 있다. 필요하면 `-ServerJar`와 `-PhotonSettings`에 개발용 파일 경로를 지정한다. `-CheckOnly`는 전투 앱·게임 데이터·서버 JAR·로컬 Fusion 설정을 확인한 뒤 반환한다. 실제 실행은 전용 루프백 포트 18163에 매번 새 인메모리 H2 서버를 띄우고, Host와 Client의 밸런스 버전·해시를 확인한 다음 두 창을 연다. Host의 **Start P1 Wave**로 웨이브를 시작한다. 두 창을 닫으면 해당 실행의 서버도 종료한다. 포트를 다른 프로세스가 사용 중이면 스크립트가 중지된다. 기본 해상도는 390×844이며 `-Width`·`-Height`로 조정할 수 있다.

## 오프라인 검증

Windows에서 Python 3.9 이상과 .NET Framework 4.x C# 컴파일러로 실행한다. 저장소 루트에서 다음 명령은 게임·서버를 시작하지 않고 17개 기록기 동작과 24개 CSV·완료 판정을 검사한다. 결과는 새 임시 폴더에 저장한다.

```powershell
python -B scripts/qa/battle-hit-trace/run_checks.py
```

이전 방의 CSV를 재생할 때는 `--replay <기본 방 폴더>` 또는 `--rejoin-replay <재접속 방 폴더>`를 추가한다. 각 입력에는 `session.json`, 양쪽 `*-events.csv`, `*-done.txt`, `*-drained.txt`가 필요하다. 재접속 판정은 양쪽 `*-rejoin-restored.txt`와 `*-rejoin-done.txt`도 요구한다. 각 방의 처리 행 수, 16개 열의 순서, QPC, 파일 SHA-256을 출력한다. `--output`으로 새 결과 폴더를 지정할 수 있다. 원자료에는 기록하지 않는다.

## 실제 계측용 Development 빌드

1. 별도의 Unity 프로젝트 복사본과 **새 오버레이 출력 경로**를 준비한다. 아래 명령은 추적된 6개 전투 소스의 지문을 검사하고, 검사에 통과한 소스에만 계측을 더해 새 경로에 출력한다.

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
