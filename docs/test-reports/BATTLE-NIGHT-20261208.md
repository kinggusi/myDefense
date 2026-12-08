# 12월 8일 Battle 작업 보고서

2026년 12월 8일 23:00 KST 작성 시작 · 23:30 종료 확인 · `feature/battle-lab-integration-20261203` · 기준 커밋 `2990222` 이후 개인 브랜치 작업

해왕성에서 Host와 Client가 80웨이브를 두 번 완주했다. 두 판 모두 같은 권위 틱에서 비교한 몬스터 HP가 일치했고, 같은 정산을 다시 보내도 보상이 한 번만 지급됐다. 몬스터 제거가 몰린 구간에서는 Client의 긴 프레임과 명중 연출 지연이 함께 관측됐다.

## 전투에서 고친 부분

| 상황 | 변경과 검증 결과 |
|---|---|
| 몬스터를 처치한 공격의 명중 효과 | 피해 적용 전에 권위 피격 위치를 보관한다. 대상이 막 제거돼도 같은 방·같은 몬스터의 명중을 원래 Lane에 한 번 표시한다. W009 양쪽 Lane 4건과 W010 공용 보스 1건이 통과했다. 만료시킨 2건은 재생되지 않았다. |
| 같은 Lane의 몬스터 외형이 생성 순서와 다르게 준비됨 | 개별 몬스터의 출현과 Lane 공용 포탈의 시작 시각을 따로 처리한다. W079 정규 몬스터 120마리에 부하 시험용 78마리를 추가하고 외형 준비 시점을 늦췄다. 역순 12쌍에서 포탈이 최대 231ms 되감길 상황을 막았다. 양쪽 모두 몸체 198개를 받았다. 포탈 효과는 Host 198개, Client 184개였고 14개는 350ms의 재생 기한을 넘겼다. |
| 전투 중 같은 방에 재접속 | 새 Fusion Runner에서 양쪽 보드 48칸을 복구하고 Client의 0번·23번 자리 교환을 확인했다. 별도 포탈 시험에서는 기존 몬스터 6마리의 몸체를 복원했고, 옛 포탈 재생 0건, 이후 신규 포탈 12/12건이었다. |

[명중·재접속 재현 절차](BATTLE-HIT-DELIVERY-20261208.md) · [포탈 역순 원자료][portal] · [포탈 재접속 원자료][rejoin]

명중 위치와 수명 처리는 [BattleProjectileSpawner.cs](../../Client/Assets/Scripts/Battle/Combat/BattleProjectileSpawner.cs)와 [BattleMonsterNetworkState.cs](../../Client/Assets/Scripts/Battle/Monsters/BattleMonsterNetworkState.cs)에 있다. Lane별 포탈 처리와 회귀 케이스는 [BattleMonsterPresentationCoordinator.cs](../../Client/Assets/Scripts/Battle/Presentation/BattleMonsterPresentationCoordinator.cs)와 [BattleMonsterPresentationTests.cs](../../Client/Assets/Editor/Tests/BattleMonsterPresentationTests.cs)에서 확인할 수 있다.

## 실제 두 플레이어의 장시간 전투

한 PC에서 그래픽 출력을 끈 Windows 플레이어 두 개를 비공개 Fusion 방에 연결했다. 각 플레이어는 빈 보드와 테스트용 100,000G로 시작해 실제 납치·합성·인젝터·신화 선택·강화 명령을 사용했다. 정산은 루프백 Spring/H2에 제출했다. 두 완주는 마지막 포탈 순서 수정 전 빌드로 진행했다. 최종본과 다른 Unity 입력은 포탈 처리 코드와 해당 테스트 두 파일이다. 최종 포탈 변경은 위의 두 짧은 실전 시험과 아래 최종 빌드에서 검증했다.

| 측정 | 1차 완주 | 2차 완주 |
|---|---:|---:|
| 결과 / Host 경과 | W080 CLEARED / 49분 54초 | W080 CLEARED / 50분 58초 |
| 두 피어에서 같은 틱의 HP 대조 | 1,280마리 · 8,157쌍 | 1,250마리 · 5,082쌍 |
| HP 최대 차이 / 대조한 보스 | 0 / 8마리 | 0 / 8마리 |
| 고유 처치 / 보스 / 지원 처치 | 5,096 / 8 / 4 | 5,096 / 8 / 4 |
| 팀 처치 골드 / 마지막 잔존 몬스터 | 126,040 / 0 | 126,040 / 0 |
| 참가자 이탈 / 정산 재시도 중복 지급 | 0 / 0 | 0 / 0 |

