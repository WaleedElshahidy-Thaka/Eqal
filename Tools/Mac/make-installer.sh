#!/bin/bash
# Packs GlowTag.app into an installer that puts it in Applications, with a shortcut on the Desktop.
# Game > Build Mac Installer runs this. By hand, from the project folder:
#   bash Tools/Mac/make-installer.sh Builds/Mac/GlowTag.app Builds/Mac/GlowTag-Installer.pkg
set -euo pipefail

APP="$1"
OUT="$2"
PLIST=/usr/libexec/PlistBuddy
ID=$("$PLIST" -c "Print :CFBundleIdentifier" "$APP/Contents/Info.plist")
VERSION=$("$PLIST" -c "Print :CFBundleShortVersionString" "$APP/Contents/Info.plist")

WORK=$(mktemp -d)
trap 'rm -rf "$WORK"' EXIT
mkdir "$WORK/root" "$WORK/scripts"
ditto "$APP" "$WORK/root/GlowTag.app"

# Apple Silicon only runs signed apps. "-" signs without an Apple developer account.
xattr -cr "$WORK/root/GlowTag.app"
codesign --force --deep --sign - "$WORK/root/GlowTag.app"
codesign --verify --deep --strict "$WORK/root/GlowTag.app"

# Without this, macOS installs over any other copy of the app it finds (such as the one in Builds)
# instead of into Applications.
pkgbuild --analyze --root "$WORK/root" "$WORK/components.plist"
"$PLIST" -c "Set :0:BundleIsRelocatable false" "$WORK/components.plist"
"$PLIST" -c "Set :0:BundleIsVersionChecked false" "$WORK/components.plist"

# The shortcut is a bonus: the install still succeeds if macOS does not allow it.
cat > "$WORK/scripts/postinstall" <<'POSTINSTALL'
#!/bin/bash
PLAYER=$(stat -f %Su /dev/console)
HOME_DIR=$(dscl . -read "/Users/$PLAYER" NFSHomeDirectory | sed 's/^NFSHomeDirectory: //')
LINK="$HOME_DIR/Desktop/GlowTag.app"
if [ -d "$HOME_DIR/Desktop" ] && [ ! -e "$LINK" ] && [ ! -L "$LINK" ]; then
    ln -s /Applications/GlowTag.app "$LINK" && chown -h "$PLAYER" "$LINK"
fi
exit 0
POSTINSTALL
chmod +x "$WORK/scripts/postinstall"

pkgbuild --root "$WORK/root" --component-plist "$WORK/components.plist" --scripts "$WORK/scripts" \
    --identifier "$ID.installer" --version "$VERSION" --install-location /Applications "$WORK/app.pkg"

# hostArchitectures: without arm64 here, Apple Silicon Macs ask to install Rosetta first.
cat > "$WORK/distribution.xml" <<XML
<?xml version="1.0" encoding="utf-8"?>
<installer-gui-script minSpecVersion="2">
    <title>GlowTag</title>
    <options customize="never" require-scripts="false" hostArchitectures="x86_64,arm64"/>
    <domains enable_localSystem="true"/>
    <volume-check><allowed-os-versions><os-version min="12.0"/></allowed-os-versions></volume-check>
    <choices-outline><line choice="app"/></choices-outline>
    <choice id="app" title="GlowTag"><pkg-ref id="$ID.installer"/></choice>
    <pkg-ref id="$ID.installer" version="$VERSION">app.pkg</pkg-ref>
</installer-gui-script>
XML
productbuild --distribution "$WORK/distribution.xml" --package-path "$WORK" "$OUT"
echo "Installer ready: $OUT"
