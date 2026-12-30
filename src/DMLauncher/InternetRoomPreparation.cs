using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CmlLib.Core;
using CmlLib.Core.Installer.Forge;

namespace DMLauncher;

internal static class InternetRoomPreparation
{
 internal static async Task<GameInstance?> PrepareAsync(string data, RoomEnvironment required, IReadOnlyList<RoomModFile> mods,
  IProgress<string>? progress, CancellationToken token, string? instanceKey = null, System.Net.IPEndPoint? modEndpoint = null, Guid? roomSession = null,
  Func<IReadOnlyList<RoomModFile>,Task<bool>>? confirmHostTransfer = null,RoomResourceRoute? resourceRoute=null)
 {
  if (!required.IsValid()) throw new InvalidDataException("房间环境无效。");
  if (mods.Count != required.ModCount || !string.Equals(RoomModManifest.Digest(mods), required.ModDigest, StringComparison.OrdinalIgnoreCase))
   throw new InvalidDataException("房间模组清单校验失败。");
  if (required.Loader is not ("Vanilla" or "Fabric" or "Forge" or "NeoForge" or "OptiFine")) return null;
  if (required.Loader is "Forge" or "NeoForge" && string.IsNullOrWhiteSpace(required.LoaderVersion)) return null;
  if (required.Loader == "Fabric" && !RoomGameClient.CanPrepare(required.LoaderVersion)) return null;
  if (required.Loader == "OptiFine" && !RoomGameClient.CanPrepare(required.LoaderVersion)) return null;
  var identity = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
   required.GameVersion + "\n" + required.Loader + "\n" + required.LoaderVersion + "\n" + required.ModDigest
   + (instanceKey is null ? "" : "\n" + instanceKey))));
  var root = Path.Combine(Path.GetFullPath(data), "network-instances", identity);
  Directory.CreateDirectory(root);
  if ((File.GetAttributes(root) & FileAttributes.ReparsePoint) != 0)
   throw new InvalidDataException("联机实例目录无法验证。");
  if (mods.Count > 0)
  {
   var session = new Guid(Convert.FromHexString(identity[..32]));
   var prepared=await RoomModAcquisition.PrepareAsync(data,session,root,required,mods,progress,token,modEndpoint,roomSession,confirmHostTransfer,route:resourceRoute).ConfigureAwait(false);
   var preparedDirectory = prepared.Directory ?? throw new IOException("联机模组准备未完成。");
   var target = Path.Combine(root, "mods");
   if (!Directory.Exists(target))
   {
    var staging = Path.Combine(root, ".mods-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(staging);
    try
    {
     foreach (var file in Directory.EnumerateFiles(preparedDirectory, "*.jar"))
     {
      token.ThrowIfCancellationRequested();
      File.Copy(file, Path.Combine(staging, Path.GetFileName(file)));
     }
     token.ThrowIfCancellationRequested();
     Directory.Move(staging, target);
    }
    finally
    {
     if (Directory.Exists(staging))
     {
      foreach (var file in Directory.EnumerateFiles(staging)) File.Delete(file);
      Directory.Delete(staging);
     }
    }
   }
  }
  var game = await RoomGameClient.PrepareAsync(data, required.GameVersion, progress, token).ConfigureAwait(false);
  await SaveVersion(root, required.GameVersion, await File.ReadAllBytesAsync(game.Metadata, token).ConfigureAwait(false), token).ConfigureAwait(false);
  var clientJar = Path.Combine(root, "versions", required.GameVersion, required.GameVersion + ".jar");
  if (!await SameClientAsync(game.Client, clientJar, token).ConfigureAwait(false))
  {
   var temporary = clientJar + "." + Guid.NewGuid().ToString("N") + ".tmp";
   try
   {
    using (var input = File.OpenRead(game.Client))
    using (var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, FileOptions.Asynchronous))
     await input.CopyToAsync(output, token).ConfigureAwait(false);
    token.ThrowIfCancellationRequested();
    File.Move(temporary, clientJar, overwrite: true);
   }
   finally { File.Delete(temporary); }
  }
  var versionId = required.GameVersion;
  if (required.Loader == "OptiFine")
   versionId = await RoomOptifineInstaller.PrepareAsync(data, root, required.GameVersion, required.LoaderVersion!, progress, token).ConfigureAwait(false);
  if (required.Loader == "Fabric")
  {
   var loader = await RoomGameClient.PrepareFabricAsync(data, required.GameVersion, required.LoaderVersion!, progress, token).ConfigureAwait(false);
   var bytes = await File.ReadAllBytesAsync(loader.Profile, token).ConfigureAwait(false);
   using var profile = JsonDocument.Parse(bytes);
   versionId = profile.RootElement.GetProperty("id").GetString() ?? throw new InvalidDataException("Fabric 配置缺少标识。");
   await SaveVersion(root, versionId, bytes, token).ConfigureAwait(false);
  }
  if (required.Loader is "Forge" or "NeoForge")
  {
   var launcher = ReliableGameLauncher.Create(root, data);
   var version = await ReliableGameLauncher.GetVersionAsync(launcher,required.GameVersion, token).ConfigureAwait(false);
   var runtime = version.JavaVersion?.MajorVersion;
   var major = required.JavaMajor ?? (int.TryParse(runtime, out var value) ? value : 8);
   string? java = null;
   foreach (var candidate in RoomJavaDiscovery.FindInstalled(major, token, RoomJavaDownload.CacheRoot(data)))
   {
    try
    {
     if ((await RoomJavaProbe.ReadAsync(candidate.Executable, token).ConfigureAwait(false)).Major == major)
     { java = candidate.Executable; break; }
    }
    catch (Exception ex) when (ex is IOException or TimeoutException or System.ComponentModel.Win32Exception) { }
   }
   java ??= (await RoomJavaDownload.InstallAsync(data, major, progress, token,resourceRoute).ConfigureAwait(false)).Executable;
   progress?.Report($"正在安装 {required.Loader} {required.LoaderVersion}…");
   var installer = new ForgeInstaller(launcher);
   var forgeVersion = required.LoaderVersion!;
   if (forgeVersion.StartsWith(required.GameVersion + "-", StringComparison.Ordinal))
    forgeVersion = forgeVersion[(required.GameVersion.Length + 1)..];
   var options = new ForgeInstallOptions
   {
    JavaPath = java,
    VanillaClientPrepared = true,
    CancellationToken = token,
    FileProgress = new Progress<CmlLib.Core.Installers.InstallerProgressChangedEventArgs>(item =>
     progress?.Report($"Forge 文件准备 {item.ProgressedTasks}/{item.TotalTasks} · {item.Name}"))
   };
   for (var attempt = 0; ; attempt++)
   {
    try
    {
     versionId = required.Loader == "NeoForge"
      ? await new CmlLib.Core.Installer.NeoForge.NeoForgeInstaller(launcher).Install(required.GameVersion, required.LoaderVersion!, options).ConfigureAwait(false)
      : await installer.Install(required.GameVersion, forgeVersion, options).ConfigureAwait(false);
     break;
    }
    catch (Exception ex) when (attempt < 2 && !token.IsCancellationRequested
     && ex is IOException or System.Net.Http.HttpRequestException)
    {
     progress?.Report($"Forge 下载连接中断，正在重试 {attempt + 1}/2…");
     await Task.Delay(TimeSpan.FromSeconds(2 * (attempt + 1)), token).ConfigureAwait(false);
    }
   }
  }
  var instance = new GameInstance(identity, $"联机 {required.GameVersion} {required.Loader}", root, versionId,
   required.GameVersion, required.Loader){SettingsDirectory=data};
  if (await RoomEnvironment.FindCompatibleAsync([instance], required, token).ConfigureAwait(false) is null)
   throw new InvalidDataException("安装结果与所选游戏版本或加载器不一致。");
  return instance;
 }

 static async Task<bool> SameClientAsync(string verified, string target, CancellationToken token)
 {
  if (!File.Exists(target) || new FileInfo(target).Length != new FileInfo(verified).Length) return false;
  using var first = File.OpenRead(verified);
  using var second = File.OpenRead(target);
  var expected = await SHA1.HashDataAsync(first, token).ConfigureAwait(false);
  var actual = await SHA1.HashDataAsync(second, token).ConfigureAwait(false);
  return expected.SequenceEqual(actual);
 }

 static async Task SaveVersion(string root, string id, byte[] bytes, CancellationToken token)
 {
  if (!RoomGameClient.CanPrepare(id)) throw new InvalidDataException("游戏版本标识无效。");
  var versions = Path.Combine(root, "versions");
  Directory.CreateDirectory(versions);
  var directory = Path.Combine(versions, id);
  Directory.CreateDirectory(directory);
  if ((File.GetAttributes(versions) & FileAttributes.ReparsePoint) != 0
   || (File.GetAttributes(directory) & FileAttributes.ReparsePoint) != 0)
   throw new InvalidDataException("版本目录无法验证。");
  var target = Path.Combine(directory, id + ".json");
  var temporary = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
  try
  {
   await File.WriteAllBytesAsync(temporary, bytes, token).ConfigureAwait(false);
   token.ThrowIfCancellationRequested();
   File.Move(temporary, target, overwrite: true);
  }
  finally { File.Delete(temporary); }
 }
}