두 판 각각 최초 제출은 `ACCEPTED`, 같은 본문 재전송은 `alreadyProcessed=true`였다. 독립적으로 재계산한 SHA-256이 각 Unity 정산 본문의 해시와 일치했고 개발 세션의 영구 Quest 증가량은 0이었다. Host·Client·Spring 로그에서 이전에 제보된 `Attack snapshot load failed`도 재현되지 않았다. [1차 전투 대조][run1] · [1차 정산][settle1] · [2차 전투 대조][run2] · [2차 정산][settle2] · [로그 검사][errors]

### 프레임과 명중 효과

2차에서 Host 60 FPS, Client 15 FPS를 요청했지만 전체 평균은 **44.24 / 12.23 FPS**였다. Fusion 시뮬레이션은 두 피어 모두 초당 약 64틱을 유지했다. 가장 느린 W001~019는 **33.79 / 9.80 FPS**였고 두 피어 모두 10초 구간 40개 중 목표 ±10%에 든 구간이 없었다. 1차는 프레임 개수를 기록하지 않아 평균 FPS를 계산할 수 없다. 이 수치는 동일 PC의 플레이어 루프 측정이며 휴대폰 화면 FPS와 실제 2PC 체감은 별도 확인이 필요하다. [구간별 측정][phases]

별도의 짧은 두 방에서 같은 W003~009 구간을 약 110초씩 비교했다. 양쪽 수직동기화를 켠 방은 **58.71 / 14.82 FPS**, Client만 끈 방은 **38.65 / 12.00 FPS**였다. 설정이 같았던 Host도 함께 느려졌고 조건당 1회여서 수직동기화의 영향은 확정할 수 없다. [두 방 비교][vsync]

최종 W079 부하 시험에서 승인된 명중 **753건 전부**가 피해 장부와 Client RPC에 있었고 Client의 연출 함수는 **630건** 실행됐다. 생략한 123건 중 104건은 제거 위치 보관 기한 400ms, 19건은 서버 틱 기준 유효 시간 2초를 넘겼다. Host 승인부터 Client 수신까지 2초가 넘은 260건 모두 Client가 같은 프레임에서 1초 이상 머문 구간과 겹쳤다. 특히 긴 프레임 3개에서는 첫 명중 RPC 전에 각각 51·22·35마리의 제거 통지를 처리했다. 여러 명중이 같은 프레임에 걸친 결과이며 Fusion 처리·외형 정리·검증 로그 각각의 비용은 아직 분리되지 않았다. [공격 ID별 대조][hits] · [프레임 시각 대조][stalls]

세 프레임에서 QA 로그는 1,968행을 동기 기록했다. 버퍼를 명시적으로 비운 31회의 소요 시간은 모두 합해도 120ms 이하였다. 다른 행의 문자열 생성·버퍼 쓰기·메모리 회수 시간은 별도다. 이 QA 로거는 배포용과 일반 개발용 빌드에 들어 있지 않다. [로그 비용 검산][flush]

23시 이후에는 전투 중 이벤트를 메모리에 모아 종료 후 파일로 쓰는 비교용 QA 로거를 준비했다. 기록된 Host 11,331행과 Client 7,887행을 새 로거로 재생한 결과, 시각을 포함한 16개 열의 순서와 결과 파일의 SHA-256이 양쪽 모두 원본과 일치했다. 단위 테스트 17/17과 CSV·두 피어 결과 판정 24/24가 통과했다. 일반 부하 시험은 두 피어의 같은 방·완료 기록을 요구하며, 재접속 시험은 양쪽의 복귀 완료와 48칸 일치도 확인한다. 새 로거로 두 플레이어의 실제 프레임 시간을 측정하는 비교는 다음 실행에 남아 있다. [계측기 검증 결과][buffer]

## 자동 테스트와 빌드

