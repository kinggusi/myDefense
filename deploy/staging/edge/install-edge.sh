#!/usr/bin/env bash
# First install only. Do not replace the default site or expose a public API.
set -euo pipefail
cd "$(dirname "$0")"
[[ $EUID == 0 ]] || { echo 'Run with sudo' >&2; exit 1; }
systemctl is-active --quiet nginx
nginx -t
ready=$(curl -q --noproxy '*' -sS --max-time 5 -o /dev/null -w '%{http_code}' http://127.0.0.1:8080/internal/ready)
[[ $ready == 200 ]] || { echo 'API not ready' >&2; exit 1; }
listeners=$(ss -Hlnt 'sport = :8081')
[[ -z $listeners ]] || { echo '8081 already in use' >&2; exit 1; }
python3 -EBs test_traffic.py

targets=(
  /usr/local/lib/mydefense/traffic.py
  /etc/systemd/system/mydefense-traffic.service
  /etc/systemd/system/mydefense-traffic.timer
  /etc/nginx/snippets/mydefense-api.conf
  /etc/nginx/conf.d/mydefense-edge.conf
)
for path in "${targets[@]}"; do
  if [[ -e $path || -L $path ]]; then
    echo "Refusing to overwrite $path" >&2
    exit 1
  fi
done
for unit in mydefense-traffic.service mydefense-traffic.timer; do
  if systemctl cat "$unit" &>/dev/null; then
    echo "Existing $unit found" >&2
    exit 1
  fi
done

if ! id mydefense-traffic &>/dev/null; then
  useradd --system --user-group --no-create-home --shell /usr/sbin/nologin mydefense-traffic
fi
[[ $(id -u mydefense-traffic) != 0 && $(id -gn mydefense-traffic) == mydefense-traffic &&
   $(getent passwd mydefense-traffic | cut -d: -f7) == /usr/sbin/nologin ]] || exit 1
created=()
rollback() {
  set +e
  echo 'Installation failed. Removing newly installed edge files only.' >&2
  systemctl disable --now mydefense-traffic.timer
  systemctl stop mydefense-traffic.service
  for path in "${created[@]}"; do
    unlink "$path"
  done
  systemctl daemon-reload
  nginx -t && systemctl reload nginx
}
trap rollback EXIT
for path in "${targets[@]}"; do
  install -m 0644 "${path##*/}" "$path"
  created+=("$path")
done
nginx -t
systemctl daemon-reload
systemctl start mydefense-traffic.service
runuser -u mydefense-traffic -- test -s /var/lib/mydefense-traffic/state.json
runuser -u www-data -- test -x /run/mydefense-traffic
systemctl reload nginx
sleep 1
bash verify-edge.sh
systemctl enable --now mydefense-traffic.timer
systemctl is-active --quiet mydefense-traffic.timer
trap - EXIT
echo 'STAGING EDGE READY: loopback only; traffic timer active'
