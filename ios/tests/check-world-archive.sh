#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")/../.."
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
python3 - "$work" <<'PY'
import pathlib, stat, sys, zipfile, gzip, struct
root = pathlib.Path(sys.argv[1])
def make(name, entries):
    with zipfile.ZipFile(root / (name + '.zip'), 'w', zipfile.ZIP_DEFLATED) as archive:
        for path, data in entries:
            archive.writestr(path, data)
make('world', [('save/level.dat', b'level fixture'), ('save/region/r.0.0.mca', b'region')])
make('traversal', [('level.dat', b'level'), ('../escape', b'x')])
link = zipfile.ZipInfo('link')
link.create_system = 3
link.external_attr = (stat.S_IFLNK | 0o777) << 16
make('link', [('level.dat', b'level'), (link, b'outside')])
make('duplicate', [('level.dat', b'level'), ('LEVEL.DAT', b'other')])
with zipfile.ZipFile(root / 'crc.zip', 'w', zipfile.ZIP_STORED) as archive:
    archive.writestr('level.dat', b'level fixture')
path = root / 'crc.zip'
data = path.read_bytes().replace(b'level fixture', b'level corrupt', 1)
path.write_bytes(data)
make('instance', [('.minecraft/versions/1.16.5/1.16.5.json', b'{"id":"1.16.5"}'),
                  ('.minecraft/mods/example.jar', b'mod')])
make('conflict', [('.minecraft/versions/1.16.5/1.16.5.json', b'{"id":"1.16.5","different":true}')])
world = root / 'packworld'
world.mkdir()
def string(s):
    b = s.encode()
    return struct.pack('>H', len(b)) + b
def tag(t, name):
    return bytes([t]) + string(name)
nbt = tag(10, '') + tag(10, 'Data') + tag(10, 'DataPacks')
nbt += tag(9, 'Enabled') + bytes([8]) + struct.pack('>I', 1) + string('vanilla')
nbt += tag(9, 'Disabled') + bytes([8]) + struct.pack('>I', 0) + bytes([0, 0, 0])
(world / 'level.dat').write_bytes(gzip.compress(nbt))
PY
xcrun swiftc -parse-as-library ios/DMApp/WorldArchive.swift ios/DMApp/WorldDataPacks.swift ios/DMApp/InstanceArchiveImporter.swift ios/DMApp/RoomRecovery.swift ios/tests/WorldArchiveCheck.swift -o "$work/check"
"$work/check" "$work"
