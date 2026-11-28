using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace DMLauncher;

internal sealed record PreparedFabricLoader(string Profile, int LibraryCount);
internal sealed record RoomFabricCheck(int Valid, int Total, int MissingChecksums);

internal static partial class RoomGameClient
{
 sealed record FabricLibrary(string Path, string? Hash, long? Size);

 internal static async Task<PreparedFabricLoader> PrepareFabricAsync(string data, string gameVersion, string loaderVersion,
  IProgress<string>? progress, CancellationToken token)
 {
  token.ThrowIfCancellationRequested();
  if (!CanPrepare(gameVersion) || !CanPrepare(loaderVersion)) throw new InvalidDataException("Fabric 版本标识无效。");
  var cached = await CheckCachedFabricAsync(data, gameVersion, loaderVersion, token).ConfigureAwait(false);
  if (cached is { MissingChecksums: 0 } && cached.Valid == cached.Total && cached.Total > 0)
  {
   progress?.Report("已复用本机 Fabric 加载器和运行库。");
   return new(Path.Combine(Path.GetFullPath(data), "room-game", "fabric", $"game-{gameVersion}-loader-{loaderVersion}", "profile.json"), cached.Total);
  }
  using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
  deadline.CancelAfter(TimeSpan.FromMinutes(6));
  var work = deadline.Token;
  try
  {
   progress?.Report("正在获取 Fabric 官方配置…");
   var endpoint = new Uri($"https://meta.fabricmc.net/v2/versions/loader/{Uri.EscapeDataString(gameVersion)}/{Uri.EscapeDataString(loaderVersion)}/profile/json");
   var bytes = await ReadMetadataAsync(endpoint, work).ConfigureAwait(false);
   using var document = JsonDocument.Parse(bytes);
   var entries = ReadFabricLibraries(document.RootElement, gameVersion, loaderVersion);
   JsonNode? cacheProfile = null;

   var root = Path.Combine(Path.GetFullPath(data), "room-game");
   EnsureDirectory(root);
   var libraries = Path.Combine(root, "libraries");
   EnsureDirectory(libraries);
   var count = 0;
   var hashes = new string[entries.Count];
   await Parallel.ForEachAsync(Enumerable.Range(0, entries.Count),
    new ParallelOptions { MaxDegreeOfParallelism = 4, CancellationToken = work }, async (index, entryToken) =>
   {
    var entry = entries[index];
    var address = new Uri("https://maven.fabricmc.net/" + entry.Path);
    var hash = entry.Hash;
    if (hash is null)
    {
     var checksumBytes = await ReadMetadataAsync(new Uri(address.AbsoluteUri + ".sha1"), entryToken).ConfigureAwait(false);
     hash = Encoding.ASCII.GetString(checksumBytes).Trim();
     if (!IsSha1(hash)) throw new InvalidDataException("Fabric 官方校验值无效。");
    }
    hashes[index] = hash;
    var path = LibraryPath(libraries, entry.Path, createDirectories: true)!;
    if (!await VerifyCachedFileAsync(path, entry.Size, hash, entryToken).ConfigureAwait(false))
     await DownloadAsync(address, path, entry.Size, hash, entryToken).ConfigureAwait(false);
    var completed = Interlocked.Increment(ref count);
    progress?.Report($"已校验 Fabric 运行库 {completed} / {entries.Count}。");
   }).ConfigureAwait(false);
   for (var index = 0; index < entries.Count; index++)
   {
    if (entries[index].Hash is not null) continue;
    cacheProfile ??= JsonNode.Parse(bytes)!;
    cacheProfile["libraries"]![index]!["sha1"] = hashes[index];
   }
   var configs = Path.Combine(root, "fabric");
   EnsureDirectory(configs);
   var folder = FabricFolder(configs, gameVersion, loaderVersion);
   EnsureDirectory(folder);
   var pathToProfile = Path.Combine(folder, "profile.json");
   await PublishMetadataAsync(pathToProfile, cacheProfile is null ? bytes : JsonSerializer.SerializeToUtf8Bytes(cacheProfile), work).ConfigureAwait(false);
   return new(pathToProfile, count);
  }
  catch (OperationCanceledException) when (!token.IsCancellationRequested)
  { throw new TimeoutException("Fabric 加载器准备超时。"); }
 }

