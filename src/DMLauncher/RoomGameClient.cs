using System.IO;
using System.Globalization;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;

namespace DMLauncher;

internal sealed record PreparedRoomGameClient(string Metadata, string Client);
internal sealed record RoomLaunchFiles(bool ClientValid, int ValidLibraries, int TotalLibraries, int? JavaMajor, RoomAssetCheck? Assets);
internal sealed record OfficialGameVersion(string Id, string Category, DateTimeOffset? Released)
{
 public string Label => Released is { } date ? $"{Id}    ·    {Category}    ·    {date.ToLocalTime():yyyy/MM/dd HH:mm}" : $"{Id}    ·    {Category}";
}
internal sealed record OfficialGameCatalog(string? LatestRelease, string? LatestSnapshot, IReadOnlyList<OfficialGameVersion> Versions);

internal static partial class RoomGameClient
{
 const string ManifestUrl = "https://piston-meta.mojang.com/mc/game/version_manifest_v2.json";
 const int MaxMetadata = 4 * 1024 * 1024;
 const long MaxClient = 256L * 1024 * 1024;
 static readonly HttpClient Http = new(new GameDownloadHandler()) { Timeout = TimeSpan.FromSeconds(25) };

 internal static bool CanPrepare(string? version) => version is { Length: > 0 and <= 80 }
  && version.Trim() == version && !version.EndsWith('.') && version.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '-' or '_' or '+' or ' ');

 static readonly HashSet<string> AprilVersions = new(StringComparer.Ordinal)
 { "15w14a", "1.RV-Pre1", "3D Shareware v1.34", "20w14infinite", "22w13oneblockatatime", "23w13a_or_b", "24w14potato", "25w14craftmine", "26w14a" };

 internal static async Task<OfficialGameCatalog> LoadCatalogAsync(CancellationToken token)
 {
  using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
  deadline.CancelAfter(TimeSpan.FromSeconds(30));
  var bytes = await ReadMetadataAsync(new Uri(ManifestUrl), deadline.Token).ConfigureAwait(false);
  using var document = JsonDocument.Parse(bytes);
  var latest = Property(document.RootElement, "latest");
  var entries = Property(document.RootElement, "versions");
  if (entries.ValueKind != JsonValueKind.Array) throw new InvalidDataException("Minecraft 官方版本列表无效。");
  var versions = new List<OfficialGameVersion>();
  foreach (var entry in entries.EnumerateArray())
  {
   var id = Text(entry, "id");
   if (id is null || !CanPrepare(id)) continue;
   var category = AprilVersions.Contains(id) ? "愚人节版" : Text(entry, "type") switch
   { "release" => "正式版", "snapshot" => "预览版", "old_beta" or "old_alpha" => "远古版", _ => null };
   if (category is null) continue;
   var published = DateTimeOffset.TryParse(Text(entry, "releaseTime"), CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
    ? date : (DateTimeOffset?)null;
   versions.Add(new(id, category, published));
  }
  return new(Text(latest, "release"), Text(latest, "snapshot"), versions);
 }

 internal static async Task<PreparedRoomGameClient> PrepareAsync(
  string data, string version, IProgress<string>? progress, CancellationToken token)
 {
  token.ThrowIfCancellationRequested();
  if (!CanPrepare(version)) throw new InvalidDataException("游戏版本标识无效。");
  using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
  deadline.CancelAfter(TimeSpan.FromMinutes(5));
  var work = deadline.Token;
  try
  {
   progress?.Report("正在查询 Minecraft 官方版本…");
   var manifest = await ReadMetadataAsync(new Uri(ManifestUrl), work).ConfigureAwait(false);
   using var listing = JsonDocument.Parse(manifest);
   var versions = Property(listing.RootElement, "versions");
   if (versions.ValueKind != JsonValueKind.Array) throw new InvalidDataException("Minecraft 官方版本列表无效。");
   var entry = versions.EnumerateArray().FirstOrDefault(item => Text(item, "id") == version);
   var metadataHash = RequireHash(entry);
   var metadataUrl = RequireUrl(entry, "piston-meta.mojang.com", "/v1/packages/");

   var root = Path.Combine(Path.GetFullPath(data), "room-game");
   var folder = Path.Combine(root, $"version-{version}-{metadataHash.ToLowerInvariant()}");
   EnsureDirectory(root);
   EnsureDirectory(folder);
   var metadata = Path.Combine(folder, "version.json");
   var client = Path.Combine(folder, "client.jar");
   byte[] json;
   if (OrdinaryFile(metadata) && new FileInfo(metadata).Length <= MaxMetadata)
    json = await File.ReadAllBytesAsync(metadata, work).ConfigureAwait(false);
   else json = [];
   var metadataReady = Matches(Convert.ToHexString(SHA1.HashData(json)), metadataHash);
   if (!metadataReady) json = await ReadMetadataAsync(metadataUrl, work).ConfigureAwait(false);
   if (!Matches(Convert.ToHexString(SHA1.HashData(json)), metadataHash))
    throw new InvalidDataException("官方版本描述校验失败。");

   using var descriptor = JsonDocument.Parse(json);
   if (Text(descriptor.RootElement, "id") != version) throw new InvalidDataException("官方版本描述与房间版本不一致。");
   var download = Property(Property(descriptor.RootElement, "downloads"), "client");
   var hash = RequireHash(download);
   var url = RequireUrl(download, "piston-data.mojang.com", "/v1/objects/");
   var length = Property(download, "size");
   if (length.ValueKind != JsonValueKind.Number || !length.TryGetInt64(out var size) || size is <= 0 or > MaxClient)
    throw new InvalidDataException("官方客户端大小无效。");
   var jarReady = await VerifyCachedFileAsync(client, size, hash, work).ConfigureAwait(false);
   if (!jarReady)
   {
    var reused = await new GameFileReuse(data).TryRestoreClientAsync(version, client, size, hash, work).ConfigureAwait(false);
    if (reused) progress?.Report($"已复用本机 Minecraft {version} 客户端。");
    else
    {
     progress?.Report($"正在下载并校验 Minecraft {version} 客户端…");
     await DownloadAsync(url, client, size, hash, work).ConfigureAwait(false);
    }
   }
   if (!metadataReady) await PublishMetadataAsync(metadata, json, work).ConfigureAwait(false);
   return new(metadata, client);
  }
  catch (OperationCanceledException) when (!token.IsCancellationRequested)
  { throw new TimeoutException("Minecraft 客户端准备超时。"); }
 }

 internal static async Task<RoomLaunchFiles?> CheckCachedLaunchFilesAsync(string data, string version, CancellationToken token)
 {
  token.ThrowIfCancellationRequested();
  if (!CanPrepare(version)) throw new InvalidDataException("游戏版本标识无效。");
  var root = Path.Combine(Path.GetFullPath(data), "room-game");
  if (!OrdinaryDirectory(root)) return null;
  var prefix = $"version-{version}-";
  RoomLaunchFiles? incomplete = null;
  foreach (var folder in Directory.EnumerateDirectories(root, prefix + "*"))
  {
   token.ThrowIfCancellationRequested();
   var name = Path.GetFileName(folder);
   if (!name.StartsWith(prefix, StringComparison.Ordinal) || name.Length != prefix.Length + 40 || !OrdinaryDirectory(folder)) continue;
   var descriptorHash = name[prefix.Length..];
   if (!descriptorHash.All(char.IsAsciiHexDigit)) continue;
   var metadata = Path.Combine(folder, "version.json");
   if (!OrdinaryFile(metadata) || new FileInfo(metadata).Length > MaxMetadata) continue;
   var bytes = await File.ReadAllBytesAsync(metadata, token).ConfigureAwait(false);
   if (!Matches(Convert.ToHexString(SHA1.HashData(bytes)), descriptorHash)) continue;
   using var descriptor = JsonDocument.Parse(bytes);
   if (Text(descriptor.RootElement, "id") != version) continue;
   var client = Property(Property(descriptor.RootElement, "downloads"), "client");
   var length = Property(client, "size");
   if (length.ValueKind != JsonValueKind.Number || !length.TryGetInt64(out var size) || size is <= 0 or > MaxClient)
    throw new InvalidDataException("缓存的客户端大小无效。");
   var clientValid = await VerifyCachedFileAsync(Path.Combine(folder, "client.jar"), size, RequireHash(client), token).ConfigureAwait(false);
   var libraries = ReadWindowsLibraries(bytes);
   var validLibraries = 0;
   var libraryRoot = Path.Combine(root, "libraries");
   if (OrdinaryDirectory(libraryRoot))
   {
    foreach (var library in libraries)
    {
     token.ThrowIfCancellationRequested();
     var path = LibraryPath(libraryRoot, library.Path, createDirectories: false);
     if (path is not null && await VerifyCachedFileAsync(path, library.Size, library.Hash, token).ConfigureAwait(false))
      validLibraries++;
    }
   }
   var java = Property(Property(descriptor.RootElement, "javaVersion"), "majorVersion");
   var assets = await CheckCachedAssetsAsync(root, descriptor.RootElement, token).ConfigureAwait(false);
   var result = new RoomLaunchFiles(clientValid, validLibraries, libraries.Count,
    java.ValueKind == JsonValueKind.Number && java.TryGetInt32(out var major) && major > 0 ? major : null, assets);
   if (clientValid && validLibraries == libraries.Count) return result;
   if (incomplete is null || (clientValid && !incomplete.ClientValid)) incomplete = result;
  }
  return incomplete;
 }

 static async Task<byte[]> ReadMetadataAsync(Uri url, CancellationToken token)
 {
  for (var attempt = 0; ; attempt++)
  {
   try { return await ReadMetadataOnceAsync(url, token).ConfigureAwait(false); }
   catch (Exception ex) when (!token.IsCancellationRequested && ex is IOException or HttpRequestException or TaskCanceledException)
   {
    if (attempt >= 2) throw new HttpRequestException($"连接下载源失败：{url.Host}{url.AbsolutePath}。请稍后重试。", ex);
    await Task.Delay(TimeSpan.FromMilliseconds(500 * (attempt + 1)), token).ConfigureAwait(false);
   }
  }
 }

 static async Task<byte[]> ReadMetadataOnceAsync(Uri url, CancellationToken token)
 {
  using var response = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false);
  response.EnsureSuccessStatusCode();
  using var source = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
  var bytes = new byte[MaxMetadata + 1];
  var length = await source.ReadAtLeastAsync(bytes, bytes.Length, false, token).ConfigureAwait(false);
  if (length == bytes.Length) throw new InvalidDataException("官方版本数据过大。");
  return bytes.AsSpan(0, length).ToArray();
 }

 static async Task DownloadAsync(Uri url, string path, long? size, string hash, CancellationToken token)
 {
  for (var attempt = 0; ; attempt++)
  {
   try { await DownloadOnceAsync(url, path, size, hash, token).ConfigureAwait(false); return; }
   catch (Exception ex) when (!token.IsCancellationRequested && ex is IOException or HttpRequestException or TaskCanceledException)
   {
    if (attempt >= 2) throw new HttpRequestException($"下载失败：{url.Host}{url.AbsolutePath}。请稍后重试。", ex);
    await Task.Delay(TimeSpan.FromMilliseconds(500 * (attempt + 1)), token).ConfigureAwait(false);
   }
  }
 }

 static async Task DownloadOnceAsync(Uri url, string path, long? size, string hash, CancellationToken token)
 {
  var pending = TemporaryPath(path);
  try
  {
   long copied = 0;
   using (var response = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false))
   {
    response.EnsureSuccessStatusCode();
    using var source = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
    using var output = new FileStream(pending, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, FileOptions.Asynchronous);
    var buffer = new byte[81920];
    int count;
    while ((count = await source.ReadAsync(buffer.AsMemory(), token).ConfigureAwait(false)) > 0)
    {
     copied += count;
     if (copied > (size ?? MaxClient)) throw new InvalidDataException("文件大小超过下载限制。");
     await output.WriteAsync(buffer.AsMemory(0, count), token).ConfigureAwait(false);
    }
   }
   if ((size is long length ? copied != length : copied == 0)
    || !Matches(await HashFileAsync(pending, token).ConfigureAwait(false), hash))
    throw new InvalidDataException("下载不完整或文件校验失败。");
   token.ThrowIfCancellationRequested();
   File.Move(pending, path, overwrite: true);
  }
  finally { File.Delete(pending); }
 }

 static async Task PublishMetadataAsync(string path, byte[] bytes, CancellationToken token)
 {
  var pending = TemporaryPath(path);
  try
  {
   using (var file = new FileStream(pending, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, FileOptions.Asynchronous))
    await file.WriteAsync(bytes, token).ConfigureAwait(false);
   token.ThrowIfCancellationRequested();
   File.Move(pending, path, overwrite: true);
  }
  finally { File.Delete(pending); }
 }

 static string TemporaryPath(string path) => path + "." + Guid.NewGuid().ToString("N") + ".tmp";
 static async Task<string> HashFileAsync(string path, CancellationToken token)
 {
  using var file = File.OpenRead(path);
  return Convert.ToHexString(await SHA1.HashDataAsync(file, token).ConfigureAwait(false));
 }

 static bool Matches(string value, string hash) => string.Equals(value, hash, StringComparison.OrdinalIgnoreCase);
 static bool OrdinaryFile(string path) => File.Exists(path) && (File.GetAttributes(path) & FileAttributes.ReparsePoint) == 0;
 static bool OrdinaryDirectory(string path) => Directory.Exists(path) && (File.GetAttributes(path) & FileAttributes.ReparsePoint) == 0;
 static async Task<bool> VerifyCachedFileAsync(string path, long? size, string hash, CancellationToken token) =>
  OrdinaryFile(path) && (size is null || new FileInfo(path).Length == size)
  && Matches(await HashFileAsync(path, token).ConfigureAwait(false), hash);
 static void EnsureDirectory(string path)
 {
  Directory.CreateDirectory(path);
  if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
   throw new InvalidDataException("Minecraft 客户端缓存目录无法验证。");
 }

 static string RequireHash(JsonElement value) => Text(value, "sha1") is { Length: 40 } hash && hash.All(char.IsAsciiHexDigit)
  ? hash : throw new InvalidDataException("官方没有提供此版本的文件校验值。");

 static Uri RequireUrl(JsonElement value, string host, string prefix)
 {
  if (Uri.TryCreate(Text(value, "url"), UriKind.Absolute, out var url) && url.Scheme == "https"
   && url.Host == host && url.IsDefaultPort && url.UserInfo.Length == 0 && url.AbsolutePath.StartsWith(prefix, StringComparison.Ordinal))
   return url;
  throw new InvalidDataException("官方没有提供此版本的下载地址。");
 }

 static JsonElement Property(JsonElement value, string name) =>
  value.ValueKind == JsonValueKind.Object && value.TryGetProperty(name, out var property) ? property : default;
 static string? Text(JsonElement value, string name) =>
  Property(value, name) is { ValueKind: JsonValueKind.String } property ? property.GetString() : null;
}
