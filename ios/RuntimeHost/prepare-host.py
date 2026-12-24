"""Apply DM UI to a disposable checkout of the pinned Amethyst iOS host."""
from pathlib import Path
import shutil
import subprocess
import sys
import re
import json
import plistlib

REV = "f98c4133c72d39e06ceac42b57cc4477c52105fc"
root = Path(sys.argv[1]).resolve()
here = Path(__file__).resolve().parent
actual = subprocess.check_output(["git", "-C", str(root), "rev-parse", "HEAD"], text=True).strip()
if actual != REV:
    raise SystemExit("Unexpected Amethyst revision: " + actual)

def replace(path, old, new):
    text = path.read_text(encoding="utf8")
    if text.count(old) != 1:
        raise SystemExit("Unexpected source: " + str(path))
    path.write_bytes(text.replace(old, new).encode())

native = root / "Natives"
for name in ("DMHomeController.h", "DMHomeController.m"):
    shutil.copyfile(here / name, native / name)
shutil.copyfile(here / "HostHooks.m", native / "main_hook.m")
shutil.copyfile(here.parent / "DMApp/Resources/meadow.png", native / "resources/dm-meadow.png")
menu = native / "LauncherMenuViewController.m"
replace(menu, '#import "LauncherMenuViewController.h"', '#import "LauncherMenuViewController.h"\n#import "DMHomeController.h"')
replace(menu, "[LauncherMenuCustomItem vcClass:LauncherNewsViewController.class]",
        "[LauncherMenuCustomItem vcClass:DMHomeController.class]")
replace(menu, "indexPathForRow:1 inSection:0", "indexPathForRow:0 inSection:0")
replace(menu, "self.lastSelectedIndex = 1;", "self.lastSelectedIndex = 0;")
text = menu.read_text(encoding="utf8")
start = text.index('    if (getEntitlementValue(@"get-task-allow"))')
end = text.index("\n}", start)
text = text[:start] + text[end:]
start = text.index("- (void)enableJITWithAltKit {")
end = text.index("\n}", start) + 2
menu.write_bytes((text[:start] + text[end:]).encode())
cmake = native / "CMakeLists.txt"
replace(cmake, "add_executable(AngelAuraAmethyst", "add_executable(AngelAuraAmethyst\n  DMHomeController.m")
replace(cmake, "-rpath @executable_path/java_runtimes/java-8-openjdk/lib -rpath /usr/lib/jvm/java-8-openjdk/lib",
        "-rpath @executable_path/java_runtimes/java-8-openjdk/lib -rpath @executable_path/java_runtimes/java-17-openjdk/lib -rpath @executable_path/java_runtimes/java-21-openjdk/lib -rpath /usr/lib/jvm/java-8-openjdk/lib")
with cmake.open("a", encoding="utf8") as f:
    f.write('\nset_source_files_properties("${CMAKE_CURRENT_LIST_DIR}/DMHost.o" PROPERTIES EXTERNAL_OBJECT TRUE GENERATED TRUE)\n')
    f.write('target_sources(AngelAuraAmethyst PRIVATE "${CMAKE_CURRENT_LIST_DIR}/DMHost.o")\n')
    f.write('target_link_libraries(AngelAuraAmethyst PRIVATE "-Wl,-rpath,/usr/lib/swift" z)\n')
    f.write('if(DEFINED ENV{DM_SWIFT_LIB_DIR})\n')
    f.write('  target_link_directories(AngelAuraAmethyst PRIVATE "$ENV{DM_SWIFT_LIB_DIR}")\n')
    f.write('endif()\n')
    f.write('if(DEFINED ENV{DM_EASYTIER_LIB})\n')
    f.write('  target_link_libraries(AngelAuraAmethyst PRIVATE "$ENV{DM_EASYTIER_LIB}" "-framework Security" "-framework SystemConfiguration" "-lresolv" "-liconv" "-lc++")\n')
    f.write('endif()\n')
# Do not compile upstream library-validation bypass or platform patch components.
lines = cmake.read_text(encoding="utf8").splitlines(keepends=True)
excluded = {"dyld_bypass_validation.m", "dyld_patch_platform.m"}
if {line.strip() for line in lines if line.strip() in excluded} != excluded:
    raise SystemExit("Unexpected native source list")
cmake.write_bytes("".join(line for line in lines if line.strip() not in excluded).encode())

info = native / "Info.plist"
replace(info, "<key>CFBundleDisplayName</key>\n\t<string>Amethyst</string>",
        "<key>CFBundleDisplayName</key>\n\t<string>DM Launcher</string>")
