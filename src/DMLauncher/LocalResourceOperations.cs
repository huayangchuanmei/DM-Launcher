using System.IO;
using System.Security.Cryptography;
using System.Text.Json;

namespace DMLauncher;

internal static class LocalResourceOperations
{
 internal static async Task<string> ImportAsync(string category, GameInstance instance, string source, CancellationToken token, string? world = null)
 {
  using var input = File.OpenRead(source);
  var hash = Convert.ToHexString(await SHA512.HashDataAsync(input, token).ConfigureAwait(false));
  var file = new CommunityVersionFile(Path.GetFileName(source), input.Length,
   new Uri("https://cdn.modrinth.com/data/local/versions/local/" + Uri.EscapeDataString(Path.GetFileName(source))), true, hash);
  var loader = category switch { "Mod" => instance.Loader.ToLowerInvariant(), "光影包" => "iris", "数据包" => "datapack", _ => "minecraft" };
  var version = new CommunityVersion("本地文件", "local", [instance.Version], [loader], [file], 0, 0, 0);
  return await CommunityResourceInstall.InstallAsync(category, version, file, instance, source, token, world).ConfigureAwait(false);
 }

 internal static void ToggleMod(GameInstance instance, LocalModFile mod, bool enabled)
 {
  var root = InstancePaths.Inside(InstancePaths.Game(instance), "mods");
  var source = InstancePaths.Inside(root, mod.FileName);
  if (!File.Exists(source) || mod.Enabled == enabled) return;
  var target = enabled ? source[..^".disabled".Length] : source + ".disabled";
  if (File.Exists(target)) throw new InvalidDataException("已存在同名模组，原文件已保留。");
  File.Move(source, target);
 }

 internal static string[] EnabledResourcePacks(GameInstance instance)
 {
  var path = Path.Combine(InstancePaths.Game(instance), "options.txt");
  if (!File.Exists(path)) return [];
  var value = File.ReadLines(path).FirstOrDefault(line => line.StartsWith("resourcePacks:", StringComparison.Ordinal));
  return value is null ? [] : JsonSerializer.Deserialize<string[]>(value["resourcePacks:".Length..]) ?? [];
 }

 internal static void SaveResourcePacks(GameInstance instance, IEnumerable<string> names)
 {
  var directory = InstancePaths.Inside(InstancePaths.Game(instance), "resourcepacks");
  var chosen = names.ToArray();
  foreach (var name in chosen)
  {
   var path = InstancePaths.Inside(directory, name);
   if (!File.Exists(path) && !Directory.Exists(path)) throw new InvalidDataException("资源包已移除：" + name);
  }
  SaveOption(InstancePaths.Game(instance), "options.txt", "resourcePacks", JsonSerializer.Serialize(new[] { "vanilla" }.Concat(chosen.Select(name => "file/" + name))));
 }

 internal static bool HasShaderSupport(GameInstance instance) => LocalModCatalog.Read(InstancePaths.Game(instance))
  .Any(mod => mod.Enabled && (mod.FileName.Contains("iris", StringComparison.OrdinalIgnoreCase) || mod.FileName.Contains("oculus", StringComparison.OrdinalIgnoreCase)))
  || instance.Loader == "OptiFine" || instance.VersionId.Contains("OptiFine", StringComparison.OrdinalIgnoreCase);

 internal static void SelectShader(GameInstance instance, string? name)
 {
  if (name is not null && !HasShaderSupport(instance)) throw new InvalidDataException("请先安装适合此版本的 Iris、Oculus 或 OptiFine 支持组件。");
  if (name is not null && !File.Exists(InstancePaths.Inside(InstancePaths.Game(instance), "shaderpacks/" + name)) && !Directory.Exists(InstancePaths.Inside(InstancePaths.Game(instance), "shaderpacks/" + name))) throw new InvalidDataException("光影文件不存在。");
  SaveOption(InstancePaths.Game(instance), "optionsshaders.txt", "shaderPack", name ?? "", '=');
  SaveOption(InstancePaths.Game(instance), "config/iris.properties", "shaderPack", name ?? "", '=');
  SaveOption(InstancePaths.Game(instance), "config/oculus.properties", "shaderPack", name ?? "", '=');
  SaveOption(InstancePaths.Game(instance), "config/oculus.properties", "enableShaders", name is null ? "false" : "true", '=');
  SaveOption(InstancePaths.Game(instance), "config/iris.properties", "enableShaders", name is null ? "false" : "true", '=');
 }

 static void SaveOption(string root, string file, string key, string value, char separator = ':')
 {
  var path = InstancePaths.Inside(root, file); Directory.CreateDirectory(Path.GetDirectoryName(path)!);
  var lines = File.Exists(path) ? File.ReadAllLines(path).ToList() : [];
  var prefix = key + separator;
  lines.RemoveAll(line => line.StartsWith(prefix, StringComparison.Ordinal)); lines.Add(prefix + value);
  if (File.Exists(path)) File.Copy(path, path + ".dm-backup", true);
  var pending = path + ".tmp"; File.WriteAllLines(pending, lines); File.Move(pending, path, true);
 }
}
