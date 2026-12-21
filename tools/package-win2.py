from pathlib import Path
import subprocess,zipfile,hashlib
import tempfile,os,sys
import windows_sign
signed='--signed' in sys.argv or bool(os.getenv('DM_SIGN_THUMBPRINT'))
if signed:
 windows_sign.preflight()
 os.environ['DM_BUILD_SIGNED']='1'
else:
 os.environ.pop('DM_BUILD_SIGNED',None)
os.chdir(Path(__file__).resolve().parents[1])
Path('artifacts').mkdir(exist_ok=True)
subprocess.run([sys.executable,'tools/RoomAccountAgent/build.py'],check=True)
d=Path(tempfile.mkdtemp(prefix='win2-',dir='artifacts'))

subprocess.run(['dotnet','publish','src/DMLauncher/DMLauncher.csproj','-c','Release','-r','win-x64','--self-contained','true','-p:DMOpenBuild=true','-p:PublishReadyToRun=false','-o',str(d)],check=True)
(d/'DMLauncher.exe').rename(d/'DMDesktop.exe')
icon=str(Path('src/DMLauncher/assets/dm.ico'))
subprocess.run([r'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe','/nologo','/target:winexe','/platform:x64','/optimize+','/win32icon:'+icon,'/resource:'+icon+',dm.ico','/out:'+str(d/'DMLauncher.exe'),str(Path('tools/Bootstrap.cs'))],check=True)
subprocess.run([r'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe','/nologo','/target:winexe','/optimize+','/r:System.IO.Compression.dll','/out:'+str(d/'ApplyUpdate.exe'),str(Path('tools/ApplyUpdate.cs'))],check=True)
if signed:
 windows_sign.sign(*(d/name for name in ['DMLauncher.dll','DMDesktop.exe','ApplyUpdate.exe','DMLauncher.exe']))
archive=Path('artifacts/DM-Launcher-V1.0.1-Windows-x64-u3.zip')
if signed:archive=archive.with_name(archive.stem+'-signed.zip')
with zipfile.ZipFile(archive,'w',zipfile.ZIP_DEFLATED,compresslevel=5) as z:
 for f in sorted(d.rglob('*')):
  if f.is_file() and f.suffix!='.pdb':z.write(f,Path('DM-Launcher-V1.0.1')/f.relative_to(d))
subprocess.run([sys.executable,'-X','utf8','tools/build-windows-setup.py',hashlib.sha256(archive.read_bytes()).hexdigest()],check=True)