replace(info, "<string>org.angelauramc.amethyst</string>", "<string>org.dmlauncher.ios</string>")
replace(info, '<key>MinimumOSVersion</key>\n\t<string>14.0</string>',
        '<key>MinimumOSVersion</key>\n\t<string>17.0</string>')
text = info.read_text(encoding="utf8")
for key in ("UISupportedInterfaceOrientations", "UISupportedInterfaceOrientations~ipad"):
    pattern = r"(<key>" + re.escape(key) + r"</key>\s*)<array>.*?</array>"
    text, count = re.subn(pattern, r"\1<array><string>UIInterfaceOrientationLandscapeLeft</string>"
                          r"<string>UIInterfaceOrientationLandscapeRight</string></array>", text, flags=re.S)
    if count != 1:
        raise SystemExit("Unexpected orientation key: " + key)
text = text.replace("</dict>\n</plist>", """<key>UIRequiresFullScreen</key><true/>
<key>NSLocalNetworkUsageDescription</key><string>用于 DM 房间联机。</string>
</dict>
</plist>""")
info.write_bytes(text.encode())
plist = plistlib.loads(info.read_bytes())
plist["CFBundleName"] = "DM Launcher"
for key in ("CFBundleIcons", "CFBundleIcons~ipad"):
    if key in plist:
        plist[key].pop("CFBundleAlternateIcons", None)
info.write_bytes(plistlib.dumps(plist, sort_keys=False))
iconset = native / "Assets.xcassets/AppIcon-Light.appiconset"
iconset.mkdir(parents=True, exist_ok=True)
shutil.copyfile(here / "Assets/DMIcon.png", iconset / "1024x1024.png")
for filename in ("1024x1024-Transparent.png", "1024x1024-Monochrome-White.png"):
    (iconset / filename).unlink(missing_ok=True)
(iconset / "Contents.json").write_text(json.dumps({
    "images": [{"filename": "1024x1024.png", "idiom": "universal", "platform": "ios", "size": "1024x1024"}],
    "info": {"author": "xcode", "version": 1}
}), encoding="utf8")
makefile = root / "Makefile"
text = makefile.read_text(encoding="utf8")
ldid_check = 'ifneq ($(call METHOD_DEPCHECK,ldid),1)\n$(error You need to install ldid)\nendif\n'
if text.count(ldid_check) != 1:
    raise SystemExit("Unexpected ldid prerequisite")
text = text.replace(ldid_check, "")
if "-DCMAKE_OSX_DEPLOYMENT_TARGET=14.0" not in text:
    raise SystemExit("Unexpected deployment target")
makefile.write_bytes(text.replace("-DCMAKE_OSX_DEPLOYMENT_TARGET=14.0",
                                  "-DCMAKE_OSX_DEPLOYMENT_TARGET=17.0").encode())

main = native / "main.m"
text = main.read_text(encoding="utf8")
start = text.index("bool init_checkForsubstrated()")
end = text.index("void init_logDeviceAndVer", start)
text = text[:start] + text[end:]
text = text.replace("isJailbroken = init_checkForJailbreak();", "isJailbroken = NO;")
text = text.replace("    init_hookUIKitConstructor();", "")
start = text.index("void init_setupHomeDirectory()")
end = text.index("int main(int argc", start)
text = text[:start] + """void init_setupHomeDirectory() {
    NSString *documents = [fm URLsForDirectory:NSDocumentDirectory inDomains:NSUserDomainMask].lastObject.path;
    setenv("HOME", NSHomeDirectory().UTF8String, 1);
    setenv("AME_HOME", documents.UTF8String, 1);
    NSString *gameRoot = [documents stringByAppendingPathComponent:@"Library/Application Support/minecraft"];
    setenv("GAME_DIR", gameRoot.UTF8String, 1);
}

""" + text[end:]
start = text.index("    if (!isJITEnabled(true) && argc == 2)")
end = text.index("\n    }", start) + len("\n    }")
text = text[:start] + text[end:]
start = text.index("    // If sandbox is disabled, W^X JIT can be enabled")
end = text.index("\n    @autoreleasepool", start)
text = text[:start] + text[end:]
main.write_bytes(text.encode())

