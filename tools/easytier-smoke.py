import subprocess,socket,time,os,secrets,threading,tempfile,pathlib
core=str(next(pathlib.Path('third_party/EasyTier/v2.6.4').rglob('easytier-core.exe')).resolve())
def port():
 with socket.socket() as s:s.bind(('127.0.0.1',0));return s.getsockname()[1]
listen,forward,rpc1,rpc2=port(),port(),port(),port();key=secrets.token_hex(32);env=dict(os.environ,ET_NETWORK_NAME='dm-test-'+secrets.token_hex(12),ET_NETWORK_SECRET=key)
game=socket.socket();game.bind(('0.0.0.0',0));game.listen();game.settimeout(20);gp=game.getsockname()[1]
def echo():
 try:
  c,_=game.accept();c.sendall(c.recv(100));c.close()
 except OSError:pass
threading.Thread(target=echo,daemon=True).start();ps=[];logs=[]
with tempfile.TemporaryDirectory(prefix='dm-et-smoke-') as temp:
 try:
  common=['--no-tun','--bind-device','false','--use-smoltcp','--console-log-level','error']
  for i,args in enumerate([['-i','10.144.144.1','-l',f'tcp://127.0.0.1:{listen}','--rpc-portal',str(rpc1)],['-i','10.144.144.2','--no-listener','-p',f'tcp://127.0.0.1:{listen}','--rpc-portal',str(rpc2),'--port-forward',f'tcp://127.0.0.1:{forward}/10.144.144.1:{gp}']]):
   log=open(pathlib.Path(temp)/f'node{i}.log','w+b');logs.append(log);ps.append(subprocess.Popen([core]+common+args,env=env,stdout=log,stderr=log,cwd=temp,creationflags=0x08000000))
  time.sleep(3)
  with socket.create_connection(('127.0.0.1',forward),timeout=3) as c:
   c.settimeout(10);c.sendall(b'DM-PEER-ROUNDTRIP');assert c.recv(100)==b'DM-PEER-ROUNDTRIP'
  print('PASS: EasyTier no-TUN two-node TCP port-forward roundtrip')
 finally:
  for p in ps:
   if p.poll() is None:p.terminate()
  for p in ps:p.wait(timeout=5)
  for log in logs:
   log.seek(0);text=log.read().decode(errors='replace').replace(key,'[REDACTED]');print(text[-1000:]) if text else None;log.close()
  game.close()
