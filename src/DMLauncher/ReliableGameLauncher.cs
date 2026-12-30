using System.IO;
using System.Net.Http;
using CmlLib.Core;
using CmlLib.Core.Installers;
using CmlLib.Core.Files;
using CmlLib.Core.FileExtractors;
using CmlLib.Core.Version;

namespace DMLauncher;

internal static class ReliableGameLauncher
{
 internal static string LibraryRoot(string directory,string data) => Directory.Exists(Path.Combine(directory,"libraries"))
  ? Path.Combine(directory,"libraries") : Path.Combine(data,"room-game","libraries");
 static readonly HttpClient Http = new(new GameDownloadHandler())
  { Timeout = TimeSpan.FromMinutes(3) };

 internal static MinecraftLauncher Create(string directory, string? data = null)
 {
  var path = new MinecraftPath(directory);
  var parent = Directory.GetParent(Path.GetFullPath(directory));
  if (data is null && parent?.Name == "network-instances") data = parent.Parent?.FullName;
  GameFileReuse? reuse = null;
  if (data is not null)
  {
   var shared = Path.Combine(Path.GetFullPath(data), "room-game");
   path.Assets = Path.Combine(shared, "assets");
   // Imported Forge installations contain generated SRG/extra/client jars which
   // are not downloadable entries in the version manifest. Keep their library
   // root intact instead of redirecting it to an incomplete shared cache.
   path.Library = LibraryRoot(directory,data);
   path.Runtime = Path.Combine(shared, "runtime");
   reuse = new GameFileReuse(data, directory);
  }
  var parameters = MinecraftLauncherParameters.CreateDefault(path, Http);
  parameters.GameInstaller = new RetryingInstaller(Http, reuse);
  return new MinecraftLauncher(parameters);
 }

