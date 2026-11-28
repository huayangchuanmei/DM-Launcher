using System.IO;
using System.Security.Cryptography;
using System.Text.Json;

namespace DMLauncher;

internal sealed record RoomAssetObject(string Hash, long Size);
internal sealed record RoomAssetIndex(string Id, byte[] Bytes, IReadOnlyList<RoomAssetObject> Objects);
internal sealed record RoomAssetCheck(int Valid, int? Total);

internal static partial class RoomGameClient
{
 internal static async Task<int> PrepareAssetsAsync(string data, string version, IProgress<string>? progress, CancellationToken token)
 {
  var game = await PrepareAsync(data, version, progress, token).ConfigureAwait(false);
  progress?.Report("正在校验官方游戏资源索引…");
  var index = await LoadAssetIndexAsync(game.Metadata, token).ConfigureAwait(false);
  var root = Path.Combine(Path.GetFullPath(data), "room-game", "assets");
  EnsureDirectory(root);
  var indexes = Path.Combine(root, "indexes");
  EnsureDirectory(indexes);
  var indexPath = Path.Combine(indexes, index.Id + ".json");
  if (!await VerifyCachedFileAsync(indexPath, index.Bytes.Length, Convert.ToHexString(SHA1.HashData(index.Bytes)), token).ConfigureAwait(false))
   await PublishMetadataAsync(indexPath, index.Bytes, token).ConfigureAwait(false);
  var objects = Path.Combine(root, "objects");
  EnsureDirectory(objects);
  var total = index.Objects.Sum(asset => asset.Size);
  var completed = 0;
  progress?.Report($"正在准备 {index.Objects.Count} 个资源文件（含缓存，约 {total / (1024 * 1024d):F0} MB）…");
  using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
  deadline.CancelAfter(TimeSpan.FromMinutes(30));
  try
  {
   await Parallel.ForEachAsync(index.Objects, new ParallelOptions { MaxDegreeOfParallelism = 8, CancellationToken = deadline.Token },
    async (asset, work) =>
    {
     await PrepareAssetAsync(objects, asset, work).ConfigureAwait(false);
     var count = Interlocked.Increment(ref completed);
     if (count % 20 == 0 || count == index.Objects.Count) progress?.Report($"已校验游戏资源 {count} / {index.Objects.Count}。");
    }).ConfigureAwait(false);
   return index.Objects.Count;
  }
  catch (OperationCanceledException) when (!token.IsCancellationRequested)
  { throw new TimeoutException("游戏资源准备超时，已校验文件可继续复用。"); }
 }

 internal static async Task<RoomAssetIndex> LoadAssetIndexAsync(string metadata, CancellationToken token)
 {
  using var descriptor = JsonDocument.Parse(await File.ReadAllBytesAsync(metadata, token).ConfigureAwait(false));
  var index = Property(descriptor.RootElement, "assetIndex");
  var id = Text(index, "id");
  if (id is null || !CanPrepare(id)) throw new InvalidDataException("此版本未提供可用的游戏资源索引。");
  var url = RequireUrl(index, "piston-meta.mojang.com", "/v1/packages/");
  using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
  deadline.CancelAfter(TimeSpan.FromSeconds(60));
  byte[] bytes;
  try { bytes = await ReadMetadataAsync(url, deadline.Token).ConfigureAwait(false); }
  catch (OperationCanceledException) when (!token.IsCancellationRequested)
  { throw new TimeoutException("游戏资源索引下载超时。"); }
  if (!MatchesAssetIndex(index, bytes))
   throw new InvalidDataException("游戏资源索引校验失败。");
  return new(id, bytes, ReadAssetObjects(bytes));
 }

 static async Task<RoomAssetCheck?> CheckCachedAssetsAsync(string gameRoot, JsonElement descriptor, CancellationToken token)
 {
  var index = Property(descriptor, "assetIndex");
  if (index.ValueKind == JsonValueKind.Undefined) return null;
  var pending = new RoomAssetCheck(0, null);
  var id = Text(index, "id");
  if (!CanPrepare(id)) return pending;
  var root = Path.Combine(gameRoot, "assets");
  var indexes = Path.Combine(root, "indexes");
  if (!OrdinaryDirectory(root) || !OrdinaryDirectory(indexes)) return pending;
  var path = Path.Combine(indexes, id + ".json");
  if (!OrdinaryFile(path) || new FileInfo(path).Length > MaxMetadata) return pending;
  var bytes = await File.ReadAllBytesAsync(path, token).ConfigureAwait(false);
  if (!MatchesAssetIndex(index, bytes)) return pending;
  var assets = ReadAssetObjects(bytes);
  var objects = Path.Combine(root, "objects");
  if (!OrdinaryDirectory(objects)) return new(0, assets.Count);
  var valid = 0;
  foreach (var asset in assets)
  {
   token.ThrowIfCancellationRequested();
   var folder = Path.Combine(objects, asset.Hash[..2]);
   if (OrdinaryDirectory(folder)
    && await VerifyCachedFileAsync(Path.Combine(folder, asset.Hash), asset.Size, asset.Hash, token).ConfigureAwait(false))
    valid++;
  }
  return new(valid, assets.Count);
 }

 static bool MatchesAssetIndex(JsonElement index, byte[] bytes) =>
  Property(index, "size") is { ValueKind: JsonValueKind.Number } size && size.TryGetInt64(out var length) && length == bytes.Length
  && Matches(Convert.ToHexString(SHA1.HashData(bytes)), RequireHash(index));

 static IReadOnlyList<RoomAssetObject> ReadAssetObjects(byte[] bytes)
 {
  using var document = JsonDocument.Parse(bytes);
  var objects = Property(document.RootElement, "objects");
  if (objects.ValueKind != JsonValueKind.Object) throw new InvalidDataException("游戏资源索引格式无效。");
  var assets = new Dictionary<string, RoomAssetObject>(StringComparer.OrdinalIgnoreCase);
  foreach (var item in objects.EnumerateObject())
  {
   var hash = Text(item.Value, "hash");
   var assetSize = Property(item.Value, "size");
   if (hash is not { Length: 40 } || !hash.All(char.IsAsciiHexDigit)
    || assetSize.ValueKind != JsonValueKind.Number || !assetSize.TryGetInt64(out var count) || count is < 0 or > MaxClient)
    throw new InvalidDataException("资源索引中存在无效的文件记录。");
   if (assets.TryGetValue(hash, out var previous) && previous.Size != count)
    throw new InvalidDataException("资源索引中同一文件的大小冲突。");
   assets.TryAdd(hash, new(hash.ToLowerInvariant(), count));
  }
  return assets.Values.ToArray();
 }

 internal static async Task<string> PrepareAssetAsync(string directory, RoomAssetObject asset, CancellationToken token)
 {
  token.ThrowIfCancellationRequested();
  if (asset.Hash.Length != 40 || !asset.Hash.All(char.IsAsciiHexDigit) || asset.Size is < 0 or > MaxClient)
   throw new InvalidDataException("资源文件记录无效。");
  var hash = asset.Hash.ToLowerInvariant();
  var prefix = hash[..2];
  var folder = Path.Combine(directory, prefix);
  EnsureDirectory(folder);
  var path = Path.Combine(folder, hash);
  if (await VerifyCachedFileAsync(path, asset.Size, hash, token).ConfigureAwait(false))
   return path;
  var url = new Uri($"https://resources.download.minecraft.net/{prefix}/{hash}");
  await DownloadAsync(url, path, asset.Size, hash, token).ConfigureAwait(false);
  return path;
 }
}
