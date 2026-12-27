#!/usr/bin/env bash
# Install from an administrator-reviewed copy. Does not start the timer.
set -euo pipefail
umask 077
cd "$(dirname "$0")"
[[ $EUID == 0 && -s /etc/mydefense/staging-db.env ]] || {
  echo 'Requires root and the existing staging-db.env' >&2
  exit 1
}
install -d -m 700 /etc/mydefense
chmod 600 /etc/mydefense/staging-db.env
if [[ ! -e /etc/mydefense/staging-jwt.env ]]; then
  key=$(openssl rand -base64 32)
  printf 'JWT_SECRET=%s\n' "$key" > /etc/mydefense/staging-jwt.env
fi
migration=/etc/mydefense/staging-migration.env
if [[ ! -e $migration ]]; then
  password=$(openssl rand -hex 32)
  printf 'MIGRATION_PASSWORD=%s\n' "$password" > "$migration"
fi
password=$(sed -n 's/^MIGRATION_PASSWORD=//p' "$migration")
[[ $password =~ ^[a-f0-9]{64}$ ]] || exit 1
printf "CREATE USER IF NOT EXISTS 'mydefense_migrator'@'127.0.0.1' IDENTIFIED BY '%s';\n" "$password" | mysql
client=$(mktemp /run/mydefense.XXXXXX)
trap 'rm -f "$client"' EXIT
printf '[client]\nuser=mydefense_migrator\npassword=%s\n' "$password" > "$client"
account=$(mysql --defaults-file="$client" -h 127.0.0.1 -Nse "SELECT CURRENT_USER()")
[[ $account == mydefense_migrator@127.0.0.1 ]] || exit 1
mysql <<'SQL'
GRANT SELECT, INSERT, UPDATE, CREATE, ALTER, INDEX, REFERENCES
ON `mydefense\_staging`.* TO 'mydefense_migrator'@'127.0.0.1';
SQL

if ! id mydefense-deploy &>/dev/null; then
  useradd --system --user-group --no-create-home --shell /usr/sbin/nologin mydefense-deploy
fi
install -d -o mydefense-deploy -g mydefense-deploy -m 755 /opt/mydefense
install -D -m 644 pull.py /usr/local/lib/mydefense/pull.py
install -m 644 mydefense*.service mydefense-pull.timer /etc/systemd/system/
visudo -cf mydefense.sudoers
install -m 440 mydefense.sudoers /etc/sudoers.d/mydefense-staging
systemctl daemon-reload
systemctl enable mydefense.service
echo 'Installed. Configure staging-github.env, then start mydefense-pull.service manually first.'
