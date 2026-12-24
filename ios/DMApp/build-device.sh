#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")"
[[ $(uname -s) == Darwin ]] || { echo "Requires macOS and Xcode"; exit 1; }
sdk=$(xcrun --sdk iphoneos --show-sdk-path)
work=$(mktemp -d /tmp/dm-device.XXXXXXXX)
app="$work/DMLauncher.app"
mkdir -p "$app"
ffi=()
if [[ ${DM_ENABLE_EASYTIER:-0} == 1 ]]; then
    lib=$(bash build-easytier.sh device | tail -n 1)
    test -f "$lib"
    ffi=(-D EASYTIER -import-objc-header EasyTierFFI.h "$lib" -framework Security -framework SystemConfiguration -lresolv -liconv -lc++)
fi
xcrun --sdk iphoneos swiftc -parse-as-library -target arm64-apple-ios17.0 -sdk "$sdk" \
    ${ffi[@]+"${ffi[@]}"} -framework SwiftUI -framework UIKit -framework Security \
    -lz ./*.swift \
    -o "$app/DMLauncher"
cp Resources/* "$app/"
cat > "$app/Info.plist" <<'PLIST'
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
<key>CFBundleSupportedPlatforms</key><array><string>iPhoneOS</string></array>
<key>UIDeviceFamily</key><array><integer>1</integer><integer>2</integer></array>
<key>UISupportedInterfaceOrientations</key><array><string>UIInterfaceOrientationLandscapeLeft</string><string>UIInterfaceOrientationLandscapeRight</string></array>
<key>NSLocalNetworkUsageDescription</key><string>用于 DM 房间联机。</string>
<key>UILaunchScreen</key><dict/>
</dict></plist>
PLIST
plutil -lint "$app/Info.plist"
echo "Unsigned development app: $app"
echo "No IPA is packaged. Device installation requires valid signing and provisioning."
