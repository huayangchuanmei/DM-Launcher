using System.IO;

namespace DMLauncher;

internal static class InstancePaths
{
 internal static string Game(GameInstance instance)
 {
  var policy=instance.SettingsDirectory is {} data?LauncherSettings.Isolation(data,instance.Id):(Default:(string?)null,Override:"Inherit");
  return PreviewGame(instance,policy.Default,policy.Override);
 }
 internal static string PreviewGame(GameInstance instance,string? global,string local)
 {
  var root = Path.GetFullPath(instance.GameDirectory);
  var isolated = Inside(root, "versions/" + instance.VersionId);
  // Network instances already have an individually owned root; do not nest isolation twice.
  if(instance.SettingsDirectory is {} data && root.StartsWith(Path.GetFullPath(Path.Combine(data,"network-instances"))+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))return root;
  var selected=local=="Inherit"?global:local;
  if(selected is not null)
  {
   if(selected=="All")return isolated;if(selected=="Off")return root;
   bool modded=instance.Loader is "Fabric" or "Forge" or "NeoForge" or "Quilt" or "LiteLoader";
   bool snapshot=false;var pending=instance.VersionId;var visited=new HashSet<string>();
   try
   {
   while(visited.Add(pending)&&visited.Count<=8)
   {
    var descriptor=Inside(root,"versions/"+pending+"/"+pending+".json");if(!File.Exists(descriptor))break;if(new FileInfo(descriptor).Length>4*1024*1024)throw new InvalidDataException("版本描述文件过大。");
    using var json=System.Text.Json.JsonDocument.Parse(File.ReadAllText(descriptor));var value=json.RootElement;
    var raw=value.GetRawText();modded|=raw.Contains("net.fabricmc:fabric-loader:")||raw.Contains("net.minecraftforge:forge:")||raw.Contains("net.neoforged:")||raw.Contains("net.neoforged.fancymodloader:")||raw.Contains("org.quiltmc:quilt-loader:")||raw.Contains("com.mumfrey:liteloader:");
    if(value.TryGetProperty("type",out var type)&&type.ValueKind==System.Text.Json.JsonValueKind.String)snapshot|=type.GetString() is "snapshot" or "old_alpha" or "old_beta";
    if(!value.TryGetProperty("inheritsFrom",out var parent)||parent.ValueKind!=System.Text.Json.JsonValueKind.String)break;pending=parent.GetString()!;
   }
   }
   catch(Exception ex)when(ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException){return PreviewGame(instance,null,"Inherit");}
   snapshot|=instance.Version.Contains("snapshot",StringComparison.OrdinalIgnoreCase)||instance.Version.Contains("-pre",StringComparison.OrdinalIgnoreCase)||instance.Version.Contains("-rc",StringComparison.OrdinalIgnoreCase)||System.Text.RegularExpressions.Regex.IsMatch(instance.Version,@"^\d{2}w\d{2}[a-z]",System.Text.RegularExpressions.RegexOptions.CultureInvariant);
   var isolate=selected switch{"All"=>true,"Off"=>false,"Modded"=>modded,"NonRelease"=>snapshot,"ModdedOrNonRelease"=>modded||snapshot,_=>throw new InvalidDataException("版本隔离选项无效。")};
   return isolate?isolated:root;
  }
  // Imported PCL instances can be isolated before mods/options have ever been created.
  var setup=Inside(isolated,"PCL/Setup.ini");
  if(File.Exists(setup)&&new FileInfo(setup).Length<=1024*1024)
  {
   var setting=File.ReadLines(setup).LastOrDefault(line=>line.StartsWith("VersionArgumentIndieV2:",StringComparison.OrdinalIgnoreCase));
   if(setting is not null && bool.TryParse(setting[(setting.IndexOf(':')+1)..].Trim(),out var isolate))return isolate?isolated:root;
  }
  return Directory.Exists(isolated) && (File.Exists(Path.Combine(isolated, "options.txt"))
   || File.Exists(Path.Combine(isolated, ".dm-isolated")) || Directory.Exists(Path.Combine(isolated, "mods"))) ? isolated : instance.SettingsDirectory is not null && !new[]{"mods","saves","resourcepacks","shaderpacks","config","defaultconfigs","screenshots","automodpack"}.Any(name=>Directory.Exists(Path.Combine(root,name))) && !new[]{"options.txt","servers.dat","optionsshaders.txt","usercache.json"}.Any(name=>File.Exists(Path.Combine(root,name))) ? isolated : root;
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
