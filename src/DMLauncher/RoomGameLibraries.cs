using System.IO;
using System.IO.Compression;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace DMLauncher;

internal sealed record RoomGameLibrary(string Path, string Hash, long Size, Uri Address);

internal static partial class RoomGameClient
{
 internal static async Task<int> PrepareLibrariesAsync(string data, string version, IProgress<string>? progress, CancellationToken token)
 {
  var game = await PrepareAsync(data, version, progress, token).ConfigureAwait(false);
  var libraries = ReadWindowsLibraries(await File.ReadAllBytesAsync(game.Metadata, token).ConfigureAwait(false));
  var root = Path.Combine(Path.GetFullPath(data), "room-game", "libraries");
  EnsureDirectory(root);
  progress?.Report($"正在准备 {libraries.Count} 个 Windows 运行库…");
  using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
  deadline.CancelAfter(TimeSpan.FromMinutes(12));
  var completed = 0;
  try
  {
   await Parallel.ForEachAsync(libraries, new ParallelOptions { MaxDegreeOfParallelism = 8, CancellationToken = deadline.Token },
    async (library, work) =>
    {
     var path = LibraryPath(root, library.Path, createDirectories: true)!;
     if (!await VerifyCachedFileAsync(path, library.Size, library.Hash, work).ConfigureAwait(false))
      await DownloadAsync(library.Address, path, library.Size, library.Hash, work).ConfigureAwait(false);
     var count = Interlocked.Increment(ref completed);
     if (count % 10 == 0 || count == libraries.Count) progress?.Report($"已校验运行库 {count} / {libraries.Count}。");
    }).ConfigureAwait(false);
   return libraries.Count;
  }
  catch (OperationCanceledException) when (!token.IsCancellationRequested)
  { throw new TimeoutException("运行库准备超时，已校验文件可继续复用。"); }
 }

 static string? LibraryPath(string root, string relative, bool createDirectories)
 {
  var pieces = relative.Split('/');
  var directory = root;
  foreach (var part in pieces[..^1])
  {
   directory = Path.Combine(directory, part);
   if (createDirectories) EnsureDirectory(directory);
   else if (!OrdinaryDirectory(directory)) return null;
  }
  return Path.Combine(directory, pieces[^1]);
 }

 internal static IReadOnlyList<RoomGameLibrary> ReadWindowsLibraries(byte[] metadata, string? architecture = null) =>
  ReadWindowsLibraries(metadata, architecture, null);

