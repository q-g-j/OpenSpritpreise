#!/bin/bash
# Clean Android release build: one APK per ABI plus the universal APK, signed and verified.
#
# usage: tools/build-android-release.sh [--device <adb-serial>]
#
# Environment:
#   JAVA_HOME     JDK 21 (required)
#   ANDROID_HOME  Android SDK with build-tools (required)
#   KEYSTORE      signing keystore (default: .signing/debug.keystore)
#   KEYSTORE_PASS keystore password (default: android)
#
# obj/ and bin/ of the Android project are moved to the trash first: an
# incremental build on an old obj/ mixes stale JNI stubs with a regenerated
# libxamarin-app.so, and the app then crashes at startup (UnsatisfiedLinkError).
set -euo pipefail

REPO="$(cd "$(dirname "$0")/.." && pwd)"
PROJ="$REPO/OpenSpritpreise.Android"
DIST="$REPO/dist"
PKG=com.qgjsoft.OpenSpritpreise
KEYSTORE="${KEYSTORE:-$REPO/.signing/debug.keystore}"
KS_PASS="${KEYSTORE_PASS:-android}"
CERT_EXPECT="de2060feb060780b466eb0c9cde3547bc4c82293ff5af0e15c76217347c7265e"

DEVICE=""
if [ "${1:-}" = "--device" ]; then DEVICE="${2:?--device needs an adb serial}"; fi

: "${JAVA_HOME:?JAVA_HOME must point to a JDK 21}"
: "${ANDROID_HOME:?ANDROID_HOME must point to the Android SDK}"
[ -f "$KEYSTORE" ] || { echo "keystore not found: $KEYSTORE" >&2; exit 1; }
BT="$ANDROID_HOME/build-tools/$(ls "$ANDROID_HOME/build-tools" | sort -V | tail -1)"
export PATH="$JAVA_HOME/bin:$PATH"

# never delete: trash only
trash() {
    if command -v kioclient >/dev/null; then kioclient move "$1" trash:/
    elif command -v trash-put >/dev/null; then trash-put "$1"
    else echo "no trash tool (kioclient/trash-put) available" >&2; exit 1; fi
}

echo "== clean"
for d in obj bin; do [ -e "$PROJ/$d" ] && trash "$PROJ/$d"; done

echo "== publish (all-ABI intermediate)"
dotnet publish "$PROJ" -c Release -r android-arm64 -v q
SRC="$PROJ/obj/Release/net10.0-android/android-arm64/android/bin/$PKG.apk"
UNIVERSAL="$PROJ/bin/Release/net10.0-android/android-arm64/publish/$PKG-Signed.apk"
[ -f "$SRC" ] || { echo "intermediate APK missing: $SRC" >&2; exit 1; }

mkdir -p "$DIST"
WORK="$(mktemp -d "${TMPDIR:-$HOME}/osp-android-XXXXXX")"
declare -A ABI=( [arm64-v8a]=android-arm64 [armeabi-v7a]=android-arm [x86]=android-x86 [x86_64]=android-x64 )

check() { # $1 apk  $2 expected ABI
    local certs; certs="$("$BT/apksigner" verify --print-certs "$1")"
    [[ "$certs" == *"$CERT_EXPECT"* ]] || { echo "wrong certificate: $1" >&2; exit 1; }
    "$BT/zipalign" -c 4 "$1" || { echo "not aligned: $1" >&2; exit 1; }
    if [ -n "$2" ]; then
        local libs; libs="$(unzip -Z1 "$1" | grep '^lib/' | cut -d/ -f2 | sort -u | tr '\n' ' ')"
        [ "$libs" = "$2 " ] || { echo "unexpected ABIs in $1: $libs" >&2; exit 1; }
    fi
}

for name in "${!ABI[@]}"; do
    echo "== $name"
    python3 - "$SRC" "$WORK/stripped-$name.apk" "$name" <<'PY'
import sys, zipfile
src, dst, keep = sys.argv[1:4]
prefix = "lib/" + keep + "/"
with zipfile.ZipFile(src) as zin, zipfile.ZipFile(dst, "w", zipfile.ZIP_DEFLATED) as zout:
    for info in zin.infolist():
        if info.filename.startswith("lib/") and not info.filename.startswith(prefix):
            continue
        zi = zipfile.ZipInfo(info.filename, date_time=info.date_time)
        zi.compress_type = info.compress_type
        zi.external_attr = info.external_attr
        zout.writestr(zi, zin.read(info.filename))
PY
    "$BT/zipalign" -f 4 "$WORK/stripped-$name.apk" "$WORK/aligned-$name.apk"
    "$BT/apksigner" sign --ks "$KEYSTORE" --ks-pass "pass:$KS_PASS" --ks-key-alias androiddebugkey \
        --v1-signing-enabled false --out "$DIST/$PKG-$name-Signed.apk" "$WORK/aligned-$name.apk"
    check "$DIST/$PKG-$name-Signed.apk" "$name"
done

echo "== universal"
cp "$UNIVERSAL" "$DIST/$PKG-Signed.apk"
check "$DIST/$PKG-Signed.apk" ""

if [ -n "$DEVICE" ]; then
    echo "== device test ($DEVICE)"
    adb -s "$DEVICE" uninstall "$PKG" >/dev/null 2>&1 || true
    adb -s "$DEVICE" install "$DIST/$PKG-arm64-v8a-Signed.apk"
    adb -s "$DEVICE" logcat -c
    adb -s "$DEVICE" shell monkey -p "$PKG" -c android.intent.category.LAUNCHER 1 >/dev/null
    sleep 10
    crash="$(adb -s "$DEVICE" logcat -d -b crash)"
    if [[ "$crash" == *"FATAL EXCEPTION"* ]]; then
        grep -E "FATAL|Exception" <<<"$crash" | head -5
        echo "app crashed at startup" >&2; exit 1
    fi
    [ -n "$(adb -s "$DEVICE" shell pidof "$PKG" | tr -d '\r')" ] || { echo "app is not running" >&2; exit 1; }
    echo "app started"
fi

echo "== done"
ls -la "$DIST"/*.apk
