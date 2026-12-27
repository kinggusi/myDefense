#!/usr/bin/env bash
# Initial switch only, from the HTTPS connectivity-only site.
set -euo pipefail
umask 077
ip=${1:?Specify the existing certificate IPv4 address}
[[ $EUID == 0 && $ip =~ ^[0-9]+\.[0-9]+\.[0-9]+\.[0-9]+$ ]]
site=/etc/nginx/conf.d/mydefense-https.conf
admin=/usr/local/sbin/mydefense-testers
dir=/etc/mydefense-testers
tmp=$(mktemp -d)
changed=0
added=0
finish() {
    if (( changed )); then
        cp -p "$tmp/previous" "$site"
        nginx -t && systemctl reload nginx || echo 'CHECK NGINX RESTORE' >&2
    fi
    if (( added )); then unlink "$admin"; fi
    for file in previous testers.py site template original response; do
        if [[ -f $tmp/$file ]]; then unlink "$tmp/$file"; fi
    done
    rmdir "$tmp"
}
trap finish EXIT
setup() {
    [[ -f $site && ! -L $site && ! -e $admin && ! -L $admin ]] || {
        echo 'STOP: unexpected site or admin already installed'; exit 1;
    }
    nginx -t
    systemctl is-active --quiet mydefense-traffic.timer
    systemctl is-active --quiet mydefense.service
    check=$(curl -q --noproxy '*' -sS --max-time 8 -o /dev/null -w '%{http_code}' http://127.0.0.1:8080/internal/tester-gate)
    [[ $check == 204 ]] || { echo 'STOP: deploy tester-enabled JAR first'; exit 1; }
    if [[ -e $dir || -L $dir ]]; then
        [[ ! -L $dir && -d $dir && $(stat -c %u:%g:%a "$dir") == 0:0:755 ]] || exit 1
    else
        install -d -m 0755 "$dir"
    fi
    sed "s/__STAGING_IP__/$ip/g" >"$tmp/original" <<'ORIGINAL'
server {
    listen 443 ssl;
    server_name __STAGING_IP__;
    ssl_protocols TLSv1.2 TLSv1.3;
    ssl_certificate /etc/letsencrypt/live/__STAGING_IP__/fullchain.pem;
    ssl_certificate_key /etc/letsencrypt/live/__STAGING_IP__/privkey.pem;

    # Only the static connectivity check is public.
    allow 127.0.0.1;
    deny all;
    location = / {
        allow all;
        default_type text/plain;
        add_header Cache-Control no-store always;
        return 200 "MyDefense HTTPS OK\n";
    }
    include /etc/nginx/snippets/mydefense-api.conf;
}
ORIGINAL
    cmp -s "$site" "$tmp/original" || { echo 'STOP: HTTPS configuration has changed'; exit 1; }
    cp -p "$site" "$tmp/previous"
    cp "$(dirname "$0")/testers.py" "$tmp/testers.py"
    cp "$(dirname "$0")/tester-https.conf.template" "$tmp/template"
    sed "s/__STAGING_IP__/$ip/g" "$tmp/template" >"$tmp/site"
    install -m 0755 "$tmp/testers.py" "$admin"
    added=1
    "$admin" list >/dev/null
    changed=1
    install -m 0644 "$tmp/site" "$site"
    nginx -t
    systemctl reload nginx
    sleep 1
    probe() {
        curl -q --noproxy '*' --max-time 10 --connect-to "$ip:443:127.0.0.1:443" -sS -o "$tmp/response" -w '%{http_code}' "$@"
    }
    [[ $(probe "https://$ip/") == 200 ]]
    [[ $(probe "https://$ip/internal/tester-gate") == 404 ]]
    [[ $(probe "https://$ip/_md_tester_gate") == 404 ]]
    [[ $(probe "https://$ip/api/shop/catalog") == 401 ]]
    [[ $(probe "https://$ip/api/aliens/1/upgrade-status") == 401 ]]
    [[ $(probe "https://$ip/api/dev/balance-lab/aliens") == 404 ]]
    [[ $(probe "https://$ip/api/auth/me") == 401 ]]
    status=$(python3 -I -c 'import json,secrets; print(json.dumps({"guestSecret":secrets.token_urlsafe(32)}))' |
        probe -H 'Content-Type: application/json' --data-binary @- "https://$ip/api/auth/guest")
    [[ $status == 403 ]]
    python3 -I -c 'import json,re,sys
data=json.load(open(sys.argv[1]))
if data.get("code")!="STAGING_APPROVAL_REQUIRED" or not re.fullmatch("[0-9a-f]{20}",data.get("message","")): sys.exit(1)' "$tmp/response"
    changed=0
    added=0
    echo 'TESTER LOGIN READY: approval required'
}
setup
