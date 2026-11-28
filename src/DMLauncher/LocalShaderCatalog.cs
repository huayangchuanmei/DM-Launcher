using System.IO;
namespace DMLauncher;
public record LocalShaderCandidate(string Name,string FullPath,bool IsDirectory);
public static class LocalShaderCatalog
{
 public static IReadOnlyList<LocalShaderCandidate> Read(string gameDirectory)
 {
  if(!Directory.Exists(gameDirectory))throw new DirectoryNotFoundException("游戏目录不存在，请检查磁盘或目录位置。");
  var directory=Path.Combine(gameDirectory,"shaderpacks");if(!Directory.Exists(directory))return Array.Empty<LocalShaderCandidate>();
  return Directory.EnumerateFiles(directory).Where(path=>path.EndsWith(".zip",StringComparison.OrdinalIgnoreCase)).Select(path=>new LocalShaderCandidate(Path.GetFileName(path),path,false))
   .Concat(Directory.EnumerateDirectories(directory).Where(path=>Directory.Exists(Path.Combine(path,"shaders"))).Select(path=>new LocalShaderCandidate(Path.GetFileName(path),path,true)))
   .OrderBy(x=>x.Name,StringComparer.OrdinalIgnoreCase).ToArray();
 }
}
