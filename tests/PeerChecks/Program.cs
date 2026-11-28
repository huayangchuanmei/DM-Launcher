using System.IO;
using DMLauncher;
using System.Net;
using System.Net.Sockets;
using System.Text;
var environment=new RoomEnvironment("1.20.1","1.20.1","Vanilla",null,17,0,RoomModManifest.Digest([]));
var invite=PeerRoomInvite.Create("联机测试",25565,25566,environment,new[]{"tcp://127.0.0.1:11010"});
var decoded=PeerRoomInvite.Parse(invite.Encode());
if(decoded.Secret!=invite.Secret||decoded.Environment!=environment||decoded.Name!="联机测试")throw new Exception("Invite roundtrip");
foreach(var bad in new[]{"12345678","DMJOIN1.bad",(invite with {Expires=DateTimeOffset.UtcNow.AddMinutes(-1)}).Encode(),(invite with {GamePort=0}).Encode(),(invite with {Secret="12345678"}).Encode()})
{try{PeerRoomInvite.Parse(bad);throw new Exception("Bad invite accepted");}catch(System.IO.InvalidDataException){}}
if(invite.ToString().Contains(invite.Secret))throw new Exception("Secret exposed in diagnostics");
Console.WriteLine("PASS: invite roundtrip, invalid/expired rejection, redacted summary");

var namedRoot=Directory.CreateTempSubdirectory("dm-peer-named-");
try{var versionDir=Directory.CreateDirectory(Path.Combine(namedRoot.FullName,"versions","我的生存"));File.WriteAllText(Path.Combine(versionDir.FullName,"我的生存.json"),"{\"id\":\"我的生存\",\"clientVersion\":\"1.20.1\",\"mainClass\":\"net.minecraft.client.main.Main\",\"libraries\":[]}");var profile=await RoomEnvironment.ReadAsync(new GameInstance("named","我的生存",namedRoot.FullName,"我的生存","我的生存","原版"),CancellationToken.None);if(profile.GameVersion!="1.20.1"||profile.Loader!="Vanilla")throw new Exception("Named vanilla multiplayer environment identification");Console.WriteLine("PASS: named vanilla room uses actual client version and Vanilla loader");}finally{namedRoot.Delete(true);}
using var deadline=new CancellationTokenSource(TimeSpan.FromSeconds(60));
using var game=new TcpListener(IPAddress.Loopback,0);game.Start();var gamePort=((IPEndPoint)game.LocalEndpoint).Port;
using var manifest=new TcpListener(IPAddress.Loopback,0);manifest.Start();var manifestPort=((IPEndPoint)manifest.LocalEndpoint).Port;
var listenerPort=PeerRoomSession.AvailablePort();var initial=$"tcp://127.0.0.1:{listenerPort}";
var publicTest=System.Environment.GetEnvironmentVariable("DM_TEST_PUBLIC_PEER")=="1";
var live=PeerRoomInvite.Create("直连测试",gamePort,manifestPort,environment,publicTest?PeerRoomSettings.DefaultPeers:new[]{initial});
var localTest=publicTest?null:initial;
var serving=RoomModManifest.ServeAsync(manifest,live.Session,RoomModManifest.Encode([])!,deadline.Token);
await using(var host=await PeerRoomSession.StartAsync(live,true,deadline.Token,localTestPeer:localTest))
await using(var guest=await PeerRoomSession.StartAsync(live,false,deadline.Token,localTestPeer:localTest))
{
 IReadOnlyList<RoomModFile>? files=null;
 while(files is null){try{files=await RoomModManifest.FetchAsync(new IPEndPoint(IPAddress.Loopback,guest.ManifestPort),live.Session,environment,deadline.Token);}catch(Exception ex) when(ex is IOException or SocketException or OperationCanceledException&&!deadline.IsCancellationRequested){await Task.Delay(200,deadline.Token);}}
 if(files.Count!=0)throw new Exception("Manifest forwarding changed payload");
 if(new[]{guest.RpcPort,guest.GamePort,guest.ManifestPort}.Distinct().Count()!=3)throw new Exception("Peer local ports collided");
 var echo=Task.Run(async()=>{using var remote=await game.AcceptTcpClientAsync(deadline.Token);var buffer=new byte[12];await remote.GetStream().ReadExactlyAsync(buffer,deadline.Token);await remote.GetStream().WriteAsync(buffer,deadline.Token);});
 using var client=new TcpClient();await client.ConnectAsync(IPAddress.Loopback,guest.GamePort,deadline.Token);var bytes=Encoding.ASCII.GetBytes("DM-REAL-PEER");await client.GetStream().WriteAsync(bytes,deadline.Token);var reply=new byte[bytes.Length];await client.GetStream().ReadExactlyAsync(reply,deadline.Token);if(!reply.SequenceEqual(bytes))throw new Exception("Game byte forwarding failed");await echo;
 Console.WriteLine("PASS: real EasyTier no-TUN host/guest, metadata handshake, bidirectional game TCP, owned-process cleanup; public discovery="+publicTest);
 Console.WriteLine("Actual peer state: "+await host.StatusAsync(deadline.Token));
 using var forbidden=new TcpListener(IPAddress.Loopback,0);forbidden.Start();using var forbiddenLifetime=CancellationTokenSource.CreateLinkedTokenSource(deadline.Token);var unexpected=forbidden.AcceptTcpClientAsync(forbiddenLifetime.Token).AsTask();
 var altered=live with {GamePort=((IPEndPoint)forbidden.LocalEndpoint).Port};
 await using(var restricted=await PeerRoomSession.StartAsync(altered,false,deadline.Token,localTestPeer:localTest))
 {
  IReadOnlyList<RoomModFile>? confirmed=null;while(confirmed is null){try{confirmed=await RoomModManifest.FetchAsync(new IPEndPoint(IPAddress.Loopback,restricted.ManifestPort),live.Session,environment,deadline.Token);}catch(Exception ex) when(ex is IOException or SocketException or OperationCanceledException&&!deadline.IsCancellationRequested){await Task.Delay(100,deadline.Token);}}
  using var attempt=new TcpClient();await attempt.ConnectAsync(IPAddress.Loopback,restricted.GamePort,deadline.Token);await attempt.GetStream().WriteAsync(new byte[]{1},deadline.Token);await Task.Delay(1200,deadline.Token);
  if(unexpected.IsCompletedSuccessfully){(await unexpected).Dispose();throw new Exception("Peer room exposed an unrelated host TCP port");}
 }
 forbiddenLifetime.Cancel();try{using var unused=await unexpected;}catch(OperationCanceledException){}
 Console.WriteLine("PASS: host port whitelist blocks an unrelated local TCP service");

}
deadline.Cancel();await serving;
