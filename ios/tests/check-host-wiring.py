from pathlib import Path
import hashlib
import re
import zipfile

root = Path(__file__).resolve().parents[1]
factory = (root / "DMApp" / "DMHostFactory.swift").read_text(encoding="utf-8")
launcher = (root / "DMApp" / "DMLauncher.swift").read_text(encoding="utf-8")
native = (root / "RuntimeHost" / "DMHomeController.m").read_text(encoding="utf-8")
easytier_build = (root / "DMApp" / "build-easytier.sh").read_text(encoding="utf-8")
host_build = (root / "RuntimeHost" / "build-host.sh").read_text(encoding="utf-8")
easytier_zip = root.parent / "src" / "DMLauncher" / "components" / "easytier" / "EasyTier-DM-no-pcap-source.zip"

checks = {
    "Objective-C selector retained": "@objc(makeWithLaunch:install:account:)" in factory,
    "SwiftUI account environment uses the observable account object": ".environmentObject(Self.account)" in factory,
    "native account callback is kept separate": "nativeAccount: openAccount" in factory,
    "launcher expects the Microsoft account environment object": "@EnvironmentObject var account: MicrosoftAccount" in launcher,
    "Objective-C host calls the generated factory selector": "makeWithLaunch:^(NSString *name" in native,
}
for label, passed in checks.items():
    print(("PASS" if passed else "FAIL") + ": " + label)
if not all(checks.values()):
    raise SystemExit(1)

signature = re.search(r"public static func make\((.*?)\) -> UIViewController", factory, re.S)
if signature is None or not re.search(r"openAccount:\s*@escaping\s*\(\) -> Void", signature.group(1)):
    raise SystemExit("FAIL: account callback parameter still shadows the account object")
print("PASS: account callback does not shadow the account object")

if not easytier_zip.is_file():
    raise SystemExit("FAIL: pinned EasyTier corresponding source archive is missing")
if hashlib.sha256(easytier_zip.read_bytes()).hexdigest() != "79175ce8c00194f7003ff2fc4571e02e2b483dc877675f68c86e90275a373ae1":
    raise SystemExit("FAIL: pinned EasyTier source archive hash mismatch")
with zipfile.ZipFile(easytier_zip) as archive:
    cargo = archive.read("EasyTier-2.6.4-DM/easytier-contrib/easytier-ffi/Cargo.toml").decode("utf-8").replace("\r\n", "\n")
    license_text = archive.read("EasyTier-2.6.4-DM/LICENSE")
if '[lib]\ncrate-type = ["cdylib"]' not in cargo:
    raise SystemExit("FAIL: EasyTier FFI crate is not configured as a dynamic library")
if license_text != (root / "RuntimeHost/licenses/easytier/LICENSE").read_bytes():
    raise SystemExit("FAIL: staged EasyTier LGPL text differs from corresponding source")
if "--crate-type staticlib" in easytier_build or "libeasytier_ffi.dylib" not in easytier_build:
    raise SystemExit("FAIL: EasyTier iOS build is not using its dynamic library output")
if "licenses/easytier/EasyTier-DM-no-pcap-source.zip" not in host_build:
    raise SystemExit("FAIL: EasyTier source archive is not staged with the app")
print("PASS: EasyTier LGPL FFI uses dynamic linking and stages corresponding source")
