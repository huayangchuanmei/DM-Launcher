from pathlib import Path
import hashlib,zipfile,subprocess,sys
root=Path(__file__).resolve().parents[1]
work=root/'artifacts/setup-build-u3'
work.mkdir(exist_ok=True)
archive=root/'artifacts/DM-Launcher-V1.0.1-Windows-x64-u3.zip'
import os,windows_sign
signed=os.environ.get('DM_BUILD_SIGNED')=='1'
if signed:
    windows_sign.preflight()
    archive=archive.with_name(archive.stem+'-signed.zip')
if hashlib.sha256(archive.read_bytes()).hexdigest()!=(sys.argv[1] if len(sys.argv)==2 else '2b24ae36fdf5c4dfd2b043c1d794e689da57b67a902274eea80852e7ee9c3e32'):
    raise ValueError('Unexpected release digest')
with zipfile.ZipFile(archive) as z:
    z.extractall(work)
    files=sorted(Path(n).relative_to('DM-Launcher-V1.0.1') for n in z.namelist())
install=[]
remove=[]
dirs=set()
for f in files:
    if '$' in str(f) or '..' in f.parts:raise ValueError(f)
    dirs.update(f.parents)
    folder='' if f.parent==Path('.') else '\\'+str(f.parent)
    install.extend([f'SetOutPath "$INSTDIR{folder}"',f'File "..\\artifacts\\setup-build-u3\\DM-Launcher-V1.0.1\\{f}"'])
    remove.append(f'Delete "$INSTDIR\\{f}"')
remove.extend(f'RMDir "$INSTDIR\\{d}"' for d in sorted(dirs,key=lambda p:-len(p.parts)) if d.parts)
for name,lines in [('install',install),('remove',remove)]:
    (work/(name+'.nsh')).write_text('\n'.join(lines),encoding='utf-8-sig')
opts=['/DDM_SIGNED'] if signed else []
subprocess.run([os.environ.get('DM_MAKENSIS','makensis.exe'),'/V2',*opts,root/'tools/windows-setup.nsi'],check=True)

if signed:windows_sign.sign(root/'artifacts/DM-Launcher-V1.0.1-Windows-x64-u3-signed-Setup.exe')
