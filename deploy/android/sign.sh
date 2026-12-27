#!/usr/bin/env bash
# Dedicated staging certificate only; never a Play Store signing path.
set +x
set -euo pipefail
umask 077
# Only apksigner needs the password. Never pass it or the key to other tools.
export -n STAGING_KEYSTORE_B64 STAGING_KEYSTORE_PASSWORD
[[ -n "${STAGING_KEYSTORE_B64:-}" && "${STAGING_KEYSTORE_PASSWORD:-}" =~ ^[0-9a-fA-F]{64}$ ]] ||
  { echo 'Missing staging key or invalid staging password format' >&2; exit 1; }
input=Client/Builds/MyDefense-Staging.apk
out="${RUNNER_TEMP:?}/MyDefense-Staging.apk"
sdk="${ANDROID_HOME:?}/build-tools"
tools=$(find "$sdk" -maxdepth 1 -type d -name '[0-9]*' | grep -E '/[0-9]+\.[0-9]+\.[0-9]+$' | sort -V | tail -1)
[[ -f "$input" && ! -L "$input" && ! -e "$out" && ! -L "$out" ]]
key=$(mktemp "$RUNNER_TEMP/staging.XXXXXXXX")
trap 'unset STAGING_KEYSTORE_B64 STAGING_KEYSTORE_PASSWORD; unlink "$key"' EXIT
printf '%s' "$STAGING_KEYSTORE_B64" | base64 --decode > "$key" 2>/dev/null ||
  { echo 'Invalid staging key encoding' >&2; exit 1; }
unset STAGING_KEYSTORE_B64
export STAGING_KEYSTORE_PASSWORD
"$tools/apksigner" sign --ks "$key" --ks-type PKCS12 --ks-key-alias mydefense-staging \
  --ks-pass env:STAGING_KEYSTORE_PASSWORD --key-pass env:STAGING_KEYSTORE_PASSWORD \
  --v4-signing-enabled false --out "$out" "$input" </dev/null >/dev/null 2>&1 ||
  { echo 'Staging APK signing failed' >&2; exit 1; }
unset STAGING_KEYSTORE_PASSWORD
unlink "$key"
trap - EXIT
# Match all signer digests as one value so additional signers fail closed.
cert=$("$tools/apksigner" verify --print-certs "$out" | sed -n 's/^Signer #[0-9][0-9]* certificate SHA-256 digest: //p')
[[ "$cert" == 931f99c8e7b1f8218f27d9990286588479c8f3f9b8a8acc35fd3d5e17a46b989 ]] ||
  { echo 'Staging signing certificate mismatch'; exit 1; }
package=$("$tools/aapt" dump badging "$out" | sed -n '1p')
[[ "$package" == "package: name='com.mydefensegame.staging' versionCode='${VERSION_CODE:?}' "* ]] ||
  { echo 'Wrong package or version'; exit 1; }
python3 -I deploy/android/verify_apk.py "$out"
echo "Verified staging APK version $VERSION_CODE"
