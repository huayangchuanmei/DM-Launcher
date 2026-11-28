using System.IO;
namespace DMLauncher;
public record LocalModFile(string FileName,string FullPath,bool Enabled,long Size);
public static class LocalModCatalog
{
 public static IReadOnlyList<LocalModFile> Read(string gameDirectory)
 {
  if(!Directory.Exists(gameDirectory))throw new DirectoryNotFoundException("游戏目录不存在，请检查磁盘或目录位置。");
  var directory=Path.Combine(gameDirectory,"mods");
  if(!Directory.Exists(directory))return Array.Empty<LocalModFile>();
  return Directory.EnumerateFiles(directory).Where(path=>path.EndsWith(".jar",StringComparison.OrdinalIgnoreCase)||path.EndsWith(".jar.disabled",StringComparison.OrdinalIgnoreCase))
   .Select(path=>new LocalModFile(Path.GetFileName(path),path,!path.EndsWith(".disabled",StringComparison.OrdinalIgnoreCase),new FileInfo(path).Length))
   .OrderBy(x=>x.FileName,StringComparer.OrdinalIgnoreCase).ToArray();
 }
}