# The host uses the interpreter and normal iOS library validation.
utils = native / "utils.m"
text = utils.read_text(encoding="utf8")
start = text.index("BOOL isJITEnabled(BOOL checkCSFlags)")
end = text.index("void openLink(", start)
text = text[:start] + "BOOL isJITEnabled(BOOL checkCSFlags) { return NO; }\n\n" + text[end:]
start = text.index("__attribute__((noinline,optnone,naked))")
text = text[:start] + """
void* JIT26CreateRegionLegacy(size_t len) { return NULL; }
void* JIT26PrepareRegion(void *addr, size_t len) { return NULL; }
void JIT26PrepareRegionForPatching(void *addr, size_t size) {}
void JIT26SetDetachAfterFirstBr(BOOL value) {}
void JIT26SendJITScript(NSString *script) {}
BOOL JIT26IsLikelyDebuggerKeepAttached(void) { return NO; }
BOOL DeviceCanCreateRXMap(void) { return NO; }
BOOL DeviceHasTXMReal(void) { return NO; }
__exported BOOL DeviceHasTXM(void) { return NO; }
JITFlags DeviceGetJITFlags(BOOL refresh) { return 0; }
BOOL DeviceHasJITFlags(JITFlags flags) { return NO; }
"""
utils.write_bytes(text.encode())

launcher = native / "JavaLauncher.m"
text = launcher.read_text(encoding="utf8")
start = text.index("\n", text.index("int launchJVM("))
end = text.index("    BOOL launchJar = NO;", start)
text = text[:start] + "\n    init_loadDefaultEnv();\n\n" + text[end:]
launcher.write_bytes(text.encode())
replace(launcher, '    init_loadCustomJvmFlags(&margc, (const char **)margv);',
        '    // Keep the interpreter configuration controlled by the host.')
replace(launcher, """    // On iOS 26, use mirror mapped JIT by default
    if (@available(iOS 26.0, *)) {
        margv[++margc] = "-XX:+MirrorMappedCodeCache";
    }
""", "")
replace(launcher, """gameDir = [NSString stringWithFormat:@"%s/instances/%@/%@",
            getenv("AME_HOME"), getPrefObject(@"general.game_directory"),
            [PLProfiles resolveKeyForCurrentProfile:@"gameDir"]]
            .stringByStandardizingPath;""",
        """gameDir = [NSString stringWithFormat:@"%s/DM/instances/%@",
            getenv("GAME_DIR"), [PLProfiles resolveKeyForCurrentProfile:@"gameDir"]]
            .stringByStandardizingPath;
        [fm createDirectoryAtPath:gameDir withIntermediateDirectories:YES attributes:nil error:nil];""")
replace(launcher, "NSString *javaHome = getSelectedJavaHome(defaultJRETag, minVersion);",
        """NSString *javaHome = (minVersion == 8 || minVersion == 17 || minVersion == 21)
        ? [NSBundle.mainBundle.bundlePath stringByAppendingPathComponent:
            [NSString stringWithFormat:@"java_runtimes/java-%ld-openjdk", (long)minVersion]]
        : nil;""")
replace(launcher, '    margv[++margc] = [NSString stringWithFormat:@"-Duser.dir=%@", gameDir].UTF8String;',
        """    margv[++margc] = [NSString stringWithFormat:@"-Duser.dir=%@", gameDir].UTF8String;
    const char *joinPort = getenv("DM_JOIN_PORT");
    if (joinPort && atoi(joinPort) > 0 && atoi(joinPort) <= 65535) {
        margv[++margc] = [NSString stringWithFormat:@"-Ddm.join.port=%d", atoi(joinPort)].UTF8String;
    }
    unsetenv("DM_JOIN_PORT");""")
replace(launcher, '    margv[++margc] = "-cp";',
        '    margv[++margc] = "-Xint";\n    margv[++margc] = "-cp";')

# Allow an installed inherited base to launch offline if the remote catalog is unavailable.
download = native / "MinecraftResourceDownloadTask.m"
replace(download, '''            version = (id)[MinecraftResourceUtils findVersion:json[@"inheritsFrom"] inList:remoteVersionList];
            path = [NSString stringWithFormat:@"%1$s/versions/%2$@/%2$@.json", getenv("GAME_DIR"), json[@"inheritsFrom"]];''',
        '''            version = (id)[MinecraftResourceUtils findVersion:json[@"inheritsFrom"] inList:remoteVersionList];
            path = [NSString stringWithFormat:@"%1$s/versions/%2$@/%2$@.json", getenv("GAME_DIR"), json[@"inheritsFrom"]];
            if (!version && [NSFileManager.defaultManager fileExistsAtPath:path]) {
                completionBlock();
                return;
            }''')
            
