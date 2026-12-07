#!/bin/bash
# Builds the AppImage from the linux-x64 publish output.
# The whole publish directory (exe + dlls + native libs) goes into usr/bin,
# because the apphost looks for its .dll files in its own directory.
set -e
REPO_ROOT="$(cd "$(dirname "$0")/.." && pwd)"
cd "$REPO_ROOT"
# appimagetool comes from the argument or APPIMAGETOOL, never a fixed path.
TOOL="${1:-${APPIMAGETOOL:-}}"
if [ -z "$TOOL" ]; then
    echo "usage: make-appimage.sh <path/to/appimagetool.AppImage>" >&2
    exit 1
fi
OUT="$REPO_ROOT/dist"
mkdir -p "$OUT"
APPDIR="$(mktemp -d "$OUT/.appdir-XXXXXX")"
mkdir -p "$APPDIR/usr/bin"
cp -aT OpenSpritpreise.Desktop/bin/Release/net10.0/linux-x64/publish "$APPDIR/usr/bin"
cp OpenSpritpreise.Android/Icon.png "$APPDIR/OpenSpritpreise.png"
ln -sf OpenSpritpreise.png "$APPDIR/.DirIcon"
cat > "$APPDIR/OpenSpritpreise.desktop" <<'DESK'
[Desktop Entry]
Type=Application
Name=OpenSpritpreise
Comment=Nearby gas stations and fuel prices (Germany)
Exec=OpenSpritpreise.Desktop
Icon=OpenSpritpreise
Categories=Utility;
Terminal=false
DESK
cat > "$APPDIR/AppRun" <<'APPRUN'
#!/bin/sh
HERE="$(dirname "$(readlink -f "$0")")"
exec "$HERE/usr/bin/OpenSpritpreise.Desktop" "$@"
APPRUN
chmod +x "$APPDIR/AppRun"
"$TOOL" --appimage-extract-and-run "$APPDIR" "$OUT/OpenSpritpreise-x86_64.AppImage" 2>&1 | tail -2
chmod +x "$OUT/OpenSpritpreise-x86_64.AppImage"
echo "=== APPIMAGE DONE ==="
ls -la "$OUT"