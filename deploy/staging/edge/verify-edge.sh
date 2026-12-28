#!/usr/bin/env bash
# Run during first install, before the timer starts. No account changes.
set -euo pipefail
[[ $EUID == 0 ]] || exit 1
if systemctl is-active --quiet mydefense-traffic.timer; then
  echo 'Refusing to simulate a spike while monitoring is live' >&2
  exit 1
fi
status() {
  curl -q --noproxy '*' -sS --max-time 5 -o /dev/null -w '%{http_code}' \
    -H "X-Forwarded-For: 192.0.2.${2:-1}" "http://127.0.0.1:8081$1"
}
expect() {
  local actual
  actual=$(status "$1")
  [[ $actual == "$2" ]] || {
    echo "Unexpected $1: expected $2, got $actual" >&2
    return 1
  }
}
expect /internal/ready 404
expect / 404
expect /api/auth/me 401
for i in {2..18}; do
  code=$(status /api/auth/me "$i")
  [[ $code == 429 ]] && break
  [[ $code == 401 ]] || { echo "Unexpected response: $code" >&2; exit 1; }
done
[[ $code == 429 ]] || { echo "Auth rate limit not observed" >&2; exit 1; }
expect /api/shop/catalog 401
markers=()
cleanup() {
  for path in "${markers[@]}"; do
    runuser -u mydefense-traffic -- unlink "$path"
  done
}
trap cleanup EXIT
slot=$(( $(date +%s) / 100 ))
for i in "$slot" "$((slot+1))"; do
  path="/run/mydefense-traffic/blocked-$i"
  runuser -u mydefense-traffic -- python3 -I -c 'import pathlib,sys; pathlib.Path(sys.argv[1]).touch(exist_ok=False)' "$path"
  markers+=("$path")
done
expect /api/shop/catalog 429
expect /internal/ready 404
cleanup
trap - EXIT
expect /api/shop/catalog 401
sleep 4
expect /api/auth/me 401
echo 'EDGE OK: internal hidden; auth limited; shop separate; marker blocked and recovered'
