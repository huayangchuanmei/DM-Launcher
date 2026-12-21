using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;

namespace DMLauncher;

internal static class ModpackInstaller
{
 static readonly SemaphoreSlim Slots=new(12);

 internal static async Task<GameInstance> InstallAsync(string data, string pack, IProgress<string>? progress, CancellationToken token)
 {
  var curse=CurseForgePack.Read(pack);
  if(curse is not null)
  {
   var converted=await CurseForgePack.ConvertAsync(data,pack,curse,progress,token).ConfigureAwait(false);
   return await InstallAsync(data,converted,progress,token).ConfigureAwait(false);
  }
  var manifest = ModpackManifest.Read(pack);
  using var file = File.OpenRead(pack);
  var hash = Convert.ToHexString(await SHA512.HashDataAsync(file, token).ConfigureAwait(false));
  var records = Path.Combine(Path.GetFullPath(data), "pack-installations"); Directory.CreateDirectory(records);
  var record = InstancePaths.Inside(records, hash + ".json");
  if (File.Exists(record) && JsonSerializer.Deserialize<GameInstance>(await File.ReadAllTextAsync(record, token).ConfigureAwait(false)) is { } existing
   && Directory.Exists(existing.GameDirectory) && File.Exists(Path.Combine(existing.GameDirectory, "versions", existing.VersionId, existing.VersionId + ".json")))
   return existing;
  var stagingParent = Path.Combine(Path.GetFullPath(data), "pack-staging"); Directory.CreateDirectory(stagingParent);
  var staging = InstancePaths.Inside(stagingParent, Guid.NewGuid().ToString("N")); Directory.CreateDirectory(staging);
  GameInstance? prepared = null; var completed = false;
  try
  {
   var count = 0;
   long bytes=0,total=manifest.Files.Sum(f=>f.Size),last=0;
   var gate=new object();
   void Report(long delta,bool done,string? retry=null){
    lock(gate){
     bytes+=delta;if(done)count++;
     var now=Environment.TickCount64;
     if(!done&&retry==null&&now-last<350)return;
     last=now;
     progress?.Report($"整合包文件 {count} / {manifest.Files.Count} · {bytes/1048576d:F1} / {total/1048576d:F1} MB"+retry);
    }
   }
   Report(0,false," · 正在连接下载源");
   await Parallel.ForEachAsync(manifest.Files, new ParallelOptions { MaxDegreeOfParallelism = 10, CancellationToken = token }, async (item, work) =>
   {
    long transferred=0;
    await Slots.WaitAsync(work).ConfigureAwait(false);
    string cached;
    try{
     cached=await DownloadAsync(data,item,work,n=>{transferred+=n;Report(n,false);},
      host=>Report(0,false," · 重试 "+Path.GetFileName(item.Path)+" · "+host)).ConfigureAwait(false);
    }finally{Slots.Release();}
    var destination = ModpackManifest.FilePath(staging, item.Path); Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
    File.Copy(cached, destination, false);
    Report(item.Size-transferred,true);
   }).ConfigureAwait(false);
   ExtractOverrides(pack, staging, token);
   var requirement = new RoomEnvironment(manifest.Minecraft, manifest.Minecraft, manifest.Loader, manifest.LoaderVersion, null, 0, RoomModManifest.Digest([]));
   prepared = await InternetRoomPreparation.PrepareAsync(data, requirement, [], progress, token,
    "mrpack-" + hash + "-" + Guid.NewGuid().ToString("N")).ConfigureAwait(false)
    ?? throw new InvalidDataException("无法安装此整合包的加载器。");
   foreach (var item in Directory.EnumerateFiles(staging, "*", SearchOption.AllDirectories))
   {
    token.ThrowIfCancellationRequested();
    var target = ModpackManifest.FilePath(prepared.GameDirectory, Path.GetRelativePath(staging, item).Replace('\\', '/'));
    Directory.CreateDirectory(Path.GetDirectoryName(target)!); File.Copy(item, target, false);
   }
   progress?.Report("正在准备整合包游戏资源…");
   var launcher = ReliableGameLauncher.Create(prepared.GameDirectory, data);
   await ReliableGameLauncher.EnsureInstalledJavaAsync(launcher, prepared.VersionId, data, progress, token).ConfigureAwait(false);
   await launcher.InstallAsync(prepared.VersionId, token).ConfigureAwait(false);
   prepared = prepared with { Name = manifest.Name };
   var pending = record + ".tmp";
   await File.WriteAllTextAsync(pending, JsonSerializer.Serialize(prepared), token).ConfigureAwait(false);
   File.Move(pending, record, true); completed = true;
   progress?.Report("整合包安装完成。"); return prepared;
  }
  finally
  {
   DeleteOwned(staging, stagingParent);
   if (!completed && prepared is not null) DeleteOwned(prepared.GameDirectory, Path.Combine(Path.GetFullPath(data), "network-instances"));
  }
 }

 internal static void ExtractOverrides(string pack, string destination, CancellationToken token)
 {
  using var archive = ZipFile.OpenRead(pack); long total = 0;
  foreach (var prefix in new[] { "overrides/", "client-overrides/" })
  {
   var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
   foreach (var entry in archive.Entries.Where(entry => entry.FullName.StartsWith(prefix, StringComparison.Ordinal)))
   {
    token.ThrowIfCancellationRequested();
    var relative = entry.FullName[prefix.Length..];
    if (relative.Length == 0 || relative.EndsWith('/')) continue;
    var path = ModpackManifest.FilePath(destination, relative);
    if (!names.Add(relative) || entry.Length > 256L * 1024 * 1024 || (total += entry.Length) > 2L * 1024 * 1024 * 1024)
     throw new InvalidDataException("整合包覆盖文件重复或过大。");
    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
    using var source = entry.Open(); using var target = File.Create(path);
    var buffer = new byte[81920]; long written = 0; int read;
    while ((read = source.Read(buffer)) > 0)
    {
     token.ThrowIfCancellationRequested();
     if ((written += read) > entry.Length) throw new InvalidDataException("整合包覆盖文件解压大小无效。");
     target.Write(buffer, 0, read);
    }
   }
  }
 }

 internal static async Task<string> DownloadAsync(string data, ModpackFile file, CancellationToken token,Action<long>? received=null,Action<string>? retry=null)
 {
  var root = Path.Combine(Path.GetFullPath(data), "pack-file-cache"); Directory.CreateDirectory(root);
  var target = InstancePaths.Inside(root, file.Hash.ToLowerInvariant());
  if (File.Exists(target) && new FileInfo(target).Length == file.Size && await CommunityResourceDownload.VerifyAsync(target, file.Hash, token).ConfigureAwait(false)) return target;
  using var deadline=CancellationTokenSource.CreateLinkedTokenSource(token);
  deadline.CancelAfter(CommunityResourceDownload.TransferBudget(file.Size));
  var source=new CommunityVersionFile(Path.GetFileName(file.Path),file.Size,file.Downloads[0],true,file.Hash);
  try{
   await CommunityResourceDownload.DownloadAsync(target,source,file.Hash,deadline.Token,received,null,file.Downloads,retry).ConfigureAwait(false);
   return target;
  }catch(OperationCanceledException) when(!token.IsCancellationRequested){
   throw new TimeoutException("整合包文件下载超时："+file.Path);
  }
 }

 static void DeleteOwned(string path, string parent)
 {
  path = Path.GetFullPath(path); parent = Path.GetFullPath(parent);
  if (Path.GetDirectoryName(path) != parent) throw new InvalidDataException("临时目录超出预期位置。");
  if (Directory.Exists(path)) Directory.Delete(path, true);
 }
}
