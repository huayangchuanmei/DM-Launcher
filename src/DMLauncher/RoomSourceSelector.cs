using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;

namespace DMLauncher;

internal sealed record RoomResourceRoute(IPEndPoint Endpoint,Guid Session,bool PreferHost);

internal static class RoomSourceSelector
{
 internal static async Task<T> FetchAsync<T>(string resource,bool hostFirst,
  Func<CancellationToken,Action<long>,Task<T>> host,Func<CancellationToken,Action<long>,Task<T>> online,
  IProgress<string>? progress,CancellationToken token,TimeSpan? sampleWindow=null)
 {
  token.ThrowIfCancellationRequested();
  var window=sampleWindow??TimeSpan.FromSeconds(2);
  if(window<TimeSpan.FromMilliseconds(20)||window>TimeSpan.FromSeconds(10))throw new ArgumentOutOfRangeException(nameof(sampleWindow));
  using var hostStop=CancellationTokenSource.CreateLinkedTokenSource(token);
  using var onlineStop=CancellationTokenSource.CreateLinkedTokenSource(token);
  var clock=Stopwatch.StartNew();long hostBytes=0,onlineBytes=0,lastReport=0;var selected=hostFirst?1:0;double onlineStarted=0;
  void Received(int source,long bytes)
  {
   if(bytes<=0)return;
   if(source==1)Interlocked.Add(ref hostBytes,bytes);else Interlocked.Add(ref onlineBytes,bytes);
   var now=clock.ElapsedMilliseconds;var before=Interlocked.Read(ref lastReport);
   if(now-before<500||Interlocked.CompareExchange(ref lastReport,now,before)!=before)return;
   var active=Volatile.Read(ref selected);
   if(active==0)progress?.Report($"{resource}选源：房主 {Interlocked.Read(ref hostBytes)/1048576d:0.0} MiB，网上 {Interlocked.Read(ref onlineBytes)/1048576d:0.0} MiB");
   else if(active==source)
   {
    var count=source==1?Interlocked.Read(ref hostBytes):Interlocked.Read(ref onlineBytes);
    var elapsed=clock.Elapsed.TotalSeconds-(source==1?0:onlineStarted);
    progress?.Report($"{resource} · 当前来源：{(source==1?"房主传输":"网上下载")} · {count/1048576d:0.0} MiB · {count/1024d/Math.Max(.1,elapsed):0} KiB/s");
   }
  }
  async Task<T> Start(Func<CancellationToken,Action<long>,Task<T>> fetch,CancellationToken ct,int source)=>await fetch(ct,bytes=>Received(source,bytes)).ConfigureAwait(false);
  static async Task Drain(Task? task){if(task is null)return;try{await task.ConfigureAwait(false);}catch{}}
  var hostTask=Start(host,hostStop.Token,1);Task<T>? onlineTask=null;
  async Task<T> WatchSelected(Task<T> winner,bool chooseHost)
  {
   long Bytes(bool fromHost)=>Interlocked.Read(ref (fromHost?ref hostBytes:ref onlineBytes));
   var sampled=clock.Elapsed;var baseline=Bytes(chooseHost);var slowFor=TimeSpan.Zero;
   while(!winner.IsCompleted)
   {
    await Task.WhenAny(winner,Task.Delay(window,token)).ConfigureAwait(false);token.ThrowIfCancellationRequested();
    var now=clock.Elapsed;var count=Bytes(chooseHost);var elapsed=now-sampled;
    slowFor=(count-baseline)/Math.Max(.01,elapsed.TotalSeconds)<128*1024?slowFor+elapsed:TimeSpan.Zero;
    sampled=now;baseline=count;
    if(winner.IsCompleted||slowFor<window*2)continue;
    progress?.Report($"{resource} · 当前来源持续变慢，重新比较另一来源；已校验文件保留…");
    Volatile.Write(ref selected,0);
    using var retryStop=CancellationTokenSource.CreateLinkedTokenSource(token);
    var originalStart=Bytes(chooseHost);var alternativeStart=Bytes(!chooseHost);var compareStart=clock.Elapsed;
    TimeSpan? firstAlternativeData=null;
    var alternative=Start(chooseHost?online:host,retryStop.Token,chooseHost?2:1);
    try
    {
     while(!winner.IsCompleted&&!alternative.IsCompleted)
     {
      var compareNow=clock.Elapsed;
      if(Bytes(!chooseHost)>alternativeStart)firstAlternativeData??=compareNow;
      // Platform lookup and CDN headers can precede its first byte. Do not
      // reject that source as slow just because it has not started its body.
      if(compareNow-compareStart>=window*30 || (compareNow-compareStart>=window*3&&firstAlternativeData is{} first&&compareNow-first>=window))break;
      await Task.WhenAny(winner,alternative,Task.Delay(TimeSpan.FromMilliseconds(25),token)).ConfigureAwait(false);token.ThrowIfCancellationRequested();
     }
     if(winner.IsCompletedSuccessfully)return await winner.ConfigureAwait(false);
     var improved=Bytes(!chooseHost)-alternativeStart>(Bytes(chooseHost)-originalStart)*1.5;
     if(alternative.IsCompletedSuccessfully || winner.IsCompleted || (!alternative.IsCompleted&&improved))
     {
      Volatile.Write(ref selected,chooseHost?2:1);
      progress?.Report($"{resource} · 已切换到{(chooseHost?"网上下载":"房主传输")}，另一来源实测更快或原来源已失败。");
      (chooseHost?hostStop:onlineStop).Cancel();await Drain(winner).ConfigureAwait(false);
      try{return await alternative.ConfigureAwait(false);}
      catch(Exception ex)when(!token.IsCancellationRequested&&Recoverable(ex))
      {
       progress?.Report($"{resource} · 替代来源失败，恢复原来源并复用已校验文件。");
       Volatile.Write(ref selected,chooseHost?1:2);
       try{return await Start(chooseHost?host:online,token,chooseHost?1:2).ConfigureAwait(false);}
       catch(Exception restored)when(!token.IsCancellationRequested&&Recoverable(restored))
       {throw BothFailed(resource,chooseHost?"网上下载":"房主传输",ex,chooseHost?"房主传输":"网上下载",restored);}
      }
     }
     Volatile.Write(ref selected,chooseHost?1:2);
     progress?.Report($"{resource} · 另一来源未更快，继续当前来源。");
     retryStop.Cancel();await Drain(alternative).ConfigureAwait(false);return await winner.ConfigureAwait(false);
    }
    finally{retryStop.Cancel();await Drain(alternative).ConfigureAwait(false);}
   }
   return await winner.ConfigureAwait(false);
  }
  async Task<T> Choose(bool chooseHost)
  {
   Volatile.Write(ref selected,chooseHost?1:2);
   progress?.Report($"{resource} · 当前来源：{(chooseHost?"房主传输":"网上下载")}（按实际接收速度选择）");
   var winner=chooseHost?hostTask:onlineTask!;var loser=chooseHost?onlineTask:hostTask;
   (chooseHost?onlineStop:hostStop).Cancel();
   await Drain(loser).ConfigureAwait(false);
   try{return await WatchSelected(winner,chooseHost).ConfigureAwait(false);}
   catch(Exception ex)when(!token.IsCancellationRequested&&Recoverable(ex))
   {
    token.ThrowIfCancellationRequested();
    if(loser?.IsCompletedSuccessfully==true)return await loser.ConfigureAwait(false);
    Volatile.Write(ref selected,chooseHost?2:1);
    progress?.Report($"{resource} · 当前来源失败，自动切换到{(chooseHost?"网上下载":"房主传输")}；已校验文件保留。");
    try{return await Start(chooseHost?online:host,token,chooseHost?2:1).ConfigureAwait(false);}
    catch(Exception other)when(!token.IsCancellationRequested&&Recoverable(other))
    {throw BothFailed(resource,chooseHost?"房主传输":"网上下载",ex,chooseHost?"网上下载":"房主传输",other);}
   }
  }
  try
  {
   progress?.Report(hostFirst?$"{resource} · 局域网优先从房主传输…":$"{resource} · 正在比较房主与网上下载的实际速度…");
   if(hostFirst)
   {
    long lastBytes=0;var lastActivity=clock.Elapsed;var lastSample=clock.Elapsed;
    while(!hostTask.IsCompleted)
    {
     await Task.WhenAny(hostTask,Task.Delay(window,token)).ConfigureAwait(false);token.ThrowIfCancellationRequested();
     var count=Interlocked.Read(ref hostBytes);
     var rate=(count-lastBytes)/Math.Max(.01,(clock.Elapsed-lastSample).TotalSeconds);lastSample=clock.Elapsed;
     if(count!=lastBytes){lastBytes=count;lastActivity=clock.Elapsed;}
     if(clock.Elapsed>=window && (rate<128*1024 || clock.Elapsed-lastActivity>window*4))break;
    }
    if(hostTask.IsCompletedSuccessfully)return await hostTask.ConfigureAwait(false);
   }
   var hostComparisonBase=hostFirst?Interlocked.Read(ref hostBytes):0;
   Volatile.Write(ref selected,0);onlineStarted=clock.Elapsed.TotalSeconds;onlineTask=Start(online,onlineStop.Token,2);
   while(true)
   {
    token.ThrowIfCancellationRequested();
    if(hostTask.IsCompletedSuccessfully)return await Choose(true).ConfigureAwait(false);
    if(onlineTask.IsCompletedSuccessfully)return await Choose(false).ConfigureAwait(false);
    if(hostTask.IsCompleted)return await Choose(false).ConfigureAwait(false);
    if(onlineTask.IsCompleted)return await Choose(true).ConfigureAwait(false);
    var elapsed=clock.Elapsed.TotalSeconds-onlineStarted;
    if(elapsed>=window.TotalSeconds)
    {
     var hb=Interlocked.Read(ref hostBytes)-hostComparisonBase;var nb=Interlocked.Read(ref onlineBytes);
     var hr=hb/Math.Max(.1,elapsed);var nr=nb/Math.Max(.1,elapsed);
     if((hb>=65536&&hr>nr*1.5)||(nb>=65536&&nr>hr*1.5)||elapsed>=window.TotalSeconds*3)
      return await Choose(hr>nr).ConfigureAwait(false);
    }
    await Task.WhenAny(hostTask,onlineTask,Task.Delay(TimeSpan.FromMilliseconds(25),token)).ConfigureAwait(false);
   }
  }
  finally{hostStop.Cancel();onlineStop.Cancel();await Drain(hostTask).ConfigureAwait(false);await Drain(onlineTask).ConfigureAwait(false);}
 }
 static bool Recoverable(Exception ex)=>ex is IOException or InvalidDataException or HttpRequestException or TimeoutException or OperationCanceledException;
 static IOException BothFailed(string resource,string first,Exception error,string second,Exception alternative)
  =>new($"{resource} 下载未完成。{first}：{error.Message}；{second}：{alternative.Message}",new AggregateException(error,alternative));
}