| 검사 | 결과 |
|---|---|
| 최종 Battle 집중 EditMode | **91/91 통과** |
| 전체 Unity EditMode | **1,289/1,291 통과**. 기존 BalanceLab 2건과 동일한 실패, 신규 실패 0건 |
| Windows 개발용·일반 빌드 | 모두 성공. 현재 개인 브랜치 Unity 입력 7,430개가 최종 테스트·두 빌드의 입력과 일치 |
| 일반 빌드의 씬·계측 코드 | 전투 씬은 `Battle.unity` 하나. 확인한 개발 전용 13개와 QA 계측 14개 포함 0건 |
| 오디오 | 두 빌드 모두 배경음 1개·효과음 17개 포함. 18개 각각 압축 오디오 데이터 해시 일치 |
| 고정 경로 설치 도구 | **20/20 통과**. 실제 개발 빌드 설치 후 데이터 269개가 원본과 일치. 같은 빌드를 다시 적용해 실행 파일·설치 기록·백업 목록이 동일함을 확인 |

23:08에 기존 실패 2건만 새 격리 Editor에서 실행했다. `BalanceLabPlaySmokeTests.RealProjectilesDealDamageAcrossFreshRepeatedSessions`는 새 전투를 세 번 시작하고 투사체 피해·DPS·정리까지 통과했다. 전체 실행에서 어떤 선행 테스트가 씬을 변경한 상태로 남기는지는 아직 확인되지 않았다. `BalanceLabTests.LabUiLongUnbrokenPathsWrapWithoutLosingCharacters`는 줄바꿈 함수를 호출하기 전 `new GUIStyle(EditorStyles.label)`에서 같은 예외가 재현됐다. 이 재검사 결과는 **1/2**다. 원래 전체 결과는 위 표에 유지했다. 격리 프로젝트의 출력 게인만 0으로 설정하고 테스트 직후 원본 파일의 바이트와 해시를 복원했다. [전체 테스트 대조][suite] · [단독 재현 결과][lab] · [일반 빌드 검사][build] · [음원 대조][audio] · [설치 파일 대조][install]

투사체 시험이 전체에서만 실패한 이유를 좁히려고 실행 순서를 두 차례 고정했다. 전체 실행에서 바로 앞에 있던 웨이브 버튼 검증을 먼저 실행한 경우 **2/2**, 더 앞에서 씬 오브젝트를 생성하는 행성 어댑터 검증을 먼저 실행한 경우도 **2/2**였다. 어느 쪽도 단독으로 오류를 재현하지 못했다. 23:15에 마지막 QA Editor를 종료하고 음량 파일 복원을 확인했다. [버튼→투사체 결과][prev] · [행성 어댑터→투사체 결과][adapter]

## Windows 방화벽과 테스트 음량

- 전투 쌍 실행 파일을 `C:\myDefense\_localbuild\P2Validation\BattlePairRuntime\Client.exe`로 고정했다. 이 실행 파일에 대해 공용·개인 프로필의 TCP·UDP 인바운드 규칙 두 개가 현재 적용 및 영구 저장된 상태를 확인했다. 다음 검증에서도 같은 실행 경로를 사용한다. [방화벽 규칙][firewall] · [고정 경로 설치 도구](../../scripts/Install-BattlePairBuild.ps1)
- 음소거 요청 후 실행한 QA 플레이어는 첫 출력 전에 게인을 0으로 설정했고, 해당 Windows 앱 오디오 세션이 음소거 상태임을 확인했다. 별도로 실행한 무음 대조 앱은 원래 볼륨과 음소거 설정을 유지했다. 게임 음원은 그대로 보관했다. [실제 플레이어 믹서 기록][mixer] · [대조 앱 검사][mute]
- 다음에 두 창을 직접 열 때는 [전투 실행 스크립트][launcher]를 사용한다. 기본 W079, `-Wave 9`, `-Wave 10`을 지원한다. Host 창의 `Start P1 Wave`로 웨이브를 시작한다.

23:30:00에 음소거 감시가 종료됐다. 23:30:23에 고정 경로 게임과 QA Unity Editor가 각각 0개, 전용 포트 18167·18168의 수신 대기도 0개임을 확인했다. 두 방화벽 허용 규칙은 현재 적용 및 영구 저장 상태를 유지했다. 작업은 개인 브랜치에 보관했고 이번 실행에서 커밋·푸시·병합은 하지 않았다. [종료 확인 기록][closeout]

## 다음 작업 순서