java = root / "JavaApp"
replace(java / "src/launcher/net/kdt/pojavlaunch/Tools.java", "        return argsFromJson;",
        """        String port = System.getProperty("dm.join.port");
        if (port != null && port.matches("[0-9]{1,5}")) {
            List<String> args = new ArrayList<String>(java.util.Arrays.asList(argsFromJson));
            args.add("--server"); args.add("127.0.0.1");
            args.add("--port"); args.add(port);
            return args.toArray(new String[0]);
        }
        return argsFromJson;""")
probe = java / "src/launcher/dm/ZeroProbe.java"
probe.parent.mkdir(parents=True, exist_ok=True)
shutil.copyfile(here.parent / "ZeroProbe.java", probe)
replace(java / "src/launcher/net/kdt/pojavlaunch/PojavLauncher.java",
        "public static void main(String[] args) throws Throwable {",
        "public static void main(String[] args) throws Throwable {\n        dm.ZeroProbe.check();")
replace(java / "Makefile", "$(OUTPUTDIR)/launcher.jar: $(CLASSES) check_empty_classes",
        "$(OUTPUTDIR)/launcher.jar: $(CLASSES) check_empty_classes\n\t@$(BOOTJDK)/javac -d $(OUTPUTDIR)/launcher $(SOURCEDIR)/launcher/dm/ZeroProbe.java")

navigation = native / "LauncherNavigationController.m"
# Installer windows must use the same interpreter-only launch path as games.
replace(navigation, '''    [self invokeAfterJITEnabled:^{
        vc.modalPresentationStyle = UIModalPresentationFullScreen;
        NSLog(@"[ModInstaller] launching %@", vc.filepath);
        [self presentViewController:vc animated:YES completion:nil];
    }];''', '''    vc.modalPresentationStyle = UIModalPresentationFullScreen;
    NSLog(@"[ModInstaller] launching %@", vc.filepath);
    [self presentViewController:vc animated:YES completion:nil];''')
replace(navigation, "- (void)launchMinecraft:(UIButton *)sender {",
        """- (void)dmLaunchProfile:(NSString *)name version:(NSString *)version identifier:(NSString *)identifier {
    if (![[NSUUID alloc] initWithUUIDString:identifier] || !version.length || version.length > 200 ||
        [version rangeOfCharacterFromSet:[[NSCharacterSet characterSetWithCharactersInString:
            @"ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789._+-"] invertedSet]].location != NSNotFound ||
        [version isEqualToString:@"."] || [version isEqualToString:@".."]) return;
    // A loader profile inherits a Mojang version which may not be installed yet.
    const char *gameRoot = getenv("GAME_DIR");
    if (!gameRoot) { showDialog(@"DM Launcher", @"Game directory is unavailable."); return; }
    NSString *root = @(gameRoot);
    NSString *jsonPath = [root stringByAppendingPathComponent:
        [NSString stringWithFormat:@"versions/%@/%@.json", version, version]];
    NSData *localData = [NSData dataWithContentsOfFile:jsonPath];
    NSDictionary *local = localData ? [NSJSONSerialization JSONObjectWithData:localData options:0 error:nil] : nil;
    NSString *base = [local isKindOfClass:NSDictionary.class] ? local[@"inheritsFrom"] : nil;
    NSString *required = base ?: version;
    if (![required isKindOfClass:NSString.class] || !required.length ||
        [required rangeOfCharacterFromSet:[[NSCharacterSet characterSetWithCharactersInString:
            @"ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789._+-"] invertedSet]].location != NSNotFound ||
        [required isEqualToString:@"."] || [required isEqualToString:@".."]) {
        showDialog(@"DM Launcher", @"Invalid base version."); return;
    }
    NSString *basePath = [root stringByAppendingPathComponent:
        [NSString stringWithFormat:@"versions/%@/%@.json", required, required]];
    BOOL hasLocal = [NSFileManager.defaultManager fileExistsAtPath:basePath];
    BOOL hasRemote = NO;
    for (NSDictionary *entry in remoteVersionList) {
        if ([entry[@"id"] isEqual:required]) { hasRemote = YES; break; }
    }
    if (!hasLocal && !hasRemote) {
        AFHTTPSessionManager *manager = [AFHTTPSessionManager manager];
        [manager GET:@"https://piston-meta.mojang.com/mc/game/version_manifest_v2.json"
           parameters:nil headers:nil progress:nil success:^(NSURLSessionTask *task, NSDictionary *response) {
            NSArray *versions = response[@"versions"];
            if (![versions isKindOfClass:NSArray.class]) {
                showDialog(@"DM Launcher", @"Version catalog could not be loaded."); return;
            }
            if (!remoteVersionList) remoteVersionList = [NSMutableArray new];
            [remoteVersionList addObjectsFromArray:versions];
            BOOL found = NO;
            for (NSDictionary *entry in versions) {
                if ([entry[@"id"] isEqual:required]) { found = YES; break; }
            }
            if (found) [self dmLaunchProfile:name version:version identifier:identifier];
            else showDialog(@"DM Launcher", @"The requested version is not in the catalog.");
        } failure:^(NSURLSessionTask *task, NSError *error) {
            showDialog(@"DM Launcher", error.localizedDescription);
        }];
        return;
    }
    NSString *key = [@"DM-" stringByAppendingString:identifier];
    NSMutableDictionary *profile = [@{@"name": key, @"lastVersionId": version,
                                     @"gameDir": identifier} mutableCopy];
    NSMutableDictionary *profiles = [PLProfiles.current.profiles mutableCopy] ?: [NSMutableDictionary new];
    profiles[key] = profile;
    PLProfiles.current.profileDict[@"profiles"] = profiles;
    PLProfiles.current.selectedProfileName = key;
    [PLProfiles.current save];
    [self reloadProfileList];
    self.versionTextField.text = key;
    UIButton *sender = self.buttonInstall ?: (UIButton *)self.buttonInstallItem.buttonGlassView;
    [self launchMinecraft:sender];
}

- (void)launchMinecraft:(UIButton *)sender {""")
text = navigation.read_text(encoding="utf8")
replace(navigation, """            [self invokeAfterJITEnabled:^{
                UIKit_launchMinecraftSurfaceVC(self.view.window, metadata);
            }];""",
        """            NSInteger javaMajor = [metadata[@"javaVersion"][@"majorVersion"] integerValue];
            if (javaMajor != 8 && javaMajor != 17 && javaMajor != 21) {
                showDialog(@"DM Launcher", @"This version requires a Java runtime that is not bundled.");
            } else {
                UIKit_launchMinecraftSurfaceVC(self.view.window, metadata);
            }""")
