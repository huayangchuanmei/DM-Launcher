using System.IO;
namespace DMLauncher;
public record LocalDataPackCandidate(string Name,string FullPath,bool IsDirectory);
public static class LocalDataPackCatalog
{
 public static IReadOnlyList<LocalDataPackCandidate> Read(string worldDirectory)
 {
  if(!Directory.Exists(worldDirectory)||!File.Exists(Path.Combine(worldDirectory,"level.dat")))throw new DirectoryNotFoundException("世界目录不可用或缺少 level.dat 标记，请返回世界管理重新选择。");
  var directory=Path.Combine(worldDirectory,"datapacks");if(!Directory.Exists(directory))return Array.Empty<LocalDataPackCandidate>();
  return Directory.EnumerateFiles(directory).Where(path=>path.EndsWith(".zip",StringComparison.OrdinalIgnoreCase)).Select(path=>new LocalDataPackCandidate(Path.GetFileName(path),path,false))
   .Concat(Directory.EnumerateDirectories(directory).Where(path=>File.Exists(Path.Combine(path,"pack.mcmeta"))).Select(path=>new LocalDataPackCandidate(Path.GetFileName(path),path,true)))
   .OrderBy(x=>x.Name,StringComparer.OrdinalIgnoreCase).ToArray();
 }
}
