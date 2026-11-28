using System.IO;
using System.IO.Compression;

namespace DMLauncher;

internal static class CommunityResourceInstall
{
 internal static bool SupportsCategory(string category) => category is "Mod" or "资源包" or "光影包" or "数据包";

 internal static bool CanInstall(string category, CommunityVersion version, CommunityVersionFile file, GameInstance instance)
 {
  if (!SupportsCategory(category) || !CommunityResourceDownload.CanSave(file)
   || version.Files.FirstOrDefault() != file || version.RequiredDependencies != 0 || version.IncompatibleDependencies != 0
   || !version.GameVersions.Contains(instance.Version, StringComparer.OrdinalIgnoreCase)
   || string.IsNullOrEmpty(instance.GameDirectory) || !Path.IsPathFullyQualified(instance.GameDirectory) || !Directory.Exists(instance.GameDirectory))
   return false;

  if (category == "资源包")
   return file.Name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) && version.Loaders.Contains("minecraft", StringComparer.OrdinalIgnoreCase);
  if (category == "光影包") return file.Name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase);
  if (category == "数据包") return file.Name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)
   && version.Loaders.Any(loader => loader is "datapack" or "minecraft");

  var loader = instance.Loader?.ToLowerInvariant();
  return file.Name.EndsWith(".jar", StringComparison.OrdinalIgnoreCase) && loader is "fabric" or "forge" or "neoforge" or "quilt"
   && version.Loaders.Contains(loader, StringComparer.OrdinalIgnoreCase);
 }

 internal static async Task<string> InstallAsync(string category, CommunityVersion version, CommunityVersionFile file,
  GameInstance instance, string saved, CancellationToken token, string? world = null, Action<string>? created = null)
 {
  token.ThrowIfCancellationRequested();
  if (!CanInstall(category, version, file, instance))
   throw new InvalidDataException("文件、依赖或目标实例不符合安装条件。");
  var root = InstancePaths.Game(instance);
  if ((File.GetAttributes(root) & FileAttributes.ReparsePoint) != 0)
   throw new InvalidDataException("游戏目录指向其他位置，无法安装。");
  if (category != "Mod")
  {
   using var archive = ZipFile.OpenRead(saved);
   if (archive.Entries.Count > 20000 || (category == "光影包"
     ? !archive.Entries.Any(entry => entry.FullName.StartsWith("shaders/", StringComparison.OrdinalIgnoreCase))
     : archive.GetEntry("pack.mcmeta") is null)) throw new InvalidDataException("压缩包不包含此类资源所需的内容。");
  }
  string directory;
  if (category == "数据包")
  {
   var saves = InstancePaths.Inside(root, "saves");
   if (world is null || !File.Exists(Path.Combine(world, "level.dat"))) throw new InvalidDataException("请先选择一个已有世界。");
   var relative = Path.GetRelativePath(saves, Path.GetFullPath(world)).Replace('\\', '/');
   var checkedWorld = InstancePaths.Inside(saves, relative);
   directory = InstancePaths.Inside(checkedWorld, "datapacks");
  }
  else directory = InstancePaths.Inside(root, category switch { "Mod" => "mods", "光影包" => "shaderpacks", _ => "resourcepacks" });
  Directory.CreateDirectory(directory);
  if ((File.GetAttributes(directory) & FileAttributes.ReparsePoint) != 0)
   throw new InvalidDataException("资源目录指向其他位置，无法安装。");
  var target = InstancePaths.Inside(directory, file.Name);
  if (File.Exists(target)) return await CheckExistingAsync(target, file, token).ConfigureAwait(false);
  if (category == "Mod" && File.Exists(target + ".disabled"))
   throw new InvalidDataException("实例中已有同名的禁用模组。");

  var pending = Path.Combine(directory, $".dm-install-{Guid.NewGuid():N}.tmp");
  try
  {
   using (var source = new FileStream(saved, FileMode.Open, FileAccess.Read, FileShare.Read, 81920,
    FileOptions.Asynchronous | FileOptions.SequentialScan))
   {
    if (source.Length != file.Size) throw new InvalidDataException("下载文件已更改。");
    using var destination = new FileStream(pending, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, FileOptions.Asynchronous);
    await source.CopyToAsync(destination, token).ConfigureAwait(false);
   }
   if (new FileInfo(pending).Length != file.Size || !await CommunityResourceDownload.VerifyAsync(pending, file.Hash!, token).ConfigureAwait(false))
    throw new InvalidDataException("安装副本未通过校验。");
   token.ThrowIfCancellationRequested();
   if (category == "Mod" && File.Exists(target + ".disabled"))
    throw new InvalidDataException("实例中已有同名的禁用模组。");
   try { File.Move(pending, target); created?.Invoke(target); }
   catch (IOException) when (File.Exists(target))
   { return await CheckExistingAsync(target, file, token).ConfigureAwait(false); }
   return target;
  }
  finally { File.Delete(pending); }
 }

 static async Task<string> CheckExistingAsync(string path, CommunityVersionFile file, CancellationToken token)
 {
  if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0 || new FileInfo(path).Length != file.Size
   || !await CommunityResourceDownload.VerifyAsync(path, file.Hash!, token).ConfigureAwait(false))
   throw new InvalidDataException("目标目录已有同名文件，已保留原文件。");
  return path;
 }
}
