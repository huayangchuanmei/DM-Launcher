#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")/../.."
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
python3 - "$work" <<'PY'
import json, pathlib, sys, zipfile
root = pathlib.Path(sys.argv[1])
for name, deps in [('vanilla', {'minecraft': '1.16.5'}),
                   ('forge', {'minecraft': '1.16.5', 'forge': '36.2.0'})]:
    with zipfile.ZipFile(root / (name + '.zip'), 'w', zipfile.ZIP_DEFLATED) as archive:
        archive.writestr('modrinth.index.json', json.dumps({
            'formatVersion': 1, 'game': 'minecraft', 'name': name,
            'dependencies': deps, 'files': []}))
        archive.writestr('overrides/config/example.txt', 'common')
        archive.writestr('client-overrides/config/example.txt', 'client')
        archive.writestr('overrides/mods/example.txt', 'mod')
PY
xcrun swiftc -parse-as-library ios/DMApp/WorldArchive.swift ios/DMApp/ModpackImporter.swift \
    ios/tests/ModpackCheck.swift -o "$work/check"
"$work/check" "$work"
