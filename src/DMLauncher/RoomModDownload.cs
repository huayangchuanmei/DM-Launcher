using System.IO;
using System.Net;
using System.Net.Http;
using System.Text.Json;

namespace DMLauncher;

internal static class RoomModDownload
{
 const long MaxFileSize = RoomModManifest.MaxTransferBytes;
 static readonly HttpClient Client = new(new HttpClientHandler { AllowAutoRedirect = false })
 {
  Timeout = TimeSpan.FromSeconds(20),
  DefaultRequestHeaders = { UserAgent = { new("DMLauncher", "1.0") } }
 };

 internal static bool CanLookup(RoomModFile file) =>
  file.LookupHash is { Length: 128 } lookup && lookup.All(char.IsAsciiHexDigit)
  && file.Hash is { Length: 64 } hash && hash.All(char.IsAsciiHexDigit);

 internal static async Task<IReadOnlyList<string>> DownloadAsync(string data,IReadOnlyList<RoomModFile> missing,IProgress<string>? progress,CancellationToken token,HttpClient? transport=null,Action<long>? received=null)
 {
  var http=transport??Client;using var deadline=CancellationTokenSource.CreateLinkedTokenSource(token);deadline.CancelAfter(TimeSpan.FromMinutes(15));var work=deadline.Token;
  var root=Path.Combine(Path.GetFullPath(data),"room-mod-cache");Directory.CreateDirectory(root);if((File.GetAttributes(root)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException("模组缓存目录无法验证。");
  var candidates=missing.Where(CanLookup).DistinctBy(m=>m.Hash,StringComparer.OrdinalIgnoreCase).ToArray();var paths=new System.Collections.Concurrent.ConcurrentDictionary<string,string>(StringComparer.OrdinalIgnoreCase);var pending=new List<RoomModFile>();
  foreach(var mod in candidates)
  {
   work.ThrowIfCancellationRequested();var path=Path.Combine(root,mod.Hash.ToLowerInvariant()+".jar");
   if(File.Exists(path)&&(File.GetAttributes(path)&FileAttributes.ReparsePoint)==0&&await HasExpectedContent(path,mod,work).ConfigureAwait(false))paths[mod.Hash]=path;else pending.Add(mod);
  }
  long budget=2L*1024*1024*1024,transferred=0,windowBytes=0;int completed=0;var meter=new object();var window=System.Diagnostics.Stopwatch.StartNew();
  try
  {
   foreach(var batch in pending.Chunk(100))
   {
    progress?.Report($"正在批量查询 Modrinth：{batch.Length} 个文件（仅查缺失文件）…");
    var packages=await LookupBatch(http,batch,work).ConfigureAwait(false);
    lock(meter){windowBytes=0;window.Restart();}
    await Parallel.ForEachAsync(batch,new ParallelOptions{MaxDegreeOfParallelism=4,CancellationToken=work},async(mod,ct)=>
    {
     if(!packages.TryGetValue(mod.LookupHash!,out var package))return;var(address,size)=package;
     if(Interlocked.Add(ref budget,-size)<0)throw new IOException("资源平台下载超过本次 2 GiB 上限。");
     progress?.Report($"资源平台并发下载（最多4个）：{mod.Name}");var temporary=Path.Combine(root,".pending-"+Guid.NewGuid().ToString("N"));var path=Path.Combine(root,mod.Hash.ToLowerInvariant()+".jar");
     try
     {
      var record=new CommunityVersionFile(mod.Name,size,address,true,mod.LookupHash);
      var fileClock=System.Diagnostics.Stopwatch.StartNew();
      progress?.Report($"Modrinth 文件：{mod.Name} · {size/1048576d:0.00} MiB · {address.Host}");
      var cached=await CommunityResourceDownload.SaveAsync(data,record,ct,bytes=>
      {
       received?.Invoke(bytes);
       lock(meter)
       {
        transferred+=bytes;windowBytes+=bytes;
        if(window.Elapsed.TotalSeconds>=.5)
        {
         progress?.Report($"资源平台下载 {Volatile.Read(ref completed)}/{pending.Count} · {mod.Name} · 已接收 {transferred/1048576d:0.0} MiB · 当前 {windowBytes/1024d/window.Elapsed.TotalSeconds:0} KiB/s");
         windowBytes=0;window.Restart();
        }
       }
      },transport).ConfigureAwait(false);
      progress?.Report($"资源平台已获取 {mod.Name} · {fileClock.Elapsed.TotalSeconds:0.0} 秒，正在复核房间指纹…");
      File.Copy(cached,temporary);
      if(new FileInfo(temporary).Length!=size||!await HasExpectedContent(temporary,mod,ct).ConfigureAwait(false))throw new InvalidDataException("下载的模组与房间指纹不一致。");
      ct.ThrowIfCancellationRequested();File.Move(temporary,path,true);paths[mod.Hash]=path;Interlocked.Increment(ref completed);
     }
     finally{File.Delete(temporary);}
    }).ConfigureAwait(false);
   }
   return candidates.Where(m=>paths.ContainsKey(m.Hash)).Select(m=>paths[m.Hash]).ToArray();
  }
  catch(OperationCanceledException)when(!token.IsCancellationRequested){throw new TimeoutException("模组下载等待超时，已保留完成且校验通过的缓存。");}
 }
 static async Task<bool> HasExpectedContent(string path,RoomModFile mod,CancellationToken token)=>string.Equals(await RoomModManifest.HashFileAsync(path,token).ConfigureAwait(false),mod.Hash,StringComparison.OrdinalIgnoreCase);
 static async Task<Dictionary<string,(Uri Address,long Size)>> LookupBatch(HttpClient http,IReadOnlyList<RoomModFile> mods,CancellationToken token)
 {
  using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);timeout.CancelAfter(TimeSpan.FromSeconds(25));
  var wanted=mods.Select(m=>m.LookupHash!.ToLowerInvariant()).ToHashSet(StringComparer.OrdinalIgnoreCase);
  using var request=new HttpRequestMessage(HttpMethod.Post,"https://api.modrinth.com/v2/version_files"){Content=System.Net.Http.Json.JsonContent.Create(new{hashes=wanted,algorithm="sha512"})};
  using var response=await http.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,timeout.Token).ConfigureAwait(false);response.EnsureSuccessStatusCode();using var stream=await response.Content.ReadAsStreamAsync(timeout.Token).ConfigureAwait(false);var buffer=new byte[8*1024*1024+1];var count=await stream.ReadAtLeastAsync(buffer,buffer.Length,false,timeout.Token).ConfigureAwait(false);if(count==buffer.Length)throw new InvalidDataException("模组批量查询记录过大。");
  using var json=JsonDocument.Parse(buffer.AsMemory(0,count));if(json.RootElement.ValueKind!=JsonValueKind.Object)throw new InvalidDataException("模组批量查询记录无效。");var result=new Dictionary<string,(Uri,long)>(StringComparer.OrdinalIgnoreCase);
  foreach(var item in json.RootElement.EnumerateObject())
  {
   if(!wanted.Contains(item.Name)||Property(item.Value,"files") is not{ValueKind:JsonValueKind.Array} files)continue;
   foreach(var file in files.EnumerateArray())
   {
    var digest=Property(Property(file,"hashes"),"sha512");var size=Property(file,"size");var url=Property(file,"url");
    if(digest.ValueKind==JsonValueKind.String&&string.Equals(digest.GetString(),item.Name,StringComparison.OrdinalIgnoreCase)&&size.ValueKind==JsonValueKind.Number&&size.TryGetInt64(out var length)&&length is >0 and <=MaxFileSize&&url.ValueKind==JsonValueKind.String&&Uri.TryCreate(url.GetString(),UriKind.Absolute,out var address)&&address.Scheme=="https"&&address.Host=="cdn.modrinth.com"&&address.IsDefaultPort&&address.UserInfo.Length==0&&address.AbsolutePath.StartsWith("/data/",StringComparison.Ordinal)&&address.AbsolutePath.EndsWith(".jar",StringComparison.OrdinalIgnoreCase)){result[item.Name]=(address,length);break;}
   }
  }
  return result;
 }

 static JsonElement Property(JsonElement parent, string name) =>
  parent.ValueKind == JsonValueKind.Object && parent.TryGetProperty(name, out var value) ? value : default;
}
