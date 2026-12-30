using System.Collections.Concurrent;
using System.IO;

namespace DMLauncher;

internal static class RoomAutomaticModDownload
{
 internal static Task<IReadOnlyList<string>> FetchAsync(string data,IReadOnlyList<RoomModFile> missing,RoomResourceRoute route,IProgress<string>? progress,CancellationToken token,
  Func<IReadOnlyList<RoomModFile>,CancellationToken,Task<IReadOnlyList<string>>>? download=null)
 {
  var unique=missing.DistinctBy(m=>m.Hash,StringComparer.OrdinalIgnoreCase).ToArray();
  async Task<Dictionary<string,string>> Cached(CancellationToken ct)
  {
   var found=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
   foreach(var mod in unique)
    foreach(var folder in new[]{"room-mod-cache","room-host-mod-cache"})
    {
     var path=InstancePaths.Inside(data,folder+"/"+mod.Hash.ToLowerInvariant()+".jar");
     if(File.Exists(path)&&(File.GetAttributes(path)&FileAttributes.ReparsePoint)==0&&string.Equals(await RoomModManifest.HashFileAsync(path,ct).ConfigureAwait(false),mod.Hash,StringComparison.OrdinalIgnoreCase)){found[mod.Hash]=path;break;}
    }
   return found;
  }
  async Task<IReadOnlyList<string>> Validate(IEnumerable<string> paths,CancellationToken ct)
  {
   var found=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);var wanted=unique.Select(m=>m.Hash).ToHashSet(StringComparer.OrdinalIgnoreCase);
   foreach(var path in paths.Distinct(StringComparer.OrdinalIgnoreCase))
   {
    if(!File.Exists(path)||(File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)continue;
    var hash=await RoomModManifest.HashFileAsync(path,ct).ConfigureAwait(false);if(wanted.Contains(hash))found[hash]=path;
   }
   if(found.Count!=unique.Length)throw new IOException($"当前来源仍缺少 {unique.Length-found.Count} 个匹配 Mod，尝试其他来源。");
   return found.Values.ToArray();
  }
  async Task<IReadOnlyList<string>> Host(CancellationToken ct,Action<long> received)
  {
   var cached=await Cached(ct).ConfigureAwait(false);var files=new ConcurrentBag<string>(cached.Values);
   await Parallel.ForEachAsync(unique.Where(m=>!cached.ContainsKey(m.Hash)),new ParallelOptions{MaxDegreeOfParallelism=2,CancellationToken=ct},async(mod,work)=>
   {
    progress?.Report("正在从房主接收并校验："+mod.Name);
    files.Add(await RoomModManifest.FetchModAsync(route.Endpoint,route.Session,mod,data,work,received,isolatedCache:true).ConfigureAwait(false));
   }).ConfigureAwait(false);
   return await Validate(files,ct).ConfigureAwait(false);
  }
  async Task<IReadOnlyList<string>> Online(CancellationToken ct,Action<long> received)
  {
   var cached=await Cached(ct).ConfigureAwait(false);var remaining=unique.Where(m=>!cached.ContainsKey(m.Hash)).ToArray();
   var files=remaining.Length==0?Array.Empty<string>():download is null
    ?await RoomModDownload.DownloadAsync(data,remaining,null,ct,received:received).ConfigureAwait(false)
    :await download(remaining,ct).ConfigureAwait(false);
   return await Validate(cached.Values.Concat(files),ct).ConfigureAwait(false);
  }
  return RoomSourceSelector.FetchAsync("Mod",route.PreferHost,Host,Online,progress,token);
 }
}
