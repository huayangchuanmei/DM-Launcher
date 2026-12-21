using System.IO;
using System.Net;
namespace DMLauncher;
internal static class RoomModAcquisition
{
 internal static async Task<RoomModPreparationResult> PrepareAsync(string data,Guid session,string root,RoomEnvironment expected,IReadOnlyList<RoomModFile> mods,IProgress<string>? progress,CancellationToken token,IPEndPoint? endpoint=null,Guid? hostSession=null,Func<IReadOnlyList<RoomModFile>,Task<bool>>? confirm=null,Func<IReadOnlyList<RoomModFile>,CancellationToken,Task<IReadOnlyList<string>>>? download=null,RoomResourceRoute? route=null)
 {
  var updates=new RoomDownloadLog(data,progress);
  var local=Cache(data,mods);updates.Report("正在校验本机联机缓存，尚未请求资源平台…");
  var prepared=await RoomModPreparation.PrepareAsync(data,session,root,expected,mods,token,local).ConfigureAwait(false);
  if(prepared.Directory is null)
  {
   var names=prepared.Missing.Select(m=>m.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
   foreach(var instance in new InstanceLibrary(Path.Combine(data,"instances.json")).Items)
   {
    token.ThrowIfCancellationRequested();
    try
    {
     var game=InstancePaths.Game(instance);if(!seen.Add(game)||!Directory.Exists(game))continue;
     foreach(var folder in new[]{game,Path.Combine(game,"automodpack","client","active")}.Where(Directory.Exists))
      foreach(var file in LocalModCatalog.Read(folder).Where(f=>f.Enabled&&names.Contains(f.FileName)))
       if((File.GetAttributes(file.FullPath)&FileAttributes.ReparsePoint)==0){_=InstancePaths.Inside(folder,"mods/"+file.FileName);local.Add(file.FullPath);}
    }
    catch(Exception ex)when(ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException){ }
   }
   prepared=await RoomModPreparation.PrepareAsync(data,session,root,expected,mods,token,local).ConfigureAwait(false);
  }
  if(prepared.Directory is not null){updates.Report($"已复用本机全部 {mods.Count} 个 Mod，无需从网上下载。");return prepared;}
  if(route is not null)
  {
   updates.Report($"已复用本机 {mods.Count-prepared.Missing.Count}/{mods.Count} 个 Mod，正在为剩余文件自动选源…");
   local.AddRange(await RoomAutomaticModDownload.FetchAsync(data,prepared.Missing,route,updates,token,download).ConfigureAwait(false));
   local.AddRange(Cache(data,mods));
   prepared=await RoomModPreparation.PrepareAsync(data,session,root,expected,mods,token,local).ConfigureAwait(false);
   if(prepared.Directory is null)throw new InvalidDataException("自动选源后仍有 Mod 未通过房间指纹校验。");
   updates.Report("联机 Mod 准备完成，全部文件已通过房间指纹校验。");return prepared;
  }
  updates.Report($"本机可复用 {mods.Count-prepared.Missing.Count}/{mods.Count} 个 Mod，仅从资源平台获取缺少的 {prepared.Missing.Count} 个…");
  string? failure=null;bool? hostChoice=null;long received=0;
  using var platformStop=CancellationTokenSource.CreateLinkedTokenSource(token);
  var pending=download is null?RoomModDownload.DownloadAsync(data,prepared.Missing,updates,platformStop.Token,received:bytes=>Interlocked.Add(ref received,bytes)):download(prepared.Missing,platformStop.Token);
  try
  {
   var clock=System.Diagnostics.Stopwatch.StartNew();var samples=new Queue<(TimeSpan Time,long Bytes)>();samples.Enqueue((TimeSpan.Zero,0));
   while(!pending.IsCompleted&&hostChoice is null&&endpoint is not null&&hostSession is not null&&confirm is not null)
   {
    using var tickStop=CancellationTokenSource.CreateLinkedTokenSource(token);
    await Task.WhenAny(pending,Task.Delay(TimeSpan.FromSeconds(2),tickStop.Token)).ConfigureAwait(false);tickStop.Cancel();token.ThrowIfCancellationRequested();
    if(pending.IsCompleted)break;
    var now=clock.Elapsed;var bytes=Interlocked.Read(ref received);
    samples.Enqueue((now,bytes));while(samples.Count>2&&now-samples.ElementAt(1).Time>=TimeSpan.FromSeconds(10))samples.Dequeue();
    var oldest=samples.Peek();
    if(ShouldOfferHost(now,now-oldest.Time,bytes-oldest.Bytes))
    {
     updates.Report("资源平台持续缓慢或无响应，可选择改从房主传输；未确认前继续平台下载。");
     hostChoice=await confirm(prepared.Missing).WaitAsync(token).ConfigureAwait(false);
     if(hostChoice==true){updates.Report("已同意从房主获取，正在停止平台请求并保留已校验缓存…");platformStop.Cancel();}
     else updates.Report("未启用房主传输，继续等待资源平台。");
    }
   }
   local.AddRange(await pending.ConfigureAwait(false));
  }
  catch(OperationCanceledException)when(hostChoice==true&&!token.IsCancellationRequested){ }
  catch(Exception ex)when(!token.IsCancellationRequested&&ex is IOException or System.Net.Http.HttpRequestException or TimeoutException or OperationCanceledException){failure=ex.Message;updates.Report("资源平台未全部完成："+ex.Message);}
  finally
  {
   platformStop.Cancel();
   if(!pending.IsCompleted){try{await pending.ConfigureAwait(false);}catch(Exception ex)when(ex is IOException or System.Net.Http.HttpRequestException or TimeoutException or OperationCanceledException){ }}
  }
  local.AddRange(Cache(data,mods)); // Preserve downloads completed before a later request failed.
  prepared=await RoomModPreparation.PrepareAsync(data,session,root,expected,mods,token,local).ConfigureAwait(false);
  if(prepared.Directory is null&&endpoint is not null&&hostSession is Guid host&&confirm is not null&&(hostChoice??await confirm(prepared.Missing).WaitAsync(token).ConfigureAwait(false)))
  {
   foreach(var mod in prepared.Missing){updates.Report("正在从房主传输并校验："+mod.Name);local.Add(await RoomModManifest.FetchModAsync(endpoint,host,mod,data,token).ConfigureAwait(false));}
   prepared=await RoomModPreparation.PrepareAsync(data,session,root,expected,mods,token,local).ConfigureAwait(false);
  }
  if(prepared.Directory is null)throw new InvalidDataException($"仍有 {prepared.Missing.Count} 个模组未能从资源平台获取，未自动从房主传输："+string.Join("、",prepared.Missing.Select(m=>m.Name))+(failure is null?"":"。平台错误："+failure));
  updates.Report("联机 Mod 准备完成，全部文件已通过房间指纹校验。");return prepared;
 }
 internal static bool ShouldOfferHost(TimeSpan elapsed,TimeSpan window,long bytes)=>elapsed>=TimeSpan.FromSeconds(20)&&window>=TimeSpan.FromSeconds(8)&&bytes/Math.Max(1,window.TotalSeconds)<128*1024;
 static List<string> Cache(string data,IReadOnlyList<RoomModFile> mods)
 {
  var files=new List<string>();foreach(var mod in mods)
  {
   if(mod.Hash.Length!=64||!mod.Hash.All(char.IsAsciiHexDigit))continue;
   foreach(var folder in new[]{"room-mod-cache","room-host-mod-cache"}){var cached=InstancePaths.Inside(data,folder+"/"+mod.Hash.ToLowerInvariant()+".jar");if(File.Exists(cached))files.Add(cached);}
   if(RoomModDownload.CanLookup(mod))
   {
    var folder=InstancePaths.Inside(data,"community-downloads/"+mod.LookupHash!.ToLowerInvariant());
    if(Directory.Exists(folder))foreach(var path in Directory.EnumerateFiles(folder,"*.jar").Take(32))if((File.GetAttributes(path)&FileAttributes.ReparsePoint)==0)files.Add(path);
   }
  }
  return files;
 }
}
