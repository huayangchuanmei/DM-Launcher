using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;

namespace DMLauncher;
public partial class MainWindow
{
 GameInstance? sharedGame;
 static byte[] BeaconPayload(IPAddress ip,int port,string code,long time,string? extra=null)
 {
       var body=extra==null?$"DMU1|{ip}|{port}|{time}":$"DMU2|{ip}|{port}|{time}|{extra}";
       var mac=HMACSHA256.HashData(Encoding.ASCII.GetBytes(code),Encoding.ASCII.GetBytes(body));
       return Encoding.ASCII.GetBytes(body+"|"+Convert.ToHexString(mac));
 }
 CancellationTokenSource? beacon;
 string? advertising;
 void AdvertiseWorld(string? code,string root)
 {
  if(advertising==code)return;
  beacon?.Cancel();
  advertising=code;
  if(code is null)return;
  var source=beacon=new CancellationTokenSource();
  Closed+=(_,_)=>{if(beacon==source)source.Cancel();};
  var selected=sharedGame;
  _=Task.Run(async ()=>{
   var token=source.Token;
   TcpListener? manifest=null;
   Task<PeerRoomSession>? remote=null;
   using var life=CancellationTokenSource.CreateLinkedTokenSource(token);
   try{
    using var gameRelay=new RoomGameRelay();
    string? extra=null;
    Task? serving=null;
    if(selected!=null){
     var game=InstanceLibrary.ResolveMetadata(selected);
     var snapshot=await RoomEnvironment.ReadSnapshotAsync(game,token);
     var payload=RoomModManifest.Encode(snapshot.Mods)??throw new System.IO.InvalidDataException("房间清单过大");
     byte[] Key(string label)=>HMACSHA256.HashData(Encoding.ASCII.GetBytes(code),Encoding.ASCII.GetBytes(label));
     var session=new Guid(Key("dm-room-v2").AsSpan(0,16),bigEndian:true);
     int port=20000+System.Buffers.Binary.BinaryPrimitives.ReadUInt16BigEndian(Key("dm-port-v2"))%20000;
     manifest=new TcpListener(IPAddress.Any,port);
     try{manifest.Start(8);}catch(SocketException){manifest.Stop();manifest=new TcpListener(IPAddress.Any,0);manifest.Start(8);}
     int actual=((IPEndPoint)manifest.LocalEndpoint).Port;
     var info=System.Text.Json.JsonSerializer.SerializeToNode(snapshot.Profile)!;
     LanWorld? Tracked(){
      try{return HostedWorldLog.ReadTracked(game);}
      catch(Exception e)when(e is System.IO.IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception){return null;}
     }
     var tracked=Tracked();
     bool relay=actual==port&&tracked!=null&&gameRelay.Start(port+1,tracked.Endpoint.Port,life.Token);
     info["GameRelay"]=relay;
     var profile=System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(info);
     extra=actual+"|"+Convert.ToBase64String(profile);
     serving=RoomModManifest.ServeAsync(manifest,session,payload,life.Token,RoomModManifest.SourceDirectory(game),profile:profile,skinPlayer:SharingPlayer());
     if(actual==port){
      var invite=PeerRoomInvite.Create("DM",port+1,port,snapshot.Profile,PeerRoomSettings.DefaultPeers) with {Session=session,Secret=Convert.ToHexString(Key("dm-net-v2"))};
      remote=PeerRoomSession.StartAsync(invite,true,life.Token,manifestOnly:!relay);
     }
    }
    while(!token.IsCancellationRequested){
     var worlds=await LanWorldDiscovery.ScanAsync(TimeSpan.FromSeconds(1.5),token);
     var state=await TerraGet(root,"/state",token);
     if(state.GetProperty("state").GetString()!="host-ok"||state.GetProperty("room").GetString()!=code)break;
     var ips=NetworkInterface.GetAllNetworkInterfaces().Where(n=>n.OperationalStatus==OperationalStatus.Up && n.NetworkInterfaceType is NetworkInterfaceType.Ethernet or NetworkInterfaceType.Wireless80211)
       .SelectMany(n=>n.GetIPProperties().UnicastAddresses).Select(u=>u.Address).Where(ip=>ip.AddressFamily==AddressFamily.InterNetwork).ToArray();
     var ports=worlds.Where(w=>ips.Contains(w.Endpoint.Address)||IPAddress.IsLoopback(w.Endpoint.Address)).Select(w=>w.Endpoint.Port).Distinct().ToArray();
     try{if(selected!=null&&HostedWorldLog.ReadTracked(selected) is {} current)ports=[current.Endpoint.Port];}
     catch(Exception e)when(e is System.IO.IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception){}
     if(ports.Length!=1)continue;
     var listeners=IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners();
     foreach(var ip in ips){
      if(!listeners.Any(ep=>ep.Port==ports[0]&&(ep.Address.Equals(IPAddress.Any)||ep.Address.Equals(IPAddress.IPv6Any)||ep.Address.Equals(ip))))continue;
      try{
       using var socket=new UdpClient(new IPEndPoint(ip,0)){EnableBroadcast=true};
       long now=DateTimeOffset.UtcNow.ToUnixTimeSeconds();
       if(extra!=null&&serving?.IsCompleted==false)
        await socket.SendAsync(BeaconPayload(ip,ports[0],code,now,extra),new IPEndPoint(IPAddress.Broadcast,4447),token);
       else await socket.SendAsync(BeaconPayload(ip,ports[0],code,now),new IPEndPoint(IPAddress.Broadcast,4447),token);
      }catch(SocketException){}
     }
    }
   }catch(Exception ex){System.Diagnostics.Debug.WriteLine(ex.GetType().Name);}
   finally{life.Cancel();manifest?.Stop();if(remote!=null)try{await (await remote).DisposeAsync();}catch(Exception ex){System.Diagnostics.Debug.WriteLine(ex.GetType().Name);}_=Dispatcher.BeginInvoke(new Action(()=>{if(beacon==source){beacon=null;advertising=null;}source.Dispose();}));}
  });
 }
}
