#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")"
here="$PWD"
root=${1:?Usage: bash build-host.sh PREPARED_CHECKOUT}
root=$(cd "$root" && pwd)
[[ $(uname -s) == Darwin ]] || { echo "Requires macOS and Xcode"; exit 1; }
for tool in xcrun cmake gmake rsync curl python3; do
    command -v "$tool" >/dev/null || { echo "Missing $tool"; exit 1; }
done
if [[ ${DM_ENABLE_EASYTIER:-0} == 1 ]]; then
    for tool in rustup cargo protoc install_name_tool; do
        command -v "$tool" >/dev/null || { echo "Missing $tool for EasyTier"; exit 1; }
    done
fi
jdk=${JAVA_HOME:-$(/usr/libexec/java_home -v 1.8)}
"$jdk/bin/javac" -version 2>&1 | grep '1.8.0'
test -f "$root/Natives/DMHomeController.m"
test -f "$root/JavaApp/src/launcher/dm/ZeroProbe.java"
sdk=$(xcrun --sdk iphoneos --show-sdk-path)
export DM_SWIFT_LIB_DIR="$(dirname "$(xcrun --find swiftc)")/../lib/swift/iphoneos"
ffi=()
swiftflags=(-D DM_HOST)
if [[ ${DM_ENABLE_EASYTIER:-0} == 1 ]]; then
    lib=$(bash "$here/../DMApp/build-easytier.sh" device | tail -n 1)
    test -f "$lib"
    export DM_EASYTIER_LIB="$lib"
    swiftflags+=(-D EASYTIER -import-objc-header "$here/../DMApp/EasyTierFFI.h")
fi
xcrun --sdk iphoneos swiftc -parse-as-library -whole-module-optimization -emit-object \
    -module-name DMHost -target arm64-apple-ios17.0 -sdk "$sdk" \
    "${swiftflags[@]}" -emit-objc-header -emit-objc-header-path "$root/Natives/DMHost-Swift.h" \
    "$here"/../DMApp/*.swift -o "$root/Natives/DMHost.o"
cp "$here"/../DMApp/Resources/* "$root/Natives/resources/"
cd "$root"
# Build native graphics/input and the Java launcher using upstream's targets.
gmake native java assets PLATFORM=2 BOOTJDK="$jdk/bin" RELEASE=1
app="$root/Natives/build/AngelAuraAmethyst.app"
test -f "$app/AngelAuraAmethyst"
mkdir -p "$app/Frameworks" "$app/libs" "$app/java_runtimes/java-8-openjdk"
mkdir -p "$app/licenses/amethyst"
cp "$here/licenses/amethyst/LICENSE" "$app/licenses/amethyst/"
cp "$here/NOTICE.md" "$app/licenses/DM-NOTICE.md"
mkdir -p "$app/licenses/easytier"
cp "$here/licenses/easytier/LICENSE" "$app/licenses/easytier/"
easytier_source="$here/../../src/DMLauncher/components/easytier/EasyTier-DM-no-pcap-source.zip"
echo "79175ce8c00194f7003ff2fc4571e02e2b483dc877675f68c86e90275a373ae1  $easytier_source" | shasum -a 256 -c -
cp "$easytier_source" \
   "$app/licenses/easytier/EasyTier-DM-no-pcap-source.zip"
rsync -a --exclude='UniversalJIT*' "$root/Natives/resources/" "$app/"
cp "$root"/Natives/build/*.dylib "$app/Frameworks/"
if [[ -n ${DM_EASYTIER_LIB:-} ]]; then
    cp "$DM_EASYTIER_LIB" "$app/Frameworks/libeasytier_ffi.dylib"
fi
cp "$root"/JavaApp/build/*.jar "$app/libs/"
cp -R "$root"/JavaApp/libs/others/. "$app/libs/"
cp -R "$root/JavaApp/libs/caciocavallo" "$app/libs_caciocavallo"
cp -R "$root/JavaApp/libs/caciocavallo17" "$app/libs_caciocavallo17"
archive=$(mktemp /tmp/dm-zero.XXXXXXXX)
if [[ -n ${DM_ZERO_ARCHIVE:-} ]]; then
    cp "$DM_ZERO_ARCHIVE" "$archive"
else
    curl -fL --retry 3 https://github.com/PojavLauncherTeam/android-openjdk-build-multiarch/releases/download/jre8-99f3f8b/jre8-zero-aarch64-ios.tar.xz -o "$archive"
fi
echo "d1ab7ea3860d0a50878a6786cafbb1336a3f44381538cb5a5d6c897a36a72559  $archive" | shasum -a 256 -c -
python3 "$here/../tests/check-zero-runtime.py" "$archive"
runtime="$app/java_runtimes/java-8-openjdk"
tar -xJf "$archive" -C "$runtime" --strip-components=1 java-8-openjdk/lib
mkdir -p "$runtime/legal/openjdk8"
cp "$here/licenses/openjdk8/LICENSE" "$runtime/legal/openjdk8/"
cp "$here/licenses/openjdk8/ASSEMBLY_EXCEPTION" "$runtime/legal/openjdk8/"
cp "$root/Natives/build/libawt_xawt.dylib" "$runtime/lib/"
test -f "$runtime/lib/server/libjvm.dylib"
test -f "$runtime/lib/jli/libjli.dylib"
for major in 17 21; do
    archive=$(mktemp "/tmp/dm-jre${major}.XXXXXXXX")
    case "$major" in
        17) url=https://assets.angelauramc.dev/openjdk/ios-arm64/jre17-ios-aarch64.zip
            sha=75e19f724afb6ffc86635fcbccc43e1e8b7345f0794261c745b16678561fe76f ;;
        21) url=https://assets.angelauramc.dev/openjdk/ios-arm64/jre21-ios-aarch64.zip
            sha=64043966e5e67e47bd244bb1e27f52367895674699f46693703ebd9a120b73fa ;;
    esac
    curl -fL --retry 3 "$url" -o "$archive"
    runtime="$app/java_runtimes/java-${major}-openjdk"
    python3 "$here/../tests/check-ios-jre.py" "$archive" "$major" "$runtime"
    cp "$root/Natives/build/libawt_xawt.dylib" "$runtime/lib/"
done
plutil -lint "$app/Info.plist"
bash "$here/audit-app.sh" "$app"
echo "Unsigned development host: $app"
echo "Signing, license review and device tests are required. No IPA created."
