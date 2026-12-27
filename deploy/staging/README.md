# Lightsail 스테이징 — Ubuntu 24.04 / Java 17 / MySQL 8

운영 배포가 아니다. dev 푸시 → Balance Sync → 서버 테스트 → 별도 러너의 MySQL 검증 →
검증된 JAR 두 개 업로드 → 서버에서 3분 간격으로 조회한다. SSH 22는 관리자 IP로
제한하며 Actions에 SSH 키·DB 비밀번호를 제공하지 않는다. TCP 3306, 8080은 로컬 전용이다.
공개 HTTPS·Nginx와 Unity 앱 배포는 별도 단계다.

## 스테이징 테스트 계정

게스트 로그인은 승인 전 403과 표시용 번호만 반환한다. 번호만 전달받고 복구 키·JWT는 수집하지 않는다.
승인 파일이 없거나 잘못되면 차단한다. CI의 MYDEFENSE_TESTERS_FILE 경로 재지정은 실서버에서 사용하지 않는다.
최초 한 번, 새 JAR 배포 후 기존 HTTPS 확인 전용 설정에서 검토한 이 디렉터리의 파일들로
`sudo bash install-testers.sh <인증서의 IPv4>`를 실행한다. Nginx auth_request가 필요하다.
이미 승인제를 설치한 서버는 같은 디렉터리에서 `sudo bash update-game-routes.sh <인증서의 IPv4>`로
기존 HTTPS 사이트만 교체한다. 설치 전 설정과 다르면 중단하며 변경 후 검사 실패 시 되돌린다.
GAME ROUTES READY는 Nginx 경로 검사 결과다. GAME API BUILD PENDING이면 새 JAR 배포 후
같은 명령을 다시 실행해 GAME API BUILD DETECTED를 확인한다. 이후 승인된 실기기로 검증한다.
SSH 제한·요청량 제한·승인 파일을 유지한다. 게스트 로그인과 토큰 갱신에서도 승인을 검사한다.
허용 대상은 로비·튜토리얼·경제·상점·유닛·행성·신화 배양·클랜·퀘스트·일일 현황·본인 정산 및
승인된 계정 간 매칭이다. 일일 입장·소탕은 개발용 결과 제출에 의존하므로 허용하지 않는다.
매칭은 양쪽 계정 승인을 재확인한다. 테스트 정산은 운영 전투 퀘스트·최고 웨이브에 반영하지 않는다.
구버전 앱에서 매칭을 쓸 수 없으므로 새 스테이징 APK를 기존 앱 위에 설치한다.
관리자는 신뢰한 기기에서 표시한 번호만 `sudo mydefense-testers approve` 프롬프트에 입력한다.
`sudo mydefense-testers list`로 조회, `sudo mydefense-testers revoke`로 차단한다.
차단은 이후 요청부터 적용되며 계정 삭제나 세션 폐기가 아니다. 재승인하면 유효한 이전 토큰도 동작한다.
테스트: `python3 -B deploy/staging/test_testers.py`, `python3 -B deploy/staging/test_game_routes.py`. 실서버에 smoke.py를 실행하지 않는다.

## 최초 설정

1. dev에 들어가는 코드는 서버에서 실행된다. dev 보호 및 PR 리뷰, 특히 워크플로와
   마이그레이션 변경 검토를 적용한다. GitHub Actions 변수 `STAGING_ENABLED=true`를
   설정한 뒤 dev에 변경을 병합한다. PR에서는 검증만 수행하며 산출물은 올리지 않는다.
   성공한 push의 산출물 보존 기간은 3일이다. 자동배포를 멈추려면 서버에서
   `sudo systemctl disable --now mydefense-pull.timer`를 사용한다. 진행 중인 작업은 별도 확인한다.
2. 서버에는 Java 17 JRE, 시스템 MySQL 8, Python 3, openssl, sudo가 필요하다.
   `/etc/mydefense/staging-db.env`는 root:root 600, 상위 디렉터리는 700으로 유지한다.
   기존 로컬 접속 전용 mydefense_app 계정은 mydefense_staging의 SELECT, INSERT,
   UPDATE, DELETE만 필요하다. DB_URL, DB_USERNAME, DB_PASSWORD는
   [설정 예시](../../server/config/application-staging.yml.example)를 따른다.
   첫 마이그레이션은 빈 DB에서만 실행한다. 이미 사용 중인 DB라면 백업 후 별도 이관을 검토한다.
