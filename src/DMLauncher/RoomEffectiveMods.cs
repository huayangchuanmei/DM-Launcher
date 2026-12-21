using System.IO;
using System.Security.Cryptography;

namespace DMLauncher;

internal static class RoomEffectiveMods
{
 internal static IReadOnlyList<LocalModFile> Read(string root)
 {
  if(Directory.Exists(Path.Combine(root,"mods")))_=InstancePaths.Inside(root,"mods");
  var active = Path.Combine(root, "automodpack", "client", "active");
  var files = LocalModCatalog.Read(root).Where(file => file.Enabled).ToList();
  if (Directory.Exists(Path.Combine(active, "mods")))
  {
   foreach (var part in new[] { Path.Combine(root, "automodpack"), Path.Combine(root, "automodpack", "client"), active, Path.Combine(active, "mods") })
    if ((File.GetAttributes(part) & FileAttributes.ReparsePoint) != 0)
     throw new InvalidDataException("AutoModpack active directory cannot be a symbolic link.");
   files.AddRange(LocalModCatalog.Read(active).Where(file => file.Enabled));
  }
  var unique = new List<LocalModFile>();
  foreach(var file in files)if((File.GetAttributes(file.FullPath)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException("Mod 文件不能是符号链接："+file.FileName);
  foreach (var group in files.GroupBy(file => file.FileName, StringComparer.OrdinalIgnoreCase))
  {
   var first = group.First();
   if (group.Count() > 1)
   {
    byte[] Hash(LocalModFile file)
    {
     if ((File.GetAttributes(file.FullPath) & FileAttributes.ReparsePoint) != 0)
      throw new InvalidDataException("Mod file cannot be a symbolic link: " + file.FileName);
     using var stream = File.OpenRead(file.FullPath);
     return SHA256.HashData(stream);
    }
    var expected = Hash(first);
    foreach (var other in group.Skip(1))
     if (other.Size != first.Size || !expected.AsSpan().SequenceEqual(Hash(other)))
      throw new InvalidDataException("同名 Mod 内容不同，请核对普通 mods 与 AutoModpack 活动目录：" + group.Key);
   }
   unique.Add(first);
  }
  return unique.OrderBy(file => file.FileName, StringComparer.OrdinalIgnoreCase).ToArray();
 }
}
