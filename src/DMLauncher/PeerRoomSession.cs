using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Net.NetworkInformation;
using System.Security.Cryptography;
using System.Text.Json;

namespace DMLauncher;

internal sealed class PeerRoomSession : IAsyncDisposable
{
 internal const string CoreHash="FFCA2225EFA3AFC46856507FDA38C28D0397DD3630A7C18FF349FD1234269535";
 internal const string CliHash="511E27334EE614DFFDF2D94215889A14772E4B3C3E865AAA9C3EFFD2DE8200A5";
 readonly Process process;
 readonly OwnedProcessJob job;
 bool disposed;
 readonly string cli;
 readonly Task stdout,stderr;
 internal int RpcPort {get;}
 internal int GamePort {get;}
 internal int ManifestPort {get;}
 internal bool Exited=>process.HasExited;
 internal static string CorePath=>Path.Combine(AppContext.BaseDirectory,"components","easytier","easytier-core.exe");
 internal static int AvailablePort(){using var listener=new TcpListener(IPAddress.Loopback,0);listener.Start();return ((IPEndPoint)listener.LocalEndpoint).Port;}
 PeerRoomSession(Process process,OwnedProcessJob job,string cli,int rpc,int game,int manifest){this.job=job;this.process=process;this.cli=cli;RpcPort=rpc;GamePort=game;ManifestPort=manifest;stdout=process.StandardOutput.BaseStream.CopyToAsync(Stream.Null);stderr=process.StandardError.BaseStream.CopyToAsync(Stream.Null);}

