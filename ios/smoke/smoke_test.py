"""Desktop-only regression checks for smoke/ files. Does NOT validate iOS Simulator."""
import plistlib
import re
import subprocess as sp
from pathlib import Path
from tempfile import TemporaryDirectory
from zipfile import ZipFile

ios_root = Path(__file__).resolve().parent.parent
smoke_sh = (ios_root / "smoke.sh").read_text(encoding="utf-8")
main_m = (ios_root / "smoke/main.m").read_text(encoding="utf-8")

# 1. Info.plist embedded in smoke.sh is valid and uses probe bundle id.
plist_xml = smoke_sh.split("<<'PLIST'\n", 1)[1].split("\nPLIST", 1)[0]
info = plistlib.loads(plist_xml.encode("utf-8"))
assert info["CFBundleIdentifier"] == "org.dmlauncher.probe"
assert info["CFBundleSupportedPlatforms"] == ["iPhoneSimulator"]
assert info["CFBundleExecutable"] == "DMProbe"
print("PASS: smoke.sh Info.plist valid")

# 2. Static checks on smoke/main.m safety guards.
assert "stringWithUTF8String:dlerror()" not in main_m, "Unsafe unchecked dlerror()"
assert "ExceptionClear" in main_m, "Missing ExceptionClear after ExceptionDescribe"
assert "(jint)flags.count" in main_m, "nOptions should derive from flags.count"
assert re.search(r"if\s*\(!env\)", main_m), "Missing NULL JNIEnv guard"
print("PASS: smoke/main.m static safety checks")

# 3. Java 8 bytecode + JarProbe positive and negative paths.
with TemporaryDirectory() as tmp:
    base = Path(tmp)
    classes, plugin, bad_plugin = base / "classes", base / "plugin", base / "bad_plugin"
    classes.mkdir()
    plugin.mkdir()
    bad_plugin.mkdir()

    for dest, files in [
        (classes, ["ZeroProbe.java", "InterpreterCheck.java", "ProbeTest.java", "smoke/JarProbe.java"]),
        (plugin, ["smoke/Example.java"]),
    ]:
        sp.run(["javac", "-source", "8", "-target", "8", "-d", str(dest), *files],
               cwd=ios_root, check=True)

    # Verify Java 8 class file major version (52).
    for cls_path in [
        classes / "dm/JarProbe.class",
        classes / "dm/ZeroProbe.class",
        classes / "dm/ZeroProbe$Loader.class",
        classes / "dm/ZeroProbe$Payload.class",
        plugin / "fixture/Example.class",
    ]:
        data = cls_path.read_bytes()
        assert data[:4] == bytes.fromhex("cafebabe"), f"Bad magic: {cls_path}"
        major = int.from_bytes(data[6:8], "big")
        assert major == 52, f"Expected major version 52, got {major}: {cls_path}"
    print("PASS: Java 8 bytecode major version == 52")

    # Happy path
    jar = base / "example.jar"
    with ZipFile(jar, "w") as out:
        out.write(plugin / "fixture/Example.class", "fixture/Example.class")
        out.writestr("META-INF/services/java.util.concurrent.Callable", "fixture.Example\n")
    ok = sp.run(["java", "-Xint", "-cp", str(classes), "dm.ProbeTest", str(jar)],
                capture_output=True, text=True)
    assert ok.returncode == 0, ok.stderr
    assert "[DM] External JAR service OK" in ok.stderr
    print("PASS: valid external JAR service OK")

    # Empty JAR -> NoSuchElementException
    with ZipFile(jar, "w"):
        pass
    empty = sp.run(["java", "-Xint", "-cp", str(classes), "dm.ProbeTest", str(jar)],
                   capture_output=True, text=True)
    assert empty.returncode != 0 and "NoSuchElementException" in empty.stderr, empty.stderr
    print("PASS: empty JAR rejected (NoSuchElementException)")

    # Missing JAR -> FileNotFoundException
    missing = base / "missing.jar"
    miss = sp.run(["java", "-Xint", "-cp", str(classes), "dm.ProbeTest", str(missing)],
                  capture_output=True, text=True)
    assert miss.returncode != 0 and "FileNotFoundException" in miss.stderr, miss.stderr
    print("PASS: missing JAR rejected (FileNotFoundException)")

    # Empty path -> IllegalArgumentException
    blank = sp.run(["java", "-Xint", "-cp", str(classes), "dm.ProbeTest", ""],
                   capture_output=True, text=True)
    assert blank.returncode != 0 and "IllegalArgumentException" in blank.stderr, blank.stderr
    print("PASS: empty JAR path rejected (IllegalArgumentException)")

    # Wrong return value -> IllegalStateException: Provider check failed
    bad_src = bad_plugin / "BadExample.java"
    bad_src.write_text(
        "package fixture;\n"
        "public final class BadExample implements java.util.concurrent.Callable<String> {\n"
        "    public String call() { return \"WRONG\"; }\n"
        "}\n",
        encoding="utf-8",
    )
    sp.run(["javac", "-source", "8", "-target", "8", "-d", str(bad_plugin), str(bad_src)],
           check=True)
    bad_jar = base / "bad.jar"
    with ZipFile(bad_jar, "w") as out:
        out.write(bad_plugin / "fixture/BadExample.class", "fixture/BadExample.class")
        out.writestr("META-INF/services/java.util.concurrent.Callable", "fixture.BadExample\n")
    wrong = sp.run(["java", "-Xint", "-cp", str(classes), "dm.ProbeTest", str(bad_jar)],
                   capture_output=True, text=True)
    assert wrong.returncode != 0 and "Provider check failed" in wrong.stderr, wrong.stderr
    print("PASS: wrong provider output rejected (Provider check failed)")
