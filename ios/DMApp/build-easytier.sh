#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")"
[[ $(uname -s) == Darwin ]] || { echo "Requires macOS"; exit 1; }
for tool in rustup cargo install_name_tool; do
    command -v "$tool" >/dev/null || { echo "Missing $tool"; exit 1; }
done
arch=$(uname -m)
case "$arch" in x86_64|arm64|aarch64) ;; *) exit 1 ;; esac
[[ "$arch" == arm64 ]] && arch=aarch64
target="$arch-apple-ios"
sdk=iphonesimulator
if [[ ${1:-sim} == device ]]; then
    target=aarch64-apple-ios
    sdk=iphoneos
elif [[ "$arch" == aarch64 ]]; then
    target=aarch64-apple-ios-sim
fi
# Rust uses x86_64-apple-ios for the Intel simulator.
archive="$PWD/../../src/DMLauncher/components/easytier/EasyTier-DM-no-pcap-source.zip"
source_sha=79175ce8c00194f7003ff2fc4571e02e2b483dc877675f68c86e90275a373ae1
echo "$source_sha  $archive" | shasum -a 256 -c -
cache="$PWD/.build/easytier-source-$source_sha"
mkdir -p "$cache"
if [[ ! -f "$cache/EasyTier-2.6.4-DM/easytier-contrib/easytier-ffi/Cargo.toml" ]]; then
    python3 - "$archive" "$cache" <<'PY'
import pathlib, sys, zipfile
archive, destination = sys.argv[1:]
root = pathlib.Path(destination).resolve()
with zipfile.ZipFile(archive) as source:
    if source.testzip() is not None:
        raise SystemExit("Corrupt EasyTier source ZIP")
    for entry in source.infolist():
        target = (root / entry.filename).resolve()
        try:
            target.relative_to(root)
        except ValueError:
            raise SystemExit("Invalid archive path")
    source.extractall(root)
PY
fi
source="$cache/EasyTier-2.6.4-DM"
test -f "$source/easytier-contrib/easytier-ffi/Cargo.toml"
out="$PWD/.build/easytier-$target"
mkdir -p "$out"
export SDKROOT=$(xcrun --sdk "$sdk" --show-sdk-path)
export IPHONEOS_DEPLOYMENT_TARGET=17.0
export CARGO_TARGET_DIR="$out"
rustup target add --toolchain stable "$target"
cd "$source"
cargo +stable build --locked -p easytier-ffi --release --target "$target"
lib="$out/$target/release/libeasytier_ffi.dylib"
test -f "$lib"
install_name_tool -id @rpath/libeasytier_ffi.dylib "$lib"
echo "$lib"
