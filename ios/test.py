import subprocess as sp
from pathlib import Path
from tempfile import TemporaryDirectory
from zipfile import ZipFile
import plistlib

root = Path(__file__).resolve().parent
shell = (root / 'smoke.sh').read_text()
plistlib.loads(shell.split("<<'PLIST'\n")[1].split('\nPLIST')[0].encode())
with TemporaryDirectory() as tmp:
    base = Path(tmp)
    classes, plugin = base/'classes', base/'plugin'
    classes.mkdir()
    plugin.mkdir()
    for dest, files in [(classes, ['ZeroProbe.java', 'InterpreterCheck.java', 'ProbeTest.java', 'smoke/JarProbe.java']),
                        (plugin, ['smoke/Example.java'])]:
        sp.run(['javac','-source','8','-target','8','-d',str(dest),*files],cwd=root,check=True)
    jar = base/'example.jar'
    with ZipFile(jar,'w') as out:
        out.write(plugin/'fixture/Example.class','fixture/Example.class')
        out.writestr('META-INF/services/java.util.concurrent.Callable','fixture.Example\n')
    cmd = ['java','-Xint','-cp',str(classes),'dm.ProbeTest',str(jar)]
    sp.run(cmd, check=True)
    with ZipFile(jar,'w'):
        pass
    bad = sp.run(cmd, capture_output=True)
    if not bad.returncode or b'NoSuchElementException' not in bad.stderr:
        raise RuntimeError('Expected missing provider rejection')
    print('PASS: empty plugin rejected')