1. **Client 몬스터 일괄 제거 비용 측정.** 기존 W079·48칸·198마리 조건에서 Fusion 적용, 몬스터 외형 해제, QA 로그 쓰기를 따로 계측하고 같은 공격 ID의 승인·수신·연출을 대조한다. W001~019에서도 양쪽 프레임 시간을 함께 수집한다.
2. **실험실 기존 실패 2건을 User/System과 점검.** 저장되지 않은 씬에서의 테스트 시작 조건과 긴 경로 텍스트 테스트의 Editor 스타일 초기화 순서를 확인한다.
3. **레전더리→신화 해금 후보 계약 확정.** 현재 후보는 공통 목록에서 뽑힌다. 참가자별 신뢰 가능한 해금 목록과 서로 다른 후보가 3개 미만일 때의 첫 선택·리롤 정책이 필요하다.
4. **두 기기 실플레이 인수.** 다른 PC 두 대에서 호환 빌드 매칭·재접속·명중 연출을 확인하고 휴대폰에서 프레임·가독성을 확인한다. 신구 명중 RPC 호환과 운영 인증·매치메이킹 E2E도 남아 있다.

계측을 재현할 때는 [저장소의 QA 소스와 실행 방법](../../scripts/qa/battle-hit-trace/README.md)을 사용한다. 아래 원자료 링크는 이 개발 PC의 `_localbuild/P2Validation/BattleFollowup_20261208` 기록을 가리킨다.

[portal]: ../../../../P2Validation/BattleFollowup_20261208/pressure/runs/portal-final-reversed/NEPTUNE/final-portal-evidence.json
[rejoin]: ../../../../P2Validation/BattleFollowup_20261208/pressure/runs/portal-final-resume/NEPTUNE/final-portal-evidence.json
[run1]: ../../../../P2Validation/BattleFollowup_20261208/fullmatch/runs/BATTLE-DEC08-92d34fd658c2/strict-two-peer.json
[settle1]: ../../../../P2Validation/BattleFollowup_20261208/fullmatch/runs/BATTLE-DEC08-92d34fd658c2/summary-check.json
[run2]: ../../../../P2Validation/BattleFollowup_20261208/fullmatch-15fps/runs/BATTLE-DEC08-531197fc9000/strict-two-peer.json
[settle2]: ../../../../P2Validation/BattleFollowup_20261208/fullmatch-15fps/runs/BATTLE-DEC08-531197fc9000/summary-check.json
[errors]: ../../../../P2Validation/BattleFollowup_20261208/fullmatch-error-scan.json
[phases]: ../../../../P2Validation/BattleFollowup_20261208/fullmatch-15fps/phase-comparison.json
[vsync]: ../../../../P2Validation/BattleFollowup_20261208/frame-vsync/comparison.json
[hits]: ../../../../P2Validation/BattleFollowup_20261208/pressure/runs/portal-final-reversed/NEPTUNE/hit-delivery-audit.json
[stalls]: ../../../../P2Validation/BattleFollowup_20261208/pressure/runs/portal-final-reversed/NEPTUNE/frame-stall-correlation.json
[flush]: ../../../../P2Validation/BattleFollowup_20261208/pressure/runs/portal-final-reversed/NEPTUNE/trace-flush-audit.json
[buffer]: ../../../../P2Validation/BattleFollowup_20261208/trace-buffer-comparison/latest-validation.json
[suite]: ../../../../P2Validation/BattleFollowup_20261208/regression/final-full/comparison.json
[lab]: ../../../../P2Validation/BattleFollowup_20261208/regression/balance-lab-isolated-gain0/evidence.json
[prev]: ../../../../P2Validation/BattleFollowup_20261208/regression/balance-lab-predecessor-gain0/results.xml
[adapter]: ../../../../P2Validation/BattleFollowup_20261208/regression/balance-lab-adapter-gain0/results.xml
[build]: ../../../../P2Validation/BattleFollowup_20261208/regression/production-inspection.json
[audio]: ../../../../P2Validation/BattleFollowup_20261208/regression/packed-audio.json
[install]: ../../../../P2Validation/BattleFollowup_20261208/installed-clean-dev.json
[firewall]: ../../../../P2Validation/BattleFollowup_20261208/firewall-effective-and-persistent.json
[mute]: ../../../../P2Validation/BattleFollowup_20261208/quiet/mute-verification.json
[mixer]: ../../../../P2Validation/BattleFollowup_20261208/quiet/audio-mixer.tsv
[launcher]: ../../scripts/Start-BattlePair.ps1
[closeout]: ../../../../P2Validation/BattleFollowup_20261208/night-closeout.json
