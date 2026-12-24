#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")"
[[ $(uname -s) == Darwin ]] || { echo "Requires macOS and Xcode"; exit 1; }
work=$(mktemp -d /tmp/dm-native.XXXXXXXX)
echo "Build directory: $work"
bash RuntimeHost/prepare-host.sh "$work/host"
DM_ENABLE_EASYTIER=1 bash RuntimeHost/build-host.sh "$work/host"
