#!/bin/bash
set -euo pipefail
[[ $(uname -s) == Darwin ]] || { echo "Requires macOS and Xcode"; exit 1; }
app=${1:?Usage: bash audit-app.sh APP_DIRECTORY [--signed]}
mode=${2:-}
[[ -z "$mode" || "$mode" == --signed ]] || { echo "Unknown option"; exit 1; }
app=$(cd "$app" && pwd)
test -f "$app/Info.plist"
plutil -lint "$app/Info.plist"
executable=$(/usr/libexec/PlistBuddy -c 'Print CFBundleExecutable' "$app/Info.plist")
test -f "$app/$executable"
test -f "$app/java_runtimes/java-8-openjdk/lib/server/libjvm.dylib"
test -f "$app/java_runtimes/java-8-openjdk/lib/server/libffi.8.dylib"
test -f "$app/java_runtimes/java-8-openjdk/lib/libawt_xawt.dylib"
test -f "$app/java_runtimes/java-8-openjdk/legal/openjdk8/LICENSE"
test -f "$app/java_runtimes/java-8-openjdk/legal/openjdk8/ASSEMBLY_EXCEPTION"
for major in 17 21; do
    test -f "$app/java_runtimes/java-${major}-openjdk/lib/server/libjvm.dylib"
    test -f "$app/java_runtimes/java-${major}-openjdk/lib/libjli.dylib"
    test -f "$app/java_runtimes/java-${major}-openjdk/lib/libawt_xawt.dylib"
    test -d "$app/java_runtimes/java-${major}-openjdk/legal/java.base"
done
test -f "$app/libs/launcher.jar"
test -f "$app/Assets.car"
test -f "$app/licenses/amethyst/LICENSE"
test -f "$app/licenses/DM-NOTICE.md"
test -f "$app/licenses/easytier/LICENSE"
test -f "$app/licenses/easytier/EasyTier-DM-no-pcap-source.zip"
echo "79175ce8c00194f7003ff2fc4571e02e2b483dc877675f68c86e90275a373ae1  $app/licenses/easytier/EasyTier-DM-no-pcap-source.zip" | shasum -a 256 -c -
if [[ -n ${DM_EASYTIER_LIB:-} ]]; then
    test -f "$app/Frameworks/libeasytier_ffi.dylib"
    otool -D "$app/Frameworks/libeasytier_ffi.dylib" | grep -F '@rpath/libeasytier_ffi.dylib'
    otool -L "$app/$executable" | grep -F '@rpath/libeasytier_ffi.dylib'
fi
count=0
while IFS= read -r -d '' file; do
    if [[ $(file -b "$file") != *Mach-O* ]]; then continue; fi
    count=$((count + 1))
    arch=$(xcrun lipo -archs "$file")
    [[ "$arch" == arm64 ]] || { echo "Unexpected architecture: $file ($arch)"; exit 1; }
    build=$(xcrun vtool -show-build "$file")
    if echo "$build" | grep -Eq 'platform (MACOS|IOSSIMULATOR|IOS_SIMULATOR|MACCATALYST|TVOS|WATCHOS)'; then
        echo "Unexpected platform: $file"; exit 1
    fi
    echo "$build" | grep -Eq 'platform IOS|LC_VERSION_MIN_IPHONEOS' || {
        echo "No iOS device platform marker: $file"; exit 1;
    }
    if [[ "$mode" == --signed ]]; then codesign --verify --strict "$file"; fi
done < <(find "$app" -type f -print0)
[[ $count -gt 0 ]]
if [[ "$mode" == --signed ]]; then
    codesign --verify --strict "$app"
    test -f "$app/embedded.mobileprovision"
    entitlements=$(mktemp)
    trap 'rm -f "$entitlements"' EXIT
    codesign -d --entitlements :- "$app" > "$entitlements" 2>/dev/null
    python3 - "$entitlements" <<'PY'
import plistlib, sys
with open(sys.argv[1], "rb") as f:
    entitlements = plistlib.load(f)
for key in ("platform-application", "dynamic-codesigning", "com.apple.private.security.no-container",
            "com.apple.private.security.cs.disable-library-validation"):
    if entitlements.get(key):
        raise SystemExit("Unexpected entitlement: " + key)
PY
fi
echo "PASS: $count iOS device Mach-O files. Game execution and provisioning compatibility still require device testing."
