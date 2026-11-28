using System.IO;

namespace DMLauncher;

internal static class InstancePaths
{
 internal static string Game(GameInstance instance)
 {
  var root = Path.GetFullPath(instance.GameDirectory);
  var isolated = Inside(root, "versions/" + instance.VersionId);
  return Directory.Exists(isolated) && (File.Exists(Path.Combine(isolated, "options.txt"))
   || File.Exists(Path.Combine(isolated, ".dm-isolated")) || Directory.Exists(Path.Combine(isolated, "mods"))) ? isolated : root;
 }

 internal static string Inside(string root, string relative)
 {
  if (string.IsNullOrWhiteSpace(relative) || Path.IsPathRooted(relative) || relative.Contains(':') || relative.Contains('\\'))
   throw new InvalidDataException("文件路径无效。");
  var segments = relative.Split('/');
  if (segments.Any(part => part is "" or "." or ".." || part.EndsWith('.') || part.EndsWith(' ')
   || part.Any(c => char.IsControl(c) || c is '<' or '>' or '"' or '|' or '?' or '*')
   || IsDevice(part))) throw new InvalidDataException("文件路径包含不支持的名称。");
  root = Path.GetFullPath(root);
  var target = Path.GetFullPath(Path.Combine(root, Path.Combine(segments)));
  if (!target.StartsWith(Path.TrimEndingDirectorySeparator(root) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
   throw new InvalidDataException("文件路径超出目标目录。");
  for (var path = target; path is not null && path.Length >= root.Length; path = Path.GetDirectoryName(path))
   if ((File.Exists(path) || Directory.Exists(path)) && (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
    throw new InvalidDataException("目标路径指向其他位置。");
  return target;
 }

 static bool IsDevice(string part)
 {
  var stem = part.Split('.')[0].ToUpperInvariant();
  return stem is "CON" or "PRN" or "AUX" or "NUL" || stem.Length == 4
   && (stem.StartsWith("COM") || stem.StartsWith("LPT")) && char.IsDigit(stem[3]);
 }
}
