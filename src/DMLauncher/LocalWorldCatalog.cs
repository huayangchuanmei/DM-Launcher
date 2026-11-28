using System.IO;
namespace DMLauncher;
public record LocalWorldFolder(string Name,string Directory,DateTime LastModifiedUtc,string? IconPath);
public static class LocalWorldCatalog
{
 public static IReadOnlyList<LocalWorldFolder> Read(string gameDirectory)
 {
  if(!System.IO.Directory.Exists(gameDirectory))throw new DirectoryNotFoundException("游戏目录不存在，请检查磁盘或目录位置。");
  var saves=Path.Combine(gameDirectory,"saves");
  if(!System.IO.Directory.Exists(saves))return Array.Empty<LocalWorldFolder>();
  return System.IO.Directory.EnumerateDirectories(saves)
   .Where(path=>!Path.GetFileName(path).StartsWith(".dm-",StringComparison.OrdinalIgnoreCase)&&File.Exists(Path.Combine(path,"level.dat")))
   .Select(path=>new LocalWorldFolder(Path.GetFileName(path),path,File.GetLastWriteTimeUtc(Path.Combine(path,"level.dat")),File.Exists(Path.Combine(path,"icon.png"))?Path.Combine(path,"icon.png"):null))
   .OrderBy(x=>x.Name,StringComparer.OrdinalIgnoreCase).ToArray();
 }
}