 internal static async Task<RoomFabricCheck?> CheckCachedFabricAsync(string data, string gameVersion, string loaderVersion, CancellationToken token)
 {
  token.ThrowIfCancellationRequested();
  if (!CanPrepare(gameVersion) || !CanPrepare(loaderVersion)) throw new InvalidDataException("Fabric 版本标识无效。");
  var root = Path.Combine(Path.GetFullPath(data), "room-game");
  var configs = Path.Combine(root, "fabric");
  var folder = FabricFolder(configs, gameVersion, loaderVersion);
  var profile = Path.Combine(folder, "profile.json");
  if (!OrdinaryDirectory(root) || !OrdinaryDirectory(configs) || !OrdinaryDirectory(folder)
   || !OrdinaryFile(profile) || new FileInfo(profile).Length > MaxMetadata) return null;
  IReadOnlyList<FabricLibrary> entries;
  try
  {
   using var document = JsonDocument.Parse(await File.ReadAllBytesAsync(profile, token).ConfigureAwait(false));
   entries = ReadFabricLibraries(document.RootElement, gameVersion, loaderVersion);
  }
  catch (Exception ex) when (ex is InvalidDataException or JsonException) { return null; }
  var libraries = Path.Combine(root, "libraries");
  var missingChecksums = entries.Count(entry => entry.Hash is null);
  if (!OrdinaryDirectory(libraries)) return new(0, entries.Count, missingChecksums);
  var valid = 0;
  foreach (var entry in entries)
  {
   token.ThrowIfCancellationRequested();
   if (entry.Hash is null) continue;
   var path = LibraryPath(libraries, entry.Path, createDirectories: false);
   if (path is not null && await VerifyCachedFileAsync(path, entry.Size, entry.Hash, token).ConfigureAwait(false)) valid++;
  }
  return new(valid, entries.Count, missingChecksums);
 }

 static string FabricFolder(string configs, string gameVersion, string loaderVersion) =>
  Path.Combine(configs, $"game-{gameVersion}-loader-{loaderVersion}");

 static IReadOnlyList<FabricLibrary> ReadFabricLibraries(JsonElement profile, string gameVersion, string loaderVersion)
 {
  var entries = Property(profile, "libraries");
  if (Text(profile, "inheritsFrom") != gameVersion
   || Text(profile, "mainClass") is not ("net.fabricmc.loader.impl.launch.knot.KnotClient" or "net.fabricmc.loader.launch.knot.KnotClient")
   || entries.ValueKind != JsonValueKind.Array || entries.GetArrayLength() is <= 0 or > 64
   || !entries.EnumerateArray().Any(entry => Text(entry, "name") == $"net.fabricmc:fabric-loader:{loaderVersion}"))
   throw new InvalidDataException("Fabric 配置与房间版本不一致。");
  var libraries = new List<FabricLibrary>();
  foreach (var entry in entries.EnumerateArray())
  {
   var coordinate = Text(entry, "name")?.Split(':');
   if (coordinate is not { Length: 3 } || !coordinate[0].Split('.').All(SafeMavenPart)
    || !SafeMavenPart(coordinate[1]) || !SafeMavenPart(coordinate[2])
    || Text(entry, "url") is not ("https://maven.fabricmc.net/" or "https://maven.fabricmc.net"))
    throw new InvalidDataException("Fabric 配置包含无法校验的运行库来源。");
   var relative = $"{coordinate[0].Replace('.', '/')}/{coordinate[1]}/{coordinate[2]}/{coordinate[1]}-{coordinate[2]}.jar";
   var sizeValue = Property(entry, "size");
   var size = sizeValue.ValueKind == JsonValueKind.Number && sizeValue.TryGetInt64(out var recorded) ? recorded : (long?)null;
   if (size is <= 0 or > MaxClient) throw new InvalidDataException("Fabric 运行库大小无效。");
   var hash = Text(entry, "sha1");
   libraries.Add(new(relative, IsSha1(hash) ? hash : null, size));
  }
  return libraries;
 }

 static bool IsSha1(string? value) => value is { Length: 40 } && value.All(char.IsAsciiHexDigit);
 static bool SafeMavenPart(string value) => value is { Length: > 0 and <= 100 }
  && !value.EndsWith('.') && value.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.' or '+');
}