 static IReadOnlyList<RoomGameLibrary> ReadWindowsLibraries(byte[] metadata, string? architecture,
  Dictionary<RoomGameLibrary, string[]>? nativeArchives)
 {
  using var document = JsonDocument.Parse(metadata);
  var entries = Property(document.RootElement, "libraries");
  if (entries.ValueKind != JsonValueKind.Array) throw new InvalidDataException("此版本未提供可读取的官方运行库清单。");
  var libraries = new Dictionary<string, RoomGameLibrary>(StringComparer.OrdinalIgnoreCase);
  foreach (var library in entries.EnumerateArray())
  {
   var rules = Property(library, "rules");
   if (architecture is null
    ? !new[] { "x86", "amd64", "aarch64" }.Any(arch => AllowedOnWindows(rules, arch))
    : !AllowedOnWindows(rules, architecture)) continue;
   var downloads = Property(library, "downloads");
   Add(Property(downloads, "artifact"));
   if (Text(Property(library, "natives"), "windows") is { } native)
   {
    var classifiers = Property(downloads, "classifiers");
    if (native.Contains("${arch}", StringComparison.Ordinal))
    {
     if (architecture is null or "x86") AddNative(native.Replace("${arch}", "32", StringComparison.Ordinal));
     if (architecture is null or "amd64") AddNative(native.Replace("${arch}", "64", StringComparison.Ordinal));
    }
    else AddNative(native);

    void AddNative(string classifier)
    {
     var item = Add(Property(classifiers, classifier));
     if (nativeArchives is null || item is null) return;
     var exclude = Property(Property(library, "extract"), "exclude");
     var exclusions = exclude.ValueKind == JsonValueKind.Array
      ? exclude.EnumerateArray().Select(value => value.GetString() ?? "").Where(value => value.Length > 0).ToArray()
      : [];
     nativeArchives.TryAdd(item, exclusions);
    }
   }
  }
  return libraries.Values.ToArray();

  RoomGameLibrary? Add(JsonElement record)
  {
   if (record.ValueKind == JsonValueKind.Undefined) return null;
   var path = Text(record, "path");
   var size = Property(record, "size");
   if (path is null || path.Length > 300 || !path.EndsWith(".jar", StringComparison.OrdinalIgnoreCase)
    || path.Split('/').Any(part => part.Length == 0 || part.EndsWith('.') || !part.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '-' or '_' or '+'))
    || size.ValueKind != JsonValueKind.Number || !size.TryGetInt64(out var bytes) || bytes is <= 0 or > MaxClient)
    throw new InvalidDataException("官方运行库记录无效。");
   var item = new RoomGameLibrary(path, RequireHash(record), bytes, RequireUrl(record, "libraries.minecraft.net", "/"));
   if (!string.Equals(Uri.UnescapeDataString(item.Address.AbsolutePath), "/" + path, StringComparison.Ordinal))
    throw new InvalidDataException("官方运行库地址和文件路径不一致。");
   if (libraries.TryGetValue(path, out var existing) && existing != item)
    throw new InvalidDataException("官方运行库路径存在冲突。");
   libraries.TryAdd(path, item);
   return item;
  }
 }

 internal static async Task<string?> PrepareWindowsNativesAsync(string data, PreparedRoomGameClient game, string architecture, CancellationToken token)
 {
  token.ThrowIfCancellationRequested();
  if (architecture is not ("x86" or "amd64" or "aarch64")) throw new ArgumentException("不支持的 Java 架构。", nameof(architecture));
  var archives = new Dictionary<RoomGameLibrary, string[]>();
  ReadWindowsLibraries(await File.ReadAllBytesAsync(game.Metadata, token).ConfigureAwait(false), architecture, archives);
  // Modern LWJGL loads its native artifacts directly from the classpath.
  if (archives.Count == 0) return null;
  var root = Path.Combine(Path.GetFullPath(data), "room-game");
  var libraries = Path.Combine(root, "libraries");
  if (!OrdinaryDirectory(root) || !OrdinaryDirectory(libraries)) throw new InvalidDataException("请先准备 Windows 运行库。");
  var natives = Path.Combine(root, "natives");
  EnsureDirectory(natives);
  var target = Path.Combine(natives, Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(target);
  try
  {
   foreach (var (archive, exclusions) in archives)
   {
    var path = LibraryPath(libraries, archive.Path, createDirectories: false);
    if (path is null || !await VerifyCachedFileAsync(path, archive.Size, archive.Hash, token).ConfigureAwait(false))
     throw new InvalidDataException("Windows 原生运行库缺失或损坏，请重新准备运行库。");
    await ExtractNativeArchiveAsync(path, target, exclusions, token).ConfigureAwait(false);
   }
   return target;
  }
  catch
  {
   try { Directory.Delete(target, recursive: true); }
   catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
   throw;
  }
 }

 internal static async Task ExtractNativeArchiveAsync(string archive, string target, IReadOnlyList<string> exclusions, CancellationToken token)
 {
  using var zip = ZipFile.OpenRead(archive);
  long total = 0;
  var buffer = new byte[81920];
  foreach (var entry in zip.Entries)
  {
   token.ThrowIfCancellationRequested();
   var relative = entry.FullName.Replace('\\', '/');
   if (exclusions.Any(prefix => relative.StartsWith(prefix, StringComparison.Ordinal)) ||
    !relative.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)) continue;
   if (relative.Length > 240 || relative.Split('/').Any(part => part.Length == 0 || part.EndsWith('.')
    || !part.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '-' or '_' or '+')))
    throw new InvalidDataException("Windows 原生运行库路径无效。");
   if (entry.Length > MaxClient - total) throw new InvalidDataException("Windows 原生运行库解压大小超出限制。");
   total += entry.Length;
   var path = LibraryPath(target, relative, createDirectories: true)!;
   using var input = entry.Open();
   using var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, FileOptions.Asynchronous);
   long written = 0;
   while (await input.ReadAsync(buffer, token).ConfigureAwait(false) is var count && count != 0)
   {
    written += count;
    if (written > entry.Length) throw new InvalidDataException("Windows 原生运行库解压大小无效。");
    await output.WriteAsync(buffer.AsMemory(0, count), token).ConfigureAwait(false);
   }
   if (written != entry.Length) throw new InvalidDataException("Windows 原生运行库解压不完整。");
  }
 }

 static bool AllowedOnWindows(JsonElement rules, string architecture)
 {
  if (rules.ValueKind == JsonValueKind.Undefined) return true;
  if (rules.ValueKind != JsonValueKind.Array) throw new InvalidDataException("运行库平台规则无效。");
  var allowed = false;
  foreach (var rule in rules.EnumerateArray())
  {
   var os = Property(rule, "os");
   if (Text(os, "name") is { } platform && platform != "windows") continue;
   if (Text(os, "arch") is { } arch && !Regex.IsMatch(architecture, arch, RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100))) continue;
   if (Text(os, "version") is { } version && !Regex.IsMatch(Environment.OSVersion.Version.ToString(), version,
    RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100))) continue;
   var features = Property(rule, "features");
   if (features.ValueKind == JsonValueKind.Object && features.EnumerateObject().Any(item => item.Value.ValueKind != JsonValueKind.False)) continue;
   allowed = Text(rule, "action") switch
   { "allow" => true, "disallow" => false, _ => throw new InvalidDataException("运行库平台规则无效。") };
  }
  return allowed;
 }
}