text = navigation.read_text(encoding="utf8")
start = text.index("- (void)invokeAfterJITEnabled:(void(^)(void))handler {")
end = text.index("\n}", start) + 2
text = text[:start] + """- (void)invokeAfterJITEnabled:(void(^)(void))handler {
    NSString *jvm = [NSBundle.mainBundle.bundlePath
        stringByAppendingPathComponent:@"java_runtimes/java-8-openjdk/lib/server/libjvm.dylib"];
    if ([NSFileManager.defaultManager fileExistsAtPath:jvm]) {
        handler();
        return;
    }
    UIAlertController *alert = [UIAlertController alertControllerWithTitle:@"DM Launcher"
        message:@"当前运行环境未授权 Java 所需的执行模式。请使用支持的开发签名和运行环境。"
        preferredStyle:UIAlertControllerStyleAlert];
    [alert addAction:[UIAlertAction actionWithTitle:@"确定" style:UIAlertActionStyleDefault handler:nil]];
    [self presentViewController:alert animated:YES completion:nil];
}""" + text[end:]
navigation.write_bytes(text.encode())

surface = native / "SurfaceViewController+Navigation.m"
replace(surface, '#import "SurfaceViewController.h"',
        '#import "SurfaceViewController.h"\n#import "DMHost-Swift.h"')
replace(surface,
        'self.menuArray = @[@"game.menu.force_close", @"game.menu.log_output", @"game.menu.custom_controls", @"Settings"];',
        'self.menuArray = @[@"game.menu.force_close", @"game.menu.log_output", @"game.menu.custom_controls", @"Settings", @"DM 联机"];')
replace(surface, """        case 3:
            [self actionOpenPreferences];
            break;""", """        case 3:
            [self actionOpenPreferences];
            break;
        case 4:
            [DMHostFactory presentRoomFrom:self];
            break;""")

split = native / "LauncherSplitViewController.m"
replace(split, '#import "LauncherSplitViewController.h"',
        '#import "LauncherSplitViewController.h"\n#import "DMHomeController.h"')
replace(split, 'initWithRootViewController:[[LauncherProfilesViewController alloc] init]',
        'initWithRootViewController:[[DMHomeController alloc] init]')
text = split.read_text(encoding="utf8")
start = text.index("- (void)changeDisplayModeForSize:(CGSize)size {")
end = text.index("\n}", start) + 2
text = text[:start] + """- (void)changeDisplayModeForSize:(CGSize)size {
    self.preferredDisplayMode = UISplitViewControllerDisplayModeSecondaryOnly;
}""" + text[end:]
split.write_bytes(text.encode())
