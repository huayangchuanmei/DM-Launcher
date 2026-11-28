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
   path.Library = Path.Combine(shared, "libraries");
   path.Runtime = Path.Combine(shared, "runtime");
   reuse = new GameFileReuse(data, directory);
  }
  var parameters = MinecraftLauncherParameters.CreateDefault(path, Http);
  parameters.GameInstaller = new RetryingInstaller(Http, reuse);
  return new MinecraftLauncher(parameters);
 }

 internal static void UseExistingJava(MinecraftLauncher launcher)
 {
  foreach (var extractor in launcher.FileExtractors.OfType<JavaFileExtractor>().ToArray())
   launcher.FileExtractors.Remove(extractor);
 }

 internal static async Task<bool> ReuseInstalledJavaAsync(MinecraftLauncher launcher, string versionId, string data, CancellationToken token)
 {
  var version = await launcher.GetVersionAsync(versionId, token).ConfigureAwait(false);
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

 sealed class RetryingInstaller(HttpClient http, GameFileReuse? reuse) : ParallelGameInstaller(4, LauncherSettings.Active.DownloadParallel, 256, http)
 {
  protected override async Task Download(GameFile file, IProgress<ByteProgress>? progress, CancellationToken token)
  {
   if (reuse is not null && await reuse.TryRestoreAsync(file, token).ConfigureAwait(false))
   {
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