 internal static async Task<PeerRoomSession> StartAsync(PeerRoomInvite invitation,bool host,CancellationToken token,string? corePath=null,string? localTestPeer=null,bool manifestOnly=false)
 {
  token.ThrowIfCancellationRequested();PeerRoomInvite.Parse(invitation.Encode());var core=corePath??CorePath;
  if(!File.Exists(core))throw new FileNotFoundException("缺少 EasyTier 联机组件，请使用新版完整程序目录。",core);
  using(var file=File.OpenRead(core))if(Convert.ToHexString(await SHA256.HashDataAsync(file,token))!=CoreHash)throw new InvalidDataException("EasyTier 组件校验失败，请重新解压完整程序包。");
  var assigned=new HashSet<int>{invitation.GamePort,invitation.ManifestPort};
  int Port(){for(var attempt=0;attempt<32;attempt++){var candidate=AvailablePort();if(assigned.Add(candidate))return candidate;}throw new IOException("无法分配空闲联机端口，请稍后重试。");}
  var rpc=Port();var game=host?invitation.GamePort:Port();var manifest=host?invitation.ManifestPort:Port();
  var start=new ProcessStartInfo(core){UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden,RedirectStandardOutput=true,RedirectStandardError=true,WorkingDirectory=Path.GetDirectoryName(core)!};
  start.Environment["ET_NETWORK_NAME"]=invitation.NetworkName;start.Environment["ET_NETWORK_SECRET"]=invitation.Secret;
  void Args(params string[] args){foreach(var arg in args)start.ArgumentList.Add(arg);}
  Args("--latency-first","true");
  Args("--no-tun","--use-smoltcp","--bind-device","false","--hostname",host?"DM-Host":"DM-Guest","--ipv4",host?"10.144.144.1/16":$"10.144.{RandomNumberGenerator.GetInt32(145,240)}.{RandomNumberGenerator.GetInt32(2,254)}/16","--rpc-portal",$"127.0.0.1:{rpc}","--console-log-level","error","--private-mode","true","--relay-network-whitelist");
  if(localTestPeer is not null&&host)Args("--listeners",localTestPeer);else Args("--listeners","tcp://0.0.0.0:0","udp://0.0.0.0:0");
  if(!host||localTestPeer is null)foreach(var peer in localTestPeer is null?invitation.Peers:new[]{localTestPeer})Args("--peers",peer);
  Args("--tcp-whitelist");if(host&&manifestOnly)Args(invitation.ManifestPort.ToString());else if(host)Args(invitation.GamePort.ToString(),invitation.ManifestPort.ToString());else Args("0");Args("--udp-whitelist","0");
  if(!host)Args("--port-forward",$"tcp://127.0.0.1:{game}/10.144.144.1:{invitation.GamePort}",$"tcp://127.0.0.1:{manifest}/10.144.144.1:{invitation.ManifestPort}");
  var process=new Process{StartInfo=start};var job=new OwnedProcessJob();PeerRoomSession? session=null;var started=false;
  try
  {
   if(!process.Start())throw new IOException("联机组件无法启动。");
   started=true;job.Attach(process);
   session=new(process,job,Path.Combine(Path.GetDirectoryName(core)!,"easytier-cli.exe"),rpc,game,manifest);
   using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);timeout.CancelAfter(TimeSpan.FromSeconds(12));
   while(true)
   {
    timeout.Token.ThrowIfCancellationRequested();if(process.HasExited)throw new IOException("EasyTier 组件已退出，请检查网络或重新解压完整程序包。");
    var listening=IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners();
    if(listening.Any(x=>x.Address.Equals(IPAddress.Loopback)&&x.Port==rpc)&&(host||new[]{game,manifest}.All(port=>listening.Any(x=>x.Address.Equals(IPAddress.Loopback)&&x.Port==port))))break;
    await Task.Delay(100,timeout.Token);
   }
   return session;
  }catch{if(session is not null)await session.DisposeAsync();else{job.Dispose();if(started&&!process.HasExited){process.Kill(true);await process.WaitForExitAsync();}process.Dispose();}throw;}
 }

 internal async Task<string> StatusAsync(CancellationToken token)
 {
  if(process.HasExited)return "联机组件已停止";
  if(!File.Exists(cli))return "联机组件正在运行";
  using(var file=File.OpenRead(cli))if(Convert.ToHexString(await SHA256.HashDataAsync(file,token))!=CliHash)throw new InvalidDataException("联机状态组件校验失败，请重新解压完整程序包。");
  var start=new ProcessStartInfo(cli){UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden,RedirectStandardOutput=true,RedirectStandardError=true};
  foreach(var arg in new[]{"-p",$"127.0.0.1:{RpcPort}","-o","json","peer"})start.ArgumentList.Add(arg);
  using var query=new Process{StartInfo=start};query.Start();
  using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);timeout.CancelAfter(TimeSpan.FromSeconds(3));
  try
  {
   job.Attach(query);
   var output=query.StandardOutput.ReadToEndAsync(timeout.Token);var errors=query.StandardError.BaseStream.CopyToAsync(Stream.Null,timeout.Token);await query.WaitForExitAsync(timeout.Token);await errors;
   using var json=JsonDocument.Parse(await output);var nodes=json.RootElement.EnumerateArray().Where(x=>x.TryGetProperty("cost",out var cost)&&cost.GetString()!="Local").ToArray();
   var gamePeers=nodes.Where(x=>x.TryGetProperty("ipv4",out var ip)&&ip.GetString()?.StartsWith("10.144.",StringComparison.Ordinal)==true).ToArray();
   if(gamePeers.Length==0)return nodes.Length==0?"正在连接共享节点，等待网络响应…":"已连接共享节点，等待朋友加入…";
   return string.Join(" · ",gamePeers.Select(x=>{var direct=x.TryGetProperty("cost",out var cost)&&cost.GetString()=="p2p";var latency=x.TryGetProperty("lat_ms",out var ms)?ms.GetString():"?";return $"{(direct?"P2P 直连":"中转连接")} · {latency} ms";}));
  }
  finally{if(!query.HasExited){query.Kill(true);await query.WaitForExitAsync(CancellationToken.None);}}
 }
 public async ValueTask DisposeAsync()
 {
  if(disposed)return;disposed=true;job.Dispose();
  if(!process.HasExited){process.Kill(true);await process.WaitForExitAsync();}
  await Task.WhenAll(stdout,stderr);process.Dispose();
 }
}
