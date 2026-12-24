#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")/../.."
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
xcrun swiftc -parse-as-library ios/DMApp/RoomInvitation.swift ios/DMApp/RoomDirectory.swift \
    ios/tests/RoomDirectoryCheck.swift -o "$work/check"
"$work/check"
