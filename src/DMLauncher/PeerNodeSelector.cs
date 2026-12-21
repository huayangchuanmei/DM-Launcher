using System.Diagnostics;
using System.Net.Sockets;
using System.Net.WebSockets;

namespace DMLauncher;

internal static class PeerNodeSelector
{
 internal static async Task<string[]> SelectAsync(IEnumerable<PeerNodeCandidate> candidates, string[] fallback,
  IProgress<string>? progress, CancellationToken token,
  Func<PeerNodeCandidate,CancellationToken,Task<TimeSpan?>>? probe=null)
 {
  token.ThrowIfCancellationRequested();
  var pool=candidates.Where(c=>PeerRoomInvite.ValidPeer(c.Address)&&c.Address.All(ch=>ch<128))
   .DistinctBy(c=>c.Address.TrimEnd('/'),StringComparer.OrdinalIgnoreCase).ToArray();
  progress?.Report($"正在检查 {pool.Length} 个公共候选节点（最多使用 8 个）…");
  using var budget=CancellationTokenSource.CreateLinkedTokenSource(token);
  budget.CancelAfter(TimeSpan.FromSeconds(3));
  using var parallel=new SemaphoreSlim(10);
  probe??=ProbeAsync;
  var results=await Task.WhenAll(pool.Select(async candidate=>
  {
   var entered=false;
   try
   {
    await parallel.WaitAsync(budget.Token);entered=true;
    budget.Token.ThrowIfCancellationRequested();
    var latency=await probe(candidate,budget.Token).WaitAsync(budget.Token);
    return (Candidate:candidate,Latency:latency);
   }
   catch(OperationCanceledException) when(!token.IsCancellationRequested){return (Candidate:candidate,Latency:(TimeSpan?)null);}
   catch(Exception ex) when(ex is SocketException or WebSocketException or System.IO.IOException or TimeoutException){return (Candidate:candidate,Latency:(TimeSpan?)null);}
   finally{if(entered)parallel.Release();}
  }));
  token.ThrowIfCancellationRequested();
  var reachable=results.Where(r=>r.Latency.HasValue).OrderBy(r=>r.Latency).ToList();
  var chosen=reachable.Take(8).ToList();
  var relay=reachable.FirstOrDefault(r=>r.Candidate.RelayHint);
  if(relay.Candidate is not null&&!chosen.Any(r=>r.Candidate.RelayHint))
  {if(chosen.Count==8)chosen.RemoveAt(7);chosen.Add(relay);}
  if(chosen.Count==0)
  {
   progress?.Report($"候选节点暂未确认可达，保留 {fallback.Length} 个备用节点；连接状态待 EasyTier 验证。");
   return fallback.ToArray();
  }
  foreach(var item in chosen)
   progress?.Report($"节点 {item.Candidate.Address}：传输建立 {item.Latency!.Value.TotalMilliseconds:F0} ms"+
    (item.Candidate.RelayHint?"；运营方标注允许中继（未实测）":"")+"。此值不是游戏延迟。");
  progress?.Report($"已选择 {chosen.Count} 个传输可达节点；EasyTier 握手、中继能力及游戏连接仍待验证。");
  return chosen.Select(r=>r.Candidate.Address).ToArray();
 }

 internal static async Task<TimeSpan?> ProbeAsync(PeerNodeCandidate candidate,CancellationToken token)
 {
  if(!PeerRoomInvite.ValidPeer(candidate.Address))return null;
  var uri=new Uri(candidate.Address);
  using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);
  timeout.CancelAfter(TimeSpan.FromMilliseconds(1250));
  var timer=Stopwatch.StartNew();
  try
  {
   if(uri.Scheme=="tcp")
   {using var socket=new TcpClient();await socket.ConnectAsync(uri.Host,uri.Port,timeout.Token);}
   else if(uri.Scheme is "ws" or "wss")
   {
    // ClientWebSocket performs a real Upgrade and normal TLS certificate validation.
    using var socket=new ClientWebSocket();await socket.ConnectAsync(uri,timeout.Token);
    socket.Abort();
   }
   else return null; // A UDP send/connect cannot establish remote reachability.
   return timer.Elapsed;
  }
  catch(Exception ex) when(ex is SocketException or WebSocketException or OperationCanceledException or System.IO.IOException)
  {token.ThrowIfCancellationRequested();return null;}
 }
}
