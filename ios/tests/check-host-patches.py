"""Check host patch application against objects in a local Amethyst checkout."""
import json
import pathlib
import plistlib
import subprocess
import sys
import tempfile

repo = pathlib.Path(sys.argv[1]).resolve()
here = pathlib.Path(__file__).resolve().parents[1]
revision = "f98c4133c72d39e06ceac42b57cc4477c52105fc"
files = [
    "Makefile", "Natives/CMakeLists.txt", "Natives/Info.plist",
    "Natives/LauncherMenuViewController.m", "Natives/main.m", "Natives/utils.m",
    "Natives/JavaLauncher.m", "Natives/MinecraftResourceDownloadTask.m",
    "Natives/LauncherNavigationController.m", "Natives/SurfaceViewController+Navigation.m",
    "Natives/LauncherSplitViewController.m", "JavaApp/Makefile",
    "JavaApp/src/launcher/net/kdt/pojavlaunch/Tools.java",
    "JavaApp/src/launcher/net/kdt/pojavlaunch/PojavLauncher.java",
]

with tempfile.TemporaryDirectory() as temp:
    root = pathlib.Path(temp)
    for name in files:
        dest = root / name
        dest.parent.mkdir(parents=True, exist_ok=True)
        dest.write_bytes(subprocess.check_output(["git", "-C", str(repo), "show", revision + ":" + name]))
    (root / "Natives/resources").mkdir()
    script = here / "RuntimeHost/prepare-host.py"
    source = script.read_text(encoding="utf8")
    check = 'actual = subprocess.check_output(["git", "-C", str(root), "rev-parse", "HEAD"], text=True).strip()'
    assert source.count(check) == 1
    source = source.replace(check, "actual = " + repr(revision))
    old_args = sys.argv
    try:
        sys.argv = [str(script), str(root)]
        exec(compile(source, str(script), "exec"), {"__file__": str(script), "__name__": "__main__"})
    finally:
        sys.argv = old_args
    info = plistlib.loads((root / "Natives/Info.plist").read_bytes())
    assert info["CFBundleDisplayName"] == "DM Launcher"
    icon = root / "Natives/Assets.xcassets/AppIcon-Light.appiconset"
    assert json.loads((icon / "Contents.json").read_text())["images"][0]["filename"] == "1024x1024.png"
    launcher = (root / "Natives/JavaLauncher.m").read_text()
    cmake = (root / "Natives/CMakeLists.txt").read_text()
    assert "dyld_bypass_validation.m" not in cmake and "dyld_patch_platform.m" not in cmake
    assert 'target_link_libraries(AngelAuraAmethyst PRIVATE "-Wl,-rpath,/usr/lib/swift" z)' in cmake
    assert 'target_link_libraries(AngelAuraAmethyst PRIVATE "$ENV{DM_EASYTIER_LIB}"' in cmake
    launch = launcher.split("int launchJVM(", 1)[1]
    assert "init_loadDefaultEnv();" in launch and '"-Xint"' in launch
    assert "init_loadCustomJvmFlags(&margc" not in launch
    assert "init_bypassDyldLibValidation" not in launch
    assert "java_runtimes/java-17-openjdk/lib" in cmake
    assert "java_runtimes/java-21-openjdk/lib" in cmake
    assert 'java_runtimes/java-%ld-openjdk' in launcher
    assert 'minVersion == 8 || minVersion == 17 || minVersion == 21' in launcher
    assert 'javaMajor != 8 && javaMajor != 17 && javaMajor != 21' in (root / "Natives/LauncherNavigationController.m").read_text(encoding="utf8")
    navigation = (root / "Natives/LauncherNavigationController.m").read_text(encoding="utf8")
    assert "[self invokeAfterJITEnabled:" not in navigation
    assert "[ModInstaller] launching" in navigation
    assert 'UIKit_launchMinecraftSurfaceVC(self.view.window, metadata);\n            }' in navigation
    assert 'else [self invokeAfterJITEnabled:' not in navigation
    assert "completionBlock();" in (root / "Natives/MinecraftResourceDownloadTask.m").read_text()
    print("PASS: pinned host patches, interpreter configuration, plist and icon")
