#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")"
[[ $(uname -s) == Darwin ]] || { echo "Run on macOS with Xcode"; exit 1; }
arch=$(uname -m)
case "$arch" in x86_64|arm64) ;; *) echo "Unsupported architecture: $arch"; exit 1 ;; esac
sdk=$(xcrun --sdk iphonesimulator --show-sdk-path)
device=${DM_DEVICE:-booted}
out="$PWD/out"
app="$out/DMLauncher.app"
mkdir -p "$out"
# Build in a new temporary directory before replacing the generated app.
work=$(mktemp -d /tmp/dm-launcher.XXXXXXXX)
bundle="$work/DMLauncher.app"
mkdir -p "$bundle"
ffi=()
if [[ ${DM_ENABLE_EASYTIER:-0} == 1 ]]; then
    lib=$(bash build-easytier.sh | tail -n 1)
    test -f "$lib"
    ffi=(-D EASYTIER -import-objc-header EasyTierFFI.h "$lib" -framework Security -framework SystemConfiguration -lresolv -liconv -lc++)
fi
xcrun --sdk iphonesimulator swiftc -parse-as-library \
    -target "$arch-apple-ios17.0-simulator" -sdk "$sdk" \
    ${ffi[@]+"${ffi[@]}"} \
    -framework SwiftUI -framework UIKit -framework Security -lz ./*.swift -o "$bundle/DMLauncher"
cp Resources/* "$bundle/"
cat > "$bundle/Info.plist" <<'PLIST'
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0"><dict>
<key>CFBundleIdentifier</key><string>org.dmlauncher.ios</string>
<key>CFBundleExecutable</key><string>DMLauncher</string>
<key>CFBundleName</key><string>DMLauncher</string>
<key>CFBundleDisplayName</key><string>DM Launcher</string>
<key>CFBundlePackageType</key><string>APPL</string>
<key>CFBundleVersion</key><string>1</string>
<key>CFBundleShortVersionString</key><string>0.1</string>
<key>MinimumOSVersion</key><string>17.0</string>
<key>CFBundleSupportedPlatforms</key><array><string>iPhoneSimulator</string></array>
<key>UIDeviceFamily</key><array><integer>1</integer><integer>2</integer></array>
<key>UISupportedInterfaceOrientations</key><array><string>UIInterfaceOrientationLandscapeLeft</string><string>UIInterfaceOrientationLandscapeRight</string></array>
<key>UIApplicationSceneManifest</key><dict><key>UIApplicationSupportsMultipleScenes</key><false/></dict>
<key>UILaunchScreen</key><dict/>
</dict></plist>
PLIST
plutil -lint "$bundle/Info.plist"
codesign -f -s - "$bundle"
# Install from the temporary build, keeping previous output untouched.
if [[ ${DM_BUILD_ONLY:-0} != 1 ]]; then
    xcrun simctl bootstatus "$device" -b
    xcrun simctl install "$device" "$bundle"
    xcrun simctl launch "$device" org.dmlauncher.ios
fi
echo "Simulator app: $bundle"
