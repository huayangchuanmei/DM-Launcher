"""Build unsigned x64 MSIX. Pass Partner Center identity JSON for submission."""
import json, os, subprocess, sys, tempfile, zipfile
from pathlib import Path
from xml.sax.saxutils import escape, quoteattr
from PIL import Image

root = Path(__file__).resolve().parents[1]
os.chdir(root)
identity = json.loads(Path(sys.argv[1]).read_text(encoding="utf-8-sig")) if len(sys.argv)>1 else {
    "Name":"DM.Launcher.LocalCheck", "Publisher":"CN=DM Launcher Local Check",
    "PublisherDisplayName":"DM Launcher", "DisplayName":"DM Launcher"}
sdk = Path(os.environ["ProgramFiles(x86)"])/"Windows Kits/10/bin"
makeappx = max(sdk.glob("10.*/x64/makeappx.exe"), key=lambda p:tuple(map(int,p.parents[1].name.split("."))))
out = root/"artifacts"/"msix-check"
out.mkdir(parents=True,exist_ok=True)
package = out/("DM-Launcher-V1.0.1-x64-"+("PartnerCenter" if len(sys.argv)>1 else "LocalCheck")+".msix")
with tempfile.TemporaryDirectory(dir=out) as work:
    app = Path(work)/"app"
    subprocess.run(["dotnet","publish","src/DMLauncher/DMLauncher.csproj","-c","Release","-r","win-x64",
                    "--self-contained","true","-p:DMStore=true","-p:DMOpenBuild=true","--no-restore","-o",app],check=True)
    for f in app.rglob("*"):
        if f.is_file() and f.suffix.lower() in {".pdb",".py",".java"}:
            f.unlink()
    icons=app/"StoreAssets"
    icons.mkdir()
    with Image.open("src/DMLauncher/assets/dm.ico") as logo:
        for size in (44,50,150):
            logo.convert("RGBA").resize((size,size),Image.Resampling.LANCZOS).save(icons/f"Logo{size}.png")
    name=quoteattr(identity["Name"])
    publisher=quoteattr(identity["Publisher"])
    title=identity["DisplayName"]
    manifest=fr'''<?xml version="1.0" encoding="utf-8"?>
<Package xmlns="http://schemas.microsoft.com/appx/manifest/foundation/windows10"
 xmlns:uap="http://schemas.microsoft.com/appx/manifest/uap/windows10"
 xmlns:rescap="http://schemas.microsoft.com/appx/manifest/foundation/windows10/restrictedcapabilities"
 IgnorableNamespaces="uap rescap">
 <Identity Name={name} Publisher={publisher} Version="1.0.1.0" ProcessorArchitecture="x64"/>
 <Properties><DisplayName>{escape(title)}</DisplayName><PublisherDisplayName>{escape(identity["PublisherDisplayName"])}</PublisherDisplayName><Logo>StoreAssets\Logo50.png</Logo></Properties>
 <Dependencies><TargetDeviceFamily Name="Windows.Desktop" MinVersion="10.0.19041.0" MaxVersionTested="10.0.26100.0"/></Dependencies>
 <Resources><Resource Language="zh-CN"/></Resources>
 <Applications>
  <Application Id="DMLauncher" Executable="DMLauncher.exe" EntryPoint="Windows.FullTrustApplication">
   <uap:VisualElements DisplayName={quoteattr(title)} Description="管理游戏实例、模组与好友联机" BackgroundColor="transparent"
    Square150x150Logo="StoreAssets\Logo150.png" Square44x44Logo="StoreAssets\Logo44.png"/>
   <Extensions><uap:Extension Category="windows.protocol"><uap:Protocol Name="dmjoin"/></uap:Extension></Extensions>
  </Application>
 </Applications>
 <Capabilities><rescap:Capability Name="runFullTrust"/></Capabilities>
</Package>'''
    (app/"AppxManifest.xml").write_text(manifest,encoding="utf-8")
    dll=(app/"DMLauncher.dll").read_bytes()
    if b"DMLauncher.Distribution.CurseForgeKey" in dll or "ApplyUpdate.exe".encode("utf-16le") in dll:
        raise ValueError("Unexpected distribution credential or external updater")
    if any(f.name.lower()=="applyupdate.exe" or f.suffix.lower() in {".key",".pfx",".jks"} for f in app.rglob("*")):
        raise ValueError("Unexpected sensitive file or updater")
    temp=Path(work)/"unsigned.msix"
    subprocess.run([makeappx,"pack","/d",app,"/p",temp,"/o"],check=True)
    with zipfile.ZipFile(temp) as z:
        if z.testzip() or not {"AppxManifest.xml","DMLauncher.exe","DMLauncher.dll","AppxBlockMap.xml"}<=set(z.namelist()):
            raise ValueError("Invalid MSIX")
    temp.replace(package)
    print(package)

