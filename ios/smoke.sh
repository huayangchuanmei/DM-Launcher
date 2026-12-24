#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")"
[[ $(uname -s) == Darwin ]] || { echo "Requires macOS"; exit 1; }
arch=$(uname -m)
case "$arch" in arm64|x86_64) ;; *) echo "Unsupported architecture: $arch"; exit 1 ;; esac
stage="init"
trap 'rc=$?; if (( rc != 0 )); then echo "[DM] FAILED stage=$stage rc=$rc work=${work:-unset}" >&2; fi' ERR
echo "[DM] stage=check-env"
uname -m
sw_vers
xcodebuild -version
if [[ ${DM_TARGET:-sim} == sim ]]; then xcrun simctl list devices booted; fi
stage="target"
device=${DM_DEVICE:-booted}
target=${DM_TARGET:-sim}
if [[ "$target" == sim ]]; then
    xcrun simctl bootstatus "$device" -b
elif [[ "$target" != device ]]; then
    echo "Unknown DM_TARGET" >&2; exit 1
fi
stage="jdk"
jdk=${JAVA_HOME:-$(/usr/libexec/java_home -v 1.8)}
"$jdk/bin/javac" -version 2>&1 | grep '1.8.0'
test -f "$jdk/include/jni.h" && test -f "$jdk/include/darwin/jni_md.h"
export PATH="$jdk/bin:$PATH"
work=$(mktemp -d /tmp/dm-probe.XXXXXXXX)
mode=zero
echo "Build directory $work"
stage="compile-java"
app="$work/DMProbe.app"
mkdir -p "$app/zero" "$work/classes" "$work/plugin/META-INF/services"
javac -d "$work/classes" ZeroProbe.java InterpreterCheck.java smoke/JarProbe.java
javac -d "$work/plugin" smoke/Example.java
echo fixture.Example > "$work/plugin/META-INF/services/java.util.concurrent.Callable"
echo "$mode" > "$app/probe-mode"
jar cf "$app/probe.jar" -C "$work/classes" .
jar cf "$app/example.jar" -C "$work/plugin" .
stage="runtime"
mode=zero
if [[ "$arch" == x86_64 ]]; then
    [[ "$target" == sim ]] || { echo "Intel cannot build the ARM64 device probe"; exit 1; }
    : "${DM_SIM_RUNTIME:?Set DM_SIM_RUNTIME to an x86_64 iOS Simulator Java 8 runtime directory}"
    cp -R "$DM_SIM_RUNTIME/." "$app/zero/"
    mode=interpreter
    lipo -verify_arch x86_64 "$app/zero/lib/server/libjvm.dylib"
    xcrun vtool -show-build "$app/zero/lib/server/libjvm.dylib" | grep -E 'platform (IOSSIMULATOR|7)' || {
        echo "Runtime must target iOS Simulator"; exit 1;
    }
else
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
fi
test -f "$app/zero/lib/server/libjvm.dylib"
if [[ "$mode" == zero ]]; then test -f "$app/zero/lib/server/libffi.8.dylib"; fi
test -f "$app/zero/lib/rt.jar"
test -f "$app/zero/lib/jvm.cfg"
grep -q 'JAVA_VERSION="1.8' "$app/zero/release"
stage="patch-platform"
if [[ "$target" == sim && "$arch" == arm64 ]]; then
    while IFS= read -r -d '' lib; do
        xcrun vtool -arch arm64 -set-build-version 7 14.0 16.0 -replace -output "$lib.sim" "$lib"
        mv "$lib.sim" "$lib"
        codesign -f -s - "$lib"
    done < <(find "$app/zero" -type f -name '*.dylib' -print0)
else
    while IFS= read -r -d '' lib; do
        codesign -f -s - "$lib"
    done < <(find "$app/zero" -type f -name '*.dylib' -print0)
fi
echo "[DM] Inspecting libjvm.dylib and libffi.8.dylib"
xcrun vtool -show-build "$app/zero/lib/server/libjvm.dylib"
otool -L "$app/zero/lib/server/libjvm.dylib"
if [[ -f "$app/zero/lib/server/libffi.8.dylib" ]]; then xcrun vtool -show-build "$app/zero/lib/server/libffi.8.dylib"; fi
stage="compile-native"
if [[ "$target" == device ]]; then
    sdk=iphoneos
    triple=arm64-apple-ios14.0
    platform=iPhoneOS
else
    sdk=iphonesimulator
    triple=$arch-apple-ios14.0-simulator
    platform=iPhoneSimulator
fi
xcrun --sdk "$sdk" clang -target "$triple" -fobjc-arc -fblocks \
    -isysroot "$(xcrun --sdk "$sdk" --show-sdk-path)" -I"$jdk/include" -I"$jdk/include/darwin" \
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
<key>CFBundleSupportedPlatforms</key><array><string>PLATFORM_PLACEHOLDER</string></array>
<key>UIDeviceFamily</key><array><integer>1</integer><integer>2</integer></array>
<key>UILaunchScreen</key><dict/>
</dict></plist>
PLIST
python3 - "$app/Info.plist" "$platform" <<'PYPLIST'
from pathlib import Path
import sys
p = Path(sys.argv[1])
p.write_text(p.read_text().replace("PLATFORM_PLACEHOLDER", sys.argv[2]))
PYPLIST
stage="sign-app"
codesign -f -s - "$app"
codesign --verify --deep --strict "$app"
if [[ "$target" == device ]]; then
    echo "[DM] Development probe app: $app"
    echo "[DM] No IPA created."
    exit 0
fi
stage="install-app"
xcrun simctl install "$device" "$app"
stage="launch-app"
if [[ ${DM_CI:-0} == 1 ]]; then
    python3 smoke/check_sim.py
else
    xcrun simctl launch --terminate-running-process --console "$device" org.dmlauncher.probe
fi
