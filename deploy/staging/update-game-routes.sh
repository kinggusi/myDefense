#!/usr/bin/env bash
# Upgrade only the existing approved-testers site. No edits to tokens, users, SSH or other sites.
set -euo pipefail
umask 077
ip=${1:?Specify the existing staging IPv4}
[[ $EUID == 0 && $ip =~ ^[0-9]+\.[0-9]+\.[0-9]+\.[0-9]+$ ]]
site=/etc/nginx/conf.d/mydefense-https.conf
[[ -f $site && ! -L $site && -x /usr/local/sbin/mydefense-testers ]]
tmp=$(mktemp -d)
changed=0
finish() {
    if (( changed )); then
        echo 'Restoring previous Nginx configuration' >&2
        cp -p "$tmp/previous" "$site"
        nginx -t && systemctl reload nginx || echo 'CHECK RESTORE' >&2
    fi
    for name in previous template new; do
        if [[ -f $tmp/$name ]]; then unlink "$tmp/$name"; fi
    done
    rmdir "$tmp"
}
trap finish EXIT
apply_routes() {
    nginx -t
    systemctl is-active --quiet mydefense-traffic.timer
    systemctl is-active --quiet mydefense.service
    [[ $(curl -q --noproxy '*' -sS --max-time 8 -o /dev/null -w '%{http_code}' http://127.0.0.1:8080/internal/tester-gate) == 204 ]]
    cp -p "$site" "$tmp/previous"
    cp "$(dirname "$0")/tester-https.conf.template" "$tmp/template"
    sed "s/__STAGING_IP__/$ip/g" "$tmp/template" >"$tmp/new"
    if ! cmp -s "$tmp/previous" "$tmp/new"; then
        before=$(sed "s/$ip/__STAGING_IP__/g" "$tmp/previous" | sha256sum | cut -d' ' -f1)
        [[ $before == 6d2289906d9e5b9458e4ddeb7f2fb145087a43ada888f236ad3591cb621cd2bf ||
           $before == f8966ef8cdc958fc8eaa8747b05165f05a1cc34bd1ab854bf576f999a511178c ]] || {
            echo 'STOP: unexpected site, no changes made'; exit 1;
        }
        backup="/etc/mydefense/tester-https-$(date +%s).bak"
        install -m 0600 "$tmp/previous" "$backup"
        echo "Backup: $backup"
        changed=1
        install -m 0644 "$tmp/new" "$site"
        nginx -t
        systemctl reload nginx
        sleep 1
    fi
    probe() {
        local status
        status=$(curl -q --noproxy '*' --max-time 8 --connect-to "$ip:443:127.0.0.1:443" -sS -o /dev/null -w '%{http_code}' -X "$1" "https://$ip$2")
        echo "$1 $2 $status"
        [[ $status == "$3" ]]
    }
    probe GET / 200
    for url in auth/me shop/catalog aliens/1/upgrade-status clans/me mythic-breeding/slots planet-progressions quests daily-contents alpha/matches/active battle/settlements/me; do
        probe GET "/api/$url" 401
    done
    for url in shop/purchases aliens/1/upgrade clans/commands quests/claims alpha/matches; do
        probe POST "/api/$url" 401
    done
    probe GET /internal/ready 404
    probe GET /internal/tester-gate 404
    probe GET /_md_tester_gate 404
    probe GET /api/dev/balance-lab/aliens 404
    probe POST /api/game/cheat/gold 404
    probe POST /api/battle/settlements 404
    probe POST /api/shop/development/ad-challenges/1/complete 404
    probe POST /api/shop/catalog 404
    probe POST /api/daily-contents/entries 404
    probe POST /api/daily-contents/sweeps 404
    changed=0
    echo 'GAME ROUTES READY - Nginx only, tester approval required'
    if curl -q --noproxy '*' -fsS --max-time 8 -D - -o /dev/null http://127.0.0.1:8080/internal/tester-gate |
        grep -iE '^X-MyDefense-Game-Api: 1[[:space:]]*$' >/dev/null; then
        echo 'GAME API BUILD DETECTED - verify with approved accounts'
    else
        echo 'GAME API BUILD PENDING - shop and units available; quests and matching require server update'
    fi
}
apply_routes
