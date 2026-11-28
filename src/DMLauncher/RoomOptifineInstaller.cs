using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;

namespace DMLauncher;

internal sealed record OptifineChoice(string Edition, string Type, string Patch, string FileName, bool Preview);
internal static class RoomOptifineInstaller
{
 static readonly HttpClient Http = new(new SocketsHttpHandler { ConnectTimeout = TimeSpan.FromSeconds(10) }) { Timeout = TimeSpan.FromMinutes(3) };
 static readonly SemaphoreSlim Gate = new(1);
 internal static async Task<IReadOnlyList<OptifineChoice>> VersionsAsync(string game, CancellationToken token)
 {
  if (!RoomGameClient.CanPrepare(game)) throw new InvalidDataException("游戏版本无效。");
  using var response = await Http.GetAsync("https://bmclapi2.bangbang93.com/optifine/" + Uri.EscapeDataString(game), token).ConfigureAwait(false);
  response.EnsureSuccessStatusCode(); using var json = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(token).ConfigureAwait(false));
  var choices = new List<OptifineChoice>();
  foreach (var item in json.RootElement.EnumerateArray())
  {
   if (item.GetProperty("mcversion").GetString() != game) continue;
   var filename = item.GetProperty("filename").GetString()!;
   var preview = filename.StartsWith("preview_", StringComparison.Ordinal);
   var prefix = (preview ? "preview_" : "") + "OptiFine_" + game + "_";
   if (!filename.StartsWith(prefix, StringComparison.Ordinal) || !filename.EndsWith(".jar", StringComparison.Ordinal)) continue;
   var edition = filename[prefix.Length..^4]; var type = item.GetProperty("type").GetString()!; var patch = item.GetProperty("patch").GetString()!;
   if (RoomGameClient.CanPrepare(edition) && RoomGameClient.CanPrepare(type) && RoomGameClient.CanPrepare(patch)) choices.Add(new(edition, type, patch, filename, preview));
  }
  return choices.OrderBy(item => item.Preview).ToArray();
 }

 internal static async Task<string> PrepareAsync(string data, string root, string game, string edition, IProgress<string>? progress, CancellationToken token)
 {
  for (var attempt = 0; ; attempt++)
  {
   try { return await PrepareOnceAsync(data, root, game, edition, progress, token).ConfigureAwait(false); }
   catch (Exception ex) when (attempt < 2 && !token.IsCancellationRequested && ex is HttpRequestException or IOException)
   { progress?.Report($"OptiFine 连接中断，正在重试 {attempt + 1}/2…"); await Task.Delay(1000, token).ConfigureAwait(false); }
  }
 }
 static async Task<string> PrepareOnceAsync(string data, string root, string game, string edition, IProgress<string>? progress, CancellationToken token)
 {
  var selected = (await VersionsAsync(game, token).ConfigureAwait(false)).FirstOrDefault(item => item.Edition == edition)
   ?? throw new InvalidDataException("没有找到与游戏匹配的 OptiFine 版本。");
  var cache = Path.Combine(Path.GetFullPath(data), "optifine-cache"); Directory.CreateDirectory(cache);
  var source = Path.Combine(cache, selected.FileName); var hashPath = source + ".sha256";
  var cached = File.Exists(source) && File.Exists(hashPath) && await Digest(source, token).ConfigureAwait(false) == File.ReadAllText(hashPath);
  if (!cached)
  {
   progress?.Report("正在下载 OptiFine…"); var pending = source + "." + Guid.NewGuid().ToString("N") + ".tmp";
   try
   {
    var url = $"https://bmclapi2.bangbang93.com/optifine/{Uri.EscapeDataString(game)}/{Uri.EscapeDataString(selected.Type)}/{Uri.EscapeDataString(selected.Patch)}";
    using var response = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false); response.EnsureSuccessStatusCode();
    using (var input = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false))
    using (var output = File.Create(pending))
    {
     var buffer = new byte[81920]; long size = 0; int read;
     while ((read = await input.ReadAsync(buffer, token).ConfigureAwait(false)) > 0)
     {
      if ((size += read) > 64 * 1024 * 1024) throw new InvalidDataException("OptiFine 文件过大。");
      await output.WriteAsync(buffer.AsMemory(0, read), token).ConfigureAwait(false);
     }
    }
    using (var zip = ZipFile.OpenRead(pending))
     if (zip.Entries.Count == 0 || zip.Entries.Sum(entry => entry.Length) > 512L * 1024 * 1024) throw new InvalidDataException("OptiFine 文件内容无效。");
    File.Move(pending, source, true); await File.WriteAllTextAsync(hashPath, await Digest(source, token).ConfigureAwait(false), token).ConfigureAwait(false);
   }
   finally { File.Delete(pending); }
  }
  await Gate.WaitAsync(token).ConfigureAwait(false);
  var temporary = Path.Combine(cache, Guid.NewGuid().ToString("N") + ".jar");
  try
  {
   var id = game + "-OptiFine_" + edition; var directory = Path.Combine(root, "versions", id); var marker = Path.Combine(directory, ".dm-optifine-complete");
   if (!File.Exists(marker))
   {
    Directory.CreateDirectory(directory);
    File.Delete(Path.Combine(directory, id + ".json")); File.Delete(Path.Combine(directory, id + ".jar"));
    File.Copy(source, temporary); progress?.Report("正在应用 OptiFine 补丁…");
    await Task.Run(() => Optifine.Installer.OptifineInstaller.InstallFromFile(root, temporary,
     new Optifine.Installer.OptifineVersion(game, edition, null!, selected.Preview, DateTime.UtcNow)), token).ConfigureAwait(false);
    await File.WriteAllTextAsync(marker, edition, token).ConfigureAwait(false);
   }
   var libraries = Path.Combine(root, "libraries"); var shared = Path.Combine(Path.GetFullPath(data), "room-game", "libraries");
   foreach (var local in Directory.Exists(libraries) ? Directory.EnumerateFiles(libraries, "*", SearchOption.AllDirectories) : [])
   {
    token.ThrowIfCancellationRequested(); var target = Path.Combine(shared, Path.GetRelativePath(libraries, local));
    Directory.CreateDirectory(Path.GetDirectoryName(target)!); File.Copy(local, target, true);
   }
   return id;
  }
  finally { File.Delete(temporary); Gate.Release(); }
 }
 static async Task<string> Digest(string path, CancellationToken token) { using var file = File.OpenRead(path); return Convert.ToHexString(await SHA256.HashDataAsync(file, token).ConfigureAwait(false)); }
}