3. 검토한 커밋의 이 디렉터리만 SSH로 서버에 복사하고 그 안에서
   `sudo bash install.sh` 실행. 최초 1회에 한해 별도 JWT 키와 마이그레이션 암호를
   생성한다. 기존 값을 덮어쓰지 않는다. 같은 이름의 DB 계정이 이미 있고 암호가 다르면
   중단한다. 기존 키와 DB 백업을 안전하게 보관한다. 이 설치는 자동 배포를 시작하지 않는다.
4. 해당 저장소만 선택한 만료 기한이 있는 GitHub fine-grained token
   (Actions: Read-only, 자동 부여되는 Metadata 이외 추가 권한 없음)을 준비한다.
   아래 명령은 터미널에 토큰을 표시하지 않는다. 토큰을 채팅이나 셸 명령 인자에 넣지 않는다.

```bash
sudo bash -c '
  set -eu
  umask 077
  read -rsp "GitHub Actions read token: " token </dev/tty
  echo
  test -n "$token"
  printf "GH_ACTIONS_TOKEN=%s\n" "$token" > /etc/mydefense/staging-github.env
'
sudo systemctl start mydefense-pull.service
sudo journalctl -u mydefense-pull -u mydefense-migrate -u mydefense -n 50 --no-pager
curl -fsS -o /dev/null -w "%{http_code}\n" http://127.0.0.1:8080/internal/ready
```

5. 로그에서 기대한 SHA의 Ready와 HTTP 200을 모두 확인한 후에만
   `sudo systemctl enable --now mydefense-pull.timer` 실행.
   Nginx에는 HTTPS에서 필요한 /api/ 경로만 전달하고 /internal/ready는 노출하지 않는다.
   staging과 local/dev를 함께 켜지 않는다. 개발자 로그인, 직접 전투 등록·임의 정산,
   모의 광고, 개발용 재화 지급과 내부 관리 경로는 외부에 열지 않는다.
   공개 접속 전에는 인증·테스트 사용자 범위·요청 제한을 따로 검증한다.

## 검증 및 복구

- `server`에서 `./gradlew test stagingRelease` 실행. build/staging/server.jar와
  staging-migrator.jar가 생성된다. `smoke.py`는 CI의 일회용 DB에서만 사용한다.
  기동, 비인증 차단, 게스트·JWT·상점, 2회 마이그레이션과 재시작 후 계정 유지를 검사한다.
- 배포자는 최신 dev push 성공 여부, 실행 회차·SHA 및 GitHub가 제공하는 ZIP digest와
  파일 목록을 확인한다. GitHub token, 마이그레이션 DB 계정, API 자격증명은 각각 별도
  서비스에 주입한다. 애플리케이션과 마이그레이션은 root가 아닌 서로 다른 동적 사용자로 실행한다.
- V1 적용 후 변경은 V2 이상 별도 SQL로 추가한다. 하위 호환 확장만 허용한다.
  실패 시 스키마 삭제나 자동 repair는 하지 않는다. MySQL DDL 일부가 반영될 수 있으므로
  이력·데이터·백업을 먼저 확인한다. 정상 서비스 전환 전에 마이그레이션이 실패하면
  기존 API는 건드리지 않는다. API 교체 시 짧은 중단이 발생한다.
- 기동 실패 시 이전 정상 JAR로 복원한다. 중단 상태(pending)는 다음 조회 때 먼저 복구한다.
  최초 배포에 이전 버전이 없으면 서비스를 중지한다. 실패한 같은 빌드는 격리되므로,
  원인 해소 후 dev push 워크플로 전체를 재실행하거나 새 dev 빌드를 만든다.
  격리본은 다음 성공 때 정리하며 실패가 반복되면 디스크와 로그를 확인한다.
- 설치 스크립트, 배포 코드, systemd 설정은 자동 교체하지 않는다. 변경 시 타이머를 끄고
  진행 중인 배포가 없는지 확인한 후 검토된 파일로 설치를 다시 실행한다.
- [워크플로 실행 조회](https://docs.github.com/en/rest/actions/workflow-runs) ·
  [아티팩트 권한 및 다운로드](https://docs.github.com/en/rest/actions/artifacts)
