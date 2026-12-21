from pathlib import Path
import zipfile, struct, hashlib, subprocess
root=Path(__file__).resolve().parent
asm=root/'asm-9.9.jar'
expected='03d99a74ad1ee5c71334ef67437f4ef4fe3488caa7c96d8645abc73c8e2017d4'
if not asm.exists():
    from urllib.request import urlopen
    with urlopen('https://repo.maven.apache.org/maven2/org/ow2/asm/asm/9.9/asm-9.9.jar', timeout=60) as response:
        data=response.read()
    if hashlib.sha256(data).hexdigest()!=expected: raise ValueError('Unexpected ASM download')
    asm.write_bytes(data)
if hashlib.sha256(asm.read_bytes()).hexdigest()!=expected: raise ValueError('Unexpected ASM dependency')
(root/'classes').mkdir(exist_ok=True)
# Relocate bundled ASM so Forge/NeoForge cannot select an older ASM from the game classpath.
def relocate(data):
    count=struct.unpack_from('>H',data,8)[0]; out=bytearray(data[:10]); pos=10; index=1
    sizes={3:4,4:4,5:8,6:8,7:2,8:2,9:4,10:4,11:4,12:4,15:3,16:2,17:4,18:4,19:2,20:2}
    while index<count:
        tag=data[pos];pos+=1;out.append(tag)
        if tag==1:
            size=struct.unpack_from('>H',data,pos)[0];pos+=2
            value=data[pos:pos+size].replace(b'org/objectweb/asm',b'dm/room/asm').replace(b'org.objectweb.asm',b'dm.room.asm');pos+=size
            out.extend(struct.pack('>H',len(value)));out.extend(value)
        else:
            size=sizes[tag];out.extend(data[pos:pos+size]);pos+=size
            if tag in (5,6):index+=1
        index+=1
    out.extend(data[pos:]);return bytes(out)
subprocess.run(['javac','--release','8','-cp',str(asm),'-d',str(root/'classes'),str(root/'RoomAccountAgent.java')],check=True)
target=root.parent.parent/'src/DMLauncher/components/room-account/dm-room-account.jar'
target.parent.mkdir(parents=True,exist_ok=True)
with zipfile.ZipFile(target,'w',zipfile.ZIP_DEFLATED) as output:
    output.writestr('META-INF/MANIFEST.MF','Manifest-Version: 1.0\nPremain-Class: dm.room.agent.RoomAccountAgent\n\n')
    for path in (root/'classes'/'dm'/'room'/'agent').glob('RoomAccountAgent*.class'):
        output.writestr(path.relative_to(root/'classes').as_posix(),relocate(path.read_bytes()))
    with zipfile.ZipFile(asm) as source:
        for name in source.namelist():
            if name.startswith('org/objectweb/asm/') and name.endswith('.class'):
                output.writestr(name.replace('org/objectweb/asm/','dm/room/asm/'),relocate(source.read(name)))
print('Built isolated host adapter:',hashlib.sha256(target.read_bytes()).hexdigest())
