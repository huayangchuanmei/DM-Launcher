"""Authenticode for a current-user certificate (hardware token or Windows KSP)."""
import os, re, subprocess, sys
from pathlib import Path

def tool():
    sdk = Path(os.environ['ProgramFiles(x86)'])/'Windows Kits/10/bin'
    return max(sdk.glob('10.*/x64/signtool.exe'),key=lambda p:tuple(map(int,p.parents[1].name.split('.'))))

def preflight():
    thumb=os.environ.get('DM_SIGN_THUMBPRINT','').replace(' ','').upper()
    if not re.fullmatch('[A-F0-9]{40}',thumb):
        raise SystemExit('Set DM_SIGN_THUMBPRINT to the Windows code signing certificate thumbprint.')
    check = """$cert=Get-Item Cert:\\CurrentUser\\My\\%s -ErrorAction Stop
if (!$cert.HasPrivateKey -or !$cert.Verify() -or $cert.Subject -eq $cert.Issuer -or !($cert.EnhancedKeyUsageList.ObjectId -contains '1.3.6.1.5.5.7.3.3')) {exit 1}"""%thumb
    subprocess.run(['powershell.exe','-NoProfile','-NonInteractive','-Command',check],check=True)
    return thumb

def sign(*files):
    thumb=preflight()
    exe=tool()
    for path in files:
        subprocess.run([exe,'sign','/s','My','/sha1',thumb,'/fd','SHA256','/tr','http://timestamp.digicert.com','/td','SHA256','/d','DM Launcher',path],check=True)
        subprocess.run([exe,'verify','/pa','/all','/tw',path],check=True)
if __name__=='__main__':
    if not sys.argv[1:]:raise SystemExit('Missing file')
    sign(*sys.argv[1:])
