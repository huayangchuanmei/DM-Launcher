#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")"
[[ $(uname -s) == Darwin && $(uname -m) == arm64 ]] || { echo 'Requires Apple Silicon Mac'; exit 1; }
stage="init"
trap 'rc=$?; if (( rc != 0 )); then echo "[DM] FAILED stage=$stage rc=$rc work=${work:-unset}" >&2; fi' ERR
echo "[DM] stage=check-env"
uname -m
sw_vers
xcodebuild -version
xcrun simctl list devices booted
stage="simulator"
xcrun simctl bootstatus "$device" -b
stage="jdk"
jdk=${JAVA_HOME:-$(/usr/libexec/java_home -v 1.8)}
"$jdk/bin/javac" -version 2>&1 | grep '1.8.0'
test -f "$jdk/include/jni.h" && test -f "$jdk/include/darwin/jni_md.h"
export PATH="$jdk/bin:$PATH"
work=$(mktemp -d /tmp/dm-probe.XXXXXXXX)
echo "Build directory $work"
stage="compile-java"
app="$work/DMProbe.app"
mkdir -p "$app/zero" "$work/classes" "$work/plugin/META-INF/services"
javac -d "$work/classes" ZeroProbe.java smoke/JarProbe.java
javac -d "$work/plugin" smoke/Example.java
echo fixture.Example > "$work/plugin/META-INF/services/java.util.concurrent.Callable"
jar cf "$app/probe.jar" -C "$work/classes" .
jar cf "$app/example.jar" -C "$work/plugin" .
stage="download-zero"
archive="$work/zero.tar.xz"
if [[ -n ${DM_ZERO_ARCHIVE:-} ]]; then
    cp "$DM_ZERO_ARCHIVE" "$archive"
else
    curl -fL --retry 3 https://github.com/TomaTheLoser/MaLauncher/releases/download/Jre_8_Zero_iOS/jre8-zero.tar.xz -o "$archive"
fi
echo "36d2d311e93dd26ef9fa73e7ebe9f8c5cf9fb4ee25e0365e2f16e6e05c3fb288  $archive" | shasum -a 256 -c -
stage="unpack-zero"
tar -xJf "$archive" -C "$app/zero" lib release
test -f "$app/zero/lib/server/libjvm.dylib"
test -f "$app/zero/lib/server/libffi.8.dylib"
test -f "$app/zero/lib/rt.jar"
test -f "$app/zero/lib/jvm.cfg"
grep -q 'JAVA_VERSION="1.8' "$app/zero/release"
stage="patch-platform"
while IFS= read -r -d '' lib; do
    xcrun vtool -arch arm64 -set-build-version 7 14.0 16.0 -replace -output "$lib.sim" "$lib"
    mv "$lib.sim" "$lib"
    codesign -f -s - "$lib"
done < <(find "$app/zero" -type f -name '*.dylib' -print0)
echo "[DM] Inspecting libjvm.dylib and libffi.8.dylib"
xcrun vtool -show-build "$app/zero/lib/server/libjvm.dylib"
otool -L "$app/zero/lib/server/libjvm.dylib"
xcrun vtool -show-build "$app/zero/lib/server/libffi.8.dylib"
stage="compile-native"
xcrun --sdk iphonesimulator clang -target arm64-apple-ios14.0-simulator -fobjc-arc -fblocks \
    -isysroot "$(xcrun --sdk iphonesimulator --show-sdk-path)" -I"$jdk/include" -I"$jdk/include/darwin" \
    -framework UIKit -framework Foundation -Wl,-rpath,@executable_path/zero/lib/server \
    -Wl,-rpath,@executable_path/zero/lib smoke/main.m -o "$app/DMProbe"
cat > "$app/Info.plist" <<'PLIST'
<?xml version="1.0" encoding="UTF-8"?>
<plist version="1.0"><dict>
<key>CFBundleIdentifier</key><string>org.dmlauncher.probe</string>
<key>CFBundleExecutable</key><string>DMProbe</string>
<key>CFBundleName</key><string>DMProbe</string>
<key>CFBundlePackageType</key><string>APPL</string>
<key>CFBundleVersion</key><string>1</string>
<key>CFBundleShortVersionString</key><string>1.0</string>
<key>MinimumOSVersion</key><string>14.0</string>
<key>CFBundleSupportedPlatforms</key><array><string>iPhoneSimulator</string></array>
<key>UIDeviceFamily</key><array><integer>1</integer><integer>2</integer></array>
<key>UILaunchScreen</key><dict/>
</dict></plist>
PLIST
stage="sign-app"
codesign -f -s - "$app"
codesign --verify --deep --strict "$app"
stage="install-app"
xcrun simctl install "$device" "$app"
stage="launch-app"
if [[ ${DM_CI:-0} == 1 ]]; then
    python3 smoke/check_sim.py
else
    xcrun simctl launch --terminate-running-process --console "$device" org.dmlauncher.probe
fi
