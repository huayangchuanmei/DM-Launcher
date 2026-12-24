"""Apply the DM Java 8 Zero experiment only to a disposable MaLauncher tree."""
from pathlib import Path
import sys, shutil

def prepare(root):
    make = root / 'Makefile'
    java = root / 'JavaApp'
    entry = java / 'src/launcher/net/kdt/pojavlaunch/PojavLauncher.java'
    jmake = java / 'Makefile'
    cmake = root / 'Natives/CMakeLists.txt'
    paths = '-rpath @executable_path/java_runtimes/java-8-zero-openjdk/lib -rpath @executable_path/java_runtimes/java-8-zero-openjdk/lib/server'
    edits = [
        (cmake, '-rpath @executable_path/java_runtimes/java-8-openjdk/lib', paths),
        (cmake, 'CMAKE_EXE_LINKER_FLAGS} -rpath @executable_path/Frameworks', 'CMAKE_EXE_LINKER_FLAGS} ' + paths + ' -rpath @executable_path/Frameworks'),
        (make, 'tar -xJf java8-zero.tar.xz',
         'echo "36d2d311e93dd26ef9fa73e7ebe9f8c5cf9fb4ee25e0365e2f16e6e05c3fb288  java8-zero.tar.xz" | shasum -a 256 -c - || exit 1; tar -xJf java8-zero.tar.xz'),
        (root / 'Natives/Info.plist', '<string>com.tomatheloser.malauncher</string>',
         '<string>org.dmlauncher.zero.test</string>'),
        (root / 'Natives/JavaLauncher.m',
         'NSString *javaHome = getSelectedJavaHome(defaultJRETag, minVersion);',
         """NSString *javaHome = [NSBundle.mainBundle.bundlePath
        stringByAppendingPathComponent:@"java_runtimes/java-8-zero-openjdk"];
    if (minVersion > 8 || ![[NSFileManager defaultManager] fileExistsAtPath:
            [javaHome stringByAppendingPathComponent:@"lib/jli/libjli.dylib"]]) {
        UIKit_returnToSplitView();
        showDialog(@"DM Zero", @"Requires bundled Java 8 Zero and a Java 8 profile.");
        return 1;
    }
    NSLog(@"[DM] Selected bundled Java 8 Zero");"""),
        (make, 'ldid -S$(SOURCEDIR)/entitlements.sideload.xml', 'ldid -S'),
        (make, ' && [ ! -f "java-8-zero-openjdk/release" ]', ''),
        (entry, 'com.apple.eawt.Application.getApplication();', 'Class.forName("com.apple.eawt.Application").getMethod("getApplication").invoke(null);'),
        (entry, 'public static void main(String[] args) throws Throwable {',
         'public static void main(String[] args) throws Throwable {\n        dm.ZeroProbe.check();'),
        # The upstream recipe normally copies only the outer class.
        (jmake, '$(OUTPUTDIR)/launcher.jar: $(CLASSES)',
         '$(OUTPUTDIR)/launcher.jar: $(CLASSES)\n\t@$(BOOTJDK)/javac -d $(OUTPUTDIR)/launcher $(SOURCEDIR)/launcher/dm/ZeroProbe.java'),
    ]
    changes = {}
    for path, old, new in edits:
        data = changes.get(path) or path.read_text(encoding='utf8')
        if data.count(old) != 1 or (old in new and new in data):
            raise ValueError('Unexpected or already modified source: ' + str(path))
        changes[path] = data.replace(old, new)
    info = root / 'Natives/Info.plist'
    import re
    changes[info] = re.sub(r'(<key>CFBundleDisplayName</key>\s*<string>)MaLauncher', r'\1DM Zero', changes[info])
    probe = java / 'src/launcher/dm/ZeroProbe.java'
    probe.parent.mkdir(parents=True, exist_ok=True)
    if probe.exists():
        raise FileExistsError(probe)
    shutil.copyfile(Path(__file__).with_name('ZeroProbe.java'), probe)
    for path, data in changes.items():
        path.write_bytes(data.encode('utf8'))

if __name__ == '__main__':
    prepare(Path(sys.argv[1]))
