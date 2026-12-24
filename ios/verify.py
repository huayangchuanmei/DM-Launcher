"""Check the packaged application before installing it."""
from pathlib import Path
import sys, zipfile, plistlib

def verify(app):
    with (app / 'Info.plist').open('rb') as f:
        if plistlib.load(f)['CFBundleIdentifier'] != 'org.dmlauncher.zero.test':
            raise ValueError('Refusing to install over another app')
    with zipfile.ZipFile(app / 'libs/launcher.jar') as jar:
        for suffix in ('', '$Loader', '$Payload'):
            data = jar.read('dm/ZeroProbe' + suffix + '.class')
            if data[:4] != bytes.fromhex('cafebabe') or int.from_bytes(data[6:8], 'big') != 52:
                raise ValueError('Expected Java 8 bytecode')
        if b'dm/ZeroProbe' not in jar.read('net/kdt/pojavlaunch/PojavLauncher.class'):
            raise ValueError('Missing probe call')
    home = app / 'java_runtimes/java-8-zero-openjdk'
    if 'JAVA_VERSION="1.8' not in (home / 'release').read_text():
        raise ValueError('Wrong Java runtime')
    for name in ('lib/jli/libjli.dylib', 'lib/server/libffi.8.dylib', 'lib/jvm.cfg'):
        if not (home / name).is_file():
            raise ValueError('Missing ' + name)
    vms = list((home / 'lib/server').glob('libjvm.dylib'))
    if not vms or not (home / 'lib/rt.jar').is_file():
        raise ValueError('Missing JVM or rt.jar')
    if not any(b'OpenJDK 64-Bit Zero VM' in vm.read_bytes() for vm in vms):
        raise ValueError('Expected OpenJDK Zero VM')
    print('DM package checks passed:', vms)

if __name__ == '__main__':
    verify(Path(sys.argv[1]))
