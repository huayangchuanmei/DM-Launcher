using System.IO;
using System.IO.Compression;
using System.Text.Json;

namespace DMLauncher;

internal sealed record ModpackFile(string Path, long Size, string Hash, IReadOnlyList<Uri> Downloads);
internal sealed record ModpackManifest(string Name, string Minecraft, string Loader, string? LoaderVersion, IReadOnlyList<ModpackFile> Files)
{
 internal static bool DownloadHost(Uri uri) => uri.Scheme == "https" && uri.IsDefaultPort && uri.UserInfo.Length == 0
  && uri.Host is "cdn.modrinth.com" or "github.com" or "raw.githubusercontent.com" or "objects.githubusercontent.com"
   or "release-assets.githubusercontent.com" or "mediafilez.forgecdn.net" or "edge.forgecdn.net";

 internal static string FilePath(string root, string name)
 {
  var first = name.Split('/')[0].ToLowerInvariant();
  if (first is "versions" or "libraries" or "runtime" or "assets" || first.StartsWith(".dm-", StringComparison.OrdinalIgnoreCase))
   throw new InvalidDataException("整合包不能覆盖启动器或游戏核心文件。");
  return InstancePaths.Inside(root, name);
 }

 internal static ModpackManifest Read(string path)
 {
  try { return ReadCore(path); }
  catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException or FormatException or ArgumentException)
  { throw new InvalidDataException("整合包清单缺失必要字段或格式错误。", ex); }
 }

 static ModpackManifest ReadCore(string path)
 {
  using var archive = ZipFile.OpenRead(path);
  if (archive.Entries.Count > 20000) throw new InvalidDataException("整合包文件数量超过限制。");
  var indices = archive.Entries.Where(entry => entry.FullName == "modrinth.index.json").ToArray();
  if (indices.Length != 1 || indices[0].Length > 4 * 1024 * 1024)
   throw new InvalidDataException("需要含有 modrinth.index.json 的有效 MRPACK 整合包；CurseForge ZIP 需转换或通过原平台安装。");
  using var input = indices[0].Open();
  using var json = JsonDocument.Parse(input);
  var root = json.RootElement;
  if (!root.TryGetProperty("formatVersion", out var format) || format.GetInt32() != 1 || root.GetProperty("game").GetString() != "minecraft")
   throw new InvalidDataException("不支持此整合包格式。");
  var name = root.GetProperty("name").GetString();
  if (string.IsNullOrWhiteSpace(name) || name.Length > 100) throw new InvalidDataException("整合包名称无效。");
  var dependencies = root.GetProperty("dependencies");
  var minecraft = dependencies.GetProperty("minecraft").GetString()!;
  if (!RoomGameClient.CanPrepare(minecraft)) throw new InvalidDataException("整合包游戏版本无效。");
  var loaders = dependencies.EnumerateObject().Where(item => item.Name != "minecraft").ToArray();
  if (loaders.Length > 1) throw new InvalidDataException("整合包声明了多个加载器。");
  var loader = loaders.Length == 0 ? "Vanilla" : loaders[0].Name switch
   { "fabric-loader" => "Fabric", "forge" => "Forge", "neoforge" => "NeoForge", _ => throw new InvalidDataException("整合包加载器暂不支持：" + loaders[0].Name) };
  var loaderVersion = loaders.Length == 0 ? null : loaders[0].Value.GetString();
  if (loaderVersion is not null && !RoomGameClient.CanPrepare(loaderVersion)) throw new InvalidDataException("整合包加载器版本无效。");
  var files = new List<ModpackFile>(); var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase); long total = 0;
  foreach (var item in root.GetProperty("files").EnumerateArray())
  {
   var relative = item.GetProperty("path").GetString()!;
   _ = FilePath(System.IO.Path.GetTempPath(), relative);
   if (!paths.Add(relative)) throw new InvalidDataException("整合包含有重复文件路径。");
   if (item.TryGetProperty("env", out var env) && env.TryGetProperty("client", out var client) && client.GetString() == "unsupported") continue;
   var hash = item.GetProperty("hashes").GetProperty("sha512").GetString();
   var size = item.GetProperty("fileSize").GetInt64();
   if (hash is not { Length: 128 } || !hash.All(char.IsAsciiHexDigit) || size is <= 0 or > 1024L * 1024 * 1024)
    throw new InvalidDataException("整合包文件缺少有效大小或校验值。");
   var urls = item.GetProperty("downloads").EnumerateArray().Select(value => new Uri(value.GetString()!, UriKind.Absolute)).Where(DownloadHost).Take(5).ToArray();
   if (urls.Length == 0) throw new InvalidDataException("整合包文件没有支持的下载来源：" + relative);
   total += size;
   if (total > 8L * 1024 * 1024 * 1024 || files.Count >= 4096) throw new InvalidDataException("整合包下载规模超过限制。");
   files.Add(new(relative, size, hash, urls));
  }
  return new(name, minecraft, loader, loaderVersion, files);
 }
}
