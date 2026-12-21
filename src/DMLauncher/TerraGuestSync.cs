using System.Buffers.Binary;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Windows;

namespace DMLauncher;

public partial class MainWindow
{
 async Task SyncTerraGuestAsync(string code,IPEndPoint? endpoint,Action<int,string> report,CancellationToken token)
 {
  byte[] Key(string label)=>HMACSHA256.HashData(Encoding.ASCII.GetBytes(code),Encoding.ASCII.GetBytes(label));
  var session=new Guid(Key("dm-room-v2").AsSpan(0,16),bigEndian:true);
  int port=20000+BinaryPrimitives.ReadUInt16BigEndian(Key("dm-port-v2"))%20000;
  // The transport only needs the session and ports until the host supplies its profile.
  var invite=new PeerRoomInvite(1,session,"DM",Convert.ToHexString(Key("dm-net-v2")),port+1,port,
   new RoomEnvironment("unknown","unknown","Unknown",null,null,0,new string('0',64)),PeerRoomSettings.DefaultPeers,DateTimeOffset.UtcNow.AddHours(1));
  report(1,"正在查找同一 Wi-Fi 下的房主资源…");
  var address=await FindPhoneProfile(code,token);
  RoomEnvironment? required=null; int worldPort=0;
  if(address!=null){
   using var local=CancellationTokenSource.CreateLinkedTokenSource(token);
   local.CancelAfter(3500);
   try{(required,worldPort)=await ReadGuestProfile(address,session,local.Token);}
   catch(OperationCanceledException) when(!token.IsCancellationRequested){address=null;}
  }
  await using var transport=address==null?await PeerRoomSession.StartAsync(invite,false,token):null;
  if(address==null){
   report(1,"正在连接房主资源通道…");
   address=new IPEndPoint(IPAddress.Loopback,transport!.ManifestPort);
   (required,worldPort)=await ReadGuestProfile(address,session,token);
  }
  if(required==null)throw new IOException("房主未提供游戏版本。");
  if(endpoint==null && (worldPort<1024 || worldPort>65535 || worldPort==port))
   throw new IOException("已连通资源，但未取得游戏端口。请房主更新手机版并重新开放世界。");
  var summary=$"Minecraft {required.GameVersion} · {required.Loader} {required.LoaderVersion} · {required.ModCount} 个模组";
  report(1,summary);
  var games=library?.Items??Array.Empty<GameInstance>();
  var game=await Task.Run(()=>RoomEnvironment.FindCompatibleAsync(games,required,token),token);
  if(game==null)
  {
   report(2,"正在核对资源清单 · "+summary);
   var mods=await RoomModManifest.FetchAsync(address,session,required,token);
   if(mods.Count>0 && MessageBox.Show(this,summary+"\n房主提供的模组会在本机运行。确认信任房主并继续同步？","同步房主资源",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)
    throw new IOException("已取消模组同步。");
   var progress=new Progress<string>(message=>report(2,message));
   game=await InternetRoomPreparation.PrepareAsync(data,required,mods,progress,token,modEndpoint:address,roomSession:session,
    resourceRoute:new RoomResourceRoute(address,session,true))??throw new IOException("暂不支持自动安装该游戏环境。");
  }
  token.ThrowIfCancellationRequested();
  report(3,"正在启动并连接房主 · "+summary);
  if(endpoint!=null){ShowLocalGameLaunch(game,endpoint);return;}
  if(transport==null){
   var direct=new IPEndPoint(address.Address,worldPort);
   if(await LanWorldDiscovery.ProbeAsync(direct,token)==LanPortStatus.Reachable){
    ShowLocalGameLaunch(game,direct);return;
   }
  }else await transport.DisposeAsync();
  report(3,"正在通过备用通道连接游戏…");
  var route=await PeerRoomSession.StartAsync(invite with {GamePort=worldPort},false,token);
  void Release(object? sender,EventArgs args){
   Closed-=Release;
   _=route.DisposeAsync();
  }
  Closed+=Release;
  try{
   var check=await ReadGuestProfile(new IPEndPoint(IPAddress.Loopback,route.ManifestPort),session,token);
   if(check.Item2!=worldPort || check.Item1!=required)throw new IOException("房主已切换世界或游戏配置，请重新加入。");
   token.ThrowIfCancellationRequested();
   ShowWorkspace("游戏管理",null,panel=>PopulateLocalGameLaunchWithResources(panel,game,
    new IPEndPoint(IPAddress.Loopback,route.GamePort),onGameStarted:_=>{},
    guestFinished:()=>Release(null,EventArgs.Empty),
    resources:new RoomResourceRoute(new IPEndPoint(IPAddress.Loopback,route.ManifestPort),session,true)));
  }catch{Release(null,EventArgs.Empty);throw;}
 }

 static async Task<IPEndPoint?> FindPhoneProfile(string code,CancellationToken token)
 {
  using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);
  timeout.CancelAfter(4200);
  try{
   using var udp=new UdpClient(4448);
   while(true){
    var reply=await udp.ReceiveAsync(timeout.Token);
    if(reply.Buffer.Length>180)continue;
    string text=Encoding.ASCII.GetString(reply.Buffer);
    var parts=text.Split('|');
    if(parts.Length!=5||parts[0]!="DMP1"||parts[1]!=reply.RemoteEndPoint.Address.ToString()
      ||!ushort.TryParse(parts[2],out var port)||port==0||!long.TryParse(parts[3],out var stamp)
      ||Math.Abs((double)DateTimeOffset.UtcNow.ToUnixTimeSeconds()-stamp)>60)continue;
    var mac=HMACSHA256.HashData(Encoding.ASCII.GetBytes(code),Encoding.ASCII.GetBytes(text[..text.LastIndexOf('|')]));
    if(CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(Convert.ToBase64String(mac)),Encoding.ASCII.GetBytes(parts[4])))
     return new IPEndPoint(reply.RemoteEndPoint.Address,port);
   }
  }catch(OperationCanceledException)when(!token.IsCancellationRequested){}
  catch(SocketException){}
  return null;
 }

 static async Task<(RoomEnvironment,int)> ReadGuestProfile(IPEndPoint address,Guid session,CancellationToken token)
 {
  using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);
  timeout.CancelAfter(TimeSpan.FromSeconds(45));
  var request=session.ToByteArray();request[0]^=0x20;
  try{
   while(true){
    using var attempt=CancellationTokenSource.CreateLinkedTokenSource(timeout.Token);
    attempt.CancelAfter(4000);
    try{
     using var client=new TcpClient();
     await client.ConnectAsync(address,attempt.Token);
     using var stream=client.GetStream();
     await stream.WriteAsync(request,attempt.Token);
     var prefix=new byte[4];await stream.ReadExactlyAsync(prefix,attempt.Token);
     int length=BinaryPrimitives.ReadInt32BigEndian(prefix);
     if(length is <=0 or >16384)throw new InvalidDataException("房主资源信息长度无效。");
     var bytes=new byte[length];await stream.ReadExactlyAsync(bytes,attempt.Token);
     var profile=JsonSerializer.Deserialize<RoomEnvironment>(bytes);
     if(profile==null||!profile.IsValid()||profile.ModCount>2048)throw new InvalidDataException("房主资源信息无效。");
     using var doc=JsonDocument.Parse(bytes);
     int world=0;
     if(doc.RootElement.TryGetProperty("WorldPort",out var field)&&field.ValueKind==JsonValueKind.Number)
      field.TryGetInt32(out world);
     return (profile,world);
    }catch(Exception e)when(e is IOException or SocketException or OperationCanceledException){
     await Task.Delay(750,timeout.Token);
    }
   }
  }catch(OperationCanceledException)when(!token.IsCancellationRequested){throw new IOException("未连通资源通道，请确认房主已更新 DM 并保持世界开放。");}
 }
}
