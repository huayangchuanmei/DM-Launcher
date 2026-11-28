using System.IO;
using System.Net;
using System.Net.Http;
using System.Text.Json;

namespace DMLauncher;

internal static class RoomModDownload
{
 const long MaxFileSize = 128L * 1024 * 1024;
 static readonly HttpClient Client = new(new HttpClientHandler { AllowAutoRedirect = false })
 {
  Timeout = TimeSpan.FromSeconds(20),
  DefaultRequestHeaders = { UserAgent = { new("DMLauncher", "1.0") } }
 };

 internal static bool CanLookup(RoomModFile file) =>
  file.LookupHash is { Length: 128 } lookup && lookup.All(char.IsAsciiHexDigit)
  && file.Hash is { Length: 64 } hash && hash.All(char.IsAsciiHexDigit);

 internal static async Task<IReadOnlyList<string>> DownloadAsync(string data, IReadOnlyList<RoomModFile> missing,
  IProgress<string>? progress, CancellationToken token)
 {
  using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
  deadline.CancelAfter(TimeSpan.FromMinutes(4));
  var work = deadline.Token;
  var root = Path.Combine(Path.GetFullPath(data), "room-mod-cache");
  var paths = new List<string>();
  var candidates = missing.Where(CanLookup).DistinctBy(file => file.Hash, StringComparer.OrdinalIgnoreCase);
  long budget = 512L * 1024 * 1024;
  try
  {
   foreach (var mod in candidates)
   {
    work.ThrowIfCancellationRequested();
    Directory.CreateDirectory(root);
    if ((File.GetAttributes(root) & FileAttributes.ReparsePoint) != 0)
     throw new InvalidDataException("模组缓存目录无法验证。");
    var path = Path.Combine(root, mod.Hash.ToLowerInvariant() + ".jar");
    if (File.Exists(path) && (File.GetAttributes(path) & FileAttributes.ReparsePoint) == 0
     && await HasExpectedContent(path, mod, work).ConfigureAwait(false))
    {
     paths.Add(path);
     continue;
    }
    progress?.Report($"正在从 Modrinth 查找 {mod.Name}…");
    var package = await LookupAsync(mod.LookupHash!.ToLowerInvariant(), work).ConfigureAwait(false);
    await Task.Delay(TimeSpan.FromMilliseconds(250), work).ConfigureAwait(false);
    if (package is null) continue;
    var (address, size) = package.Value;
    if (size > budget) break;
    budget -= size;
    progress?.Report($"正在下载并校验 {mod.Name}…");
    var temporary = Path.Combine(root, $".pending-{Guid.NewGuid():N}");
    try
    {
     using (var response = await Client.GetAsync(address, HttpCompletionOption.ResponseHeadersRead, work).ConfigureAwait(false))
     {
      response.EnsureSuccessStatusCode();
      using var source = await response.Content.ReadAsStreamAsync(work).ConfigureAwait(false);
      using var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, FileOptions.Asynchronous);
      var buffer = new byte[81920];
      int count;
      while ((count = await source.ReadAsync(buffer.AsMemory(), work).ConfigureAwait(false)) > 0)
      {
       size -= count;
       if (size < 0) throw new InvalidDataException("模组下载大小超过记录。");
       await output.WriteAsync(buffer.AsMemory(0, count), work).ConfigureAwait(false);
      }
     }
     if (size != 0 || !await HasExpectedContent(temporary, mod, work).ConfigureAwait(false))
      throw new InvalidDataException("下载的模组与房间指纹不一致。");
     work.ThrowIfCancellationRequested();
     File.Move(temporary, path, overwrite: true);
     paths.Add(path);
    }
    finally { File.Delete(temporary); }
   }
   return paths;
  }
  catch (OperationCanceledException) when (!token.IsCancellationRequested)
  { throw new TimeoutException("下载模组超时。"); }
 }

 static async Task<bool> HasExpectedContent(string path, RoomModFile mod, CancellationToken token) =>
  string.Equals(await RoomModManifest.HashFileAsync(path, token).ConfigureAwait(false), mod.Hash, StringComparison.OrdinalIgnoreCase);

 static async Task<(Uri Address, long Size)?> LookupAsync(string hash, CancellationToken token)
 {
  using var response = await Client.GetAsync($"https://api.modrinth.com/v2/version_file/{hash}?algorithm=sha512",
   HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false);
  if (response.StatusCode == HttpStatusCode.NotFound) return null;
  response.EnsureSuccessStatusCode();
  using var stream = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
  var buffer = new byte[2 * 1024 * 1024 + 1];
  var length = await stream.ReadAtLeastAsync(buffer, buffer.Length, false, token).ConfigureAwait(false);
  if (length == buffer.Length) throw new InvalidDataException("模组资源记录过大。");
  using var json = JsonDocument.Parse(buffer.AsMemory(0, length));
  if (Property(json.RootElement, "files") is not { ValueKind: JsonValueKind.Array } files) return null;
  foreach (var file in files.EnumerateArray())
  {
   var digest = Property(Property(file, "hashes"), "sha512");
   var size = Property(file, "size");
   var url = Property(file, "url");
   if (digest.ValueKind == JsonValueKind.String && string.Equals(digest.GetString(), hash, StringComparison.OrdinalIgnoreCase)
    && size.ValueKind == JsonValueKind.Number && size.TryGetInt64(out var bytes) && bytes is > 0 and <= MaxFileSize
    && url.ValueKind == JsonValueKind.String && Uri.TryCreate(url.GetString(), UriKind.Absolute, out var address)
    && address.Scheme == "https" && address.Host == "cdn.modrinth.com" && address.IsDefaultPort && address.UserInfo.Length == 0
    && address.AbsolutePath.StartsWith("/data/", StringComparison.Ordinal)
    && address.AbsolutePath.EndsWith(".jar", StringComparison.OrdinalIgnoreCase))
    return (address, bytes);
  }
  return null;
 }

 static JsonElement Property(JsonElement parent, string name) =>
  parent.ValueKind == JsonValueKind.Object && parent.TryGetProperty(name, out var value) ? value : default;
}