 // A complete installed inheritance chain must not depend on fetching the online version list.
 internal static async Task<IVersion> GetVersionAsync(MinecraftLauncher launcher,string id,CancellationToken token)
 {
  var local=await new CmlLib.Core.VersionLoader.LocalJsonVersionLoader(launcher.MinecraftPath).GetVersionMetadatasAsync(token).ConfigureAwait(false);
  var pending=id;var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);bool complete=true;
  while(true)
  {
   token.ThrowIfCancellationRequested();
   if(!seen.Add(pending)||seen.Count>8)throw new InvalidDataException("实例版本继承链循环或过长。");
   var file=InstancePaths.Inside(launcher.MinecraftPath.BasePath,"versions/"+pending+"/"+pending+".json");
   if(!local.Contains(pending)||!File.Exists(file)){complete=false;break;}
   using var json=System.Text.Json.JsonDocument.Parse(await File.ReadAllTextAsync(file,token).ConfigureAwait(false));
   if(!json.RootElement.TryGetProperty("inheritsFrom",out var parent)||parent.ValueKind!=System.Text.Json.JsonValueKind.String)break;
   pending=parent.GetString()!;
  }
  if(complete)
  {
   return await local.GetVersionAsync(id,token).ConfigureAwait(false);
  }
  return await launcher.GetVersionAsync(id,token).ConfigureAwait(false);
 }

 internal static IReadOnlyList<string> RepairedFiles(MinecraftLauncher launcher)
  =>launcher.GameInstaller is RetryingInstaller installer?installer.Repaired.Keys.Order(StringComparer.OrdinalIgnoreCase).ToArray():[];

 internal static async Task<System.Diagnostics.Process> InstallAndBuildProcessAsync(MinecraftLauncher launcher,IVersion version,CmlLib.Core.ProcessBuilder.MLaunchOption options,CancellationToken token)
 {
  await launcher.InstallAsync(version,token).ConfigureAwait(false);
  return launcher.BuildProcess(version,options);
 }

 internal static void UseExistingJava(MinecraftLauncher launcher)
 {
  foreach (var extractor in launcher.FileExtractors.OfType<JavaFileExtractor>().ToArray())
   launcher.FileExtractors.Remove(extractor);
 }

 internal static async Task<bool> ReuseInstalledJavaAsync(MinecraftLauncher launcher, string versionId, string data, CancellationToken token)
 {
  var version = await GetVersionAsync(launcher,versionId, token).ConfigureAwait(false);
  var declared = version.GetInheritedProperty(value => value.JavaVersion)?.MajorVersion;
  var major = int.TryParse(declared, out var parsed) ? parsed : 8;
  foreach (var candidate in RoomJavaDiscovery.FindInstalled(major, token, RoomJavaDownload.CacheRoot(data)))
  {
   try
   {
    if ((await RoomJavaProbe.ReadAsync(candidate.Executable, token).ConfigureAwait(false)).Major != major) continue;
    UseExistingJava(launcher);
    return true;
   }
   catch (Exception ex) when (ex is IOException or System.ComponentModel.Win32Exception or TimeoutException or InvalidDataException) { }
  }
  return false;
 }

 internal static async Task<InstalledRoomJava> EnsureInstalledJavaAsync(MinecraftLauncher launcher,string versionId,string data,IProgress<string>? progress,CancellationToken token,
  Func<int,IProgress<string>?,CancellationToken,Task<InstalledRoomJava>>? install=null)
 {
  var version=await GetVersionAsync(launcher,versionId,token).ConfigureAwait(false);
  var declared=version.GetInheritedProperty(value=>value.JavaVersion)?.MajorVersion;
  var major=int.TryParse(declared,out var parsed)?parsed:8;
  foreach(var candidate in RoomJavaDiscovery.FindInstalled(major,token,RoomJavaDownload.CacheRoot(data)))
  {
   try
   {
    var actual=await RoomJavaProbe.ReadAsync(candidate.Executable,token).ConfigureAwait(false);
    if(actual.Major!=major)continue;
    UseExistingJava(launcher);progress?.Report($"已复用本机 Java {major}。");return new(candidate.Executable,actual);
   }
   catch(Exception ex)when(ex is IOException or System.ComponentModel.Win32Exception or TimeoutException or InvalidDataException){}
  }
  progress?.Report($"缺少 Java {major}，正在通过统一下载服务自动补齐…");
  var runtime=install is null?await RoomJavaDownload.InstallAsync(data,major,progress,token).ConfigureAwait(false):await install(major,progress,token).ConfigureAwait(false);
  if(runtime.Version.Major!=major)throw new InvalidDataException("自动补齐的 Java 与游戏要求不匹配。");
  UseExistingJava(launcher);return runtime;
 }

 sealed class RetryingInstaller(HttpClient http, GameFileReuse? reuse) : ParallelGameInstaller(4, LauncherSettings.Active.DownloadParallel, 256, http)
 {
  internal readonly System.Collections.Concurrent.ConcurrentDictionary<string,byte> Repaired=new(StringComparer.OrdinalIgnoreCase);
  protected override async Task Download(GameFile file, IProgress<ByteProgress>? progress, CancellationToken token)
  {
   if (reuse is not null && await reuse.TryRestoreAsync(file, token).ConfigureAwait(false))
   {
    Repaired.TryAdd(file.Path??"运行文件",0);
    var length = new FileInfo(file.Path!).Length;
    progress?.Report(new ByteProgress(length, length));
    return;
   }
   for (var attempt = 0; ; attempt++)
   {
    token.ThrowIfCancellationRequested();
    try
    {
     await base.Download(file, progress, token).ConfigureAwait(false);
     Repaired.TryAdd(file.Path??"运行文件",0);
     return;
    }
    catch (Exception ex) when (attempt < 3 && !token.IsCancellationRequested
     && ex is IOException or HttpRequestException or TaskCanceledException)
    {
     await Task.Delay(TimeSpan.FromSeconds(attempt + 1), token).ConfigureAwait(false);
    }
   }
  }
 }
}
