using System.IO;
namespace DMLauncher;
public record LocalResourcePackCandidate(string Name,string FullPath,bool IsDirectory);
public static class LocalResourcePackCatalog
{
 public static IReadOnlyList<LocalResourcePackCandidate> Read(string gameDirectory)
 {
  if(!Directory.Exists(gameDirectory))throw new DirectoryNotFoundException("游戏目录不存在，请检查磁盘或目录位置。");
  var directory=Path.Combine(gameDirectory,"resourcepacks");if(!Directory.Exists(directory))return Array.Empty<LocalResourcePackCandidate>();
  return Directory.EnumerateFiles(directory).Where(path=>path.EndsWith(".zip",StringComparison.OrdinalIgnoreCase)).Select(path=>new LocalResourcePackCandidate(Path.GetFileName(path),path,false))
   .Concat(Directory.EnumerateDirectories(directory).Where(path=>File.Exists(Path.Combine(path,"pack.mcmeta"))).Select(path=>new LocalResourcePackCandidate(Path.GetFileName(path),path,true)))
   .OrderBy(x=>x.Name,StringComparer.OrdinalIgnoreCase).ToArray();
 }
}
