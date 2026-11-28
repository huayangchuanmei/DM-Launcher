using System.IO;

namespace DMLauncher;

internal sealed record RoomModPreparationResult(string? Directory, IReadOnlyList<RoomModFile> Missing);

internal static class RoomModPreparation
{
 internal static async Task<RoomModPreparationResult> PrepareAsync(string dataDirectory, Guid session,
  string sourceDirectory, RoomEnvironment expected, IReadOnlyList<RoomModFile> required, CancellationToken token,
  IReadOnlyList<string>? additionalFiles = null)
 {
  token.ThrowIfCancellationRequested();
  if (session == Guid.Empty || !expected.IsValid() || required.Count != expected.ModCount
   || !string.Equals(RoomModManifest.Digest(required), expected.ModDigest, StringComparison.OrdinalIgnoreCase))
   throw new InvalidDataException("无法确认房间模组清单。");

  var root = Path.Combine(Path.GetFullPath(dataDirectory), "room-mods");
  var target = Path.Combine(root, $"{session:N}-{expected.ModDigest.ToLowerInvariant()}", "mods");
  var roomFolder = Path.GetDirectoryName(target)!;
  if (Directory.Exists(root)) RequireOrdinaryDirectory(root);
  if (Directory.Exists(roomFolder))
  {
   RequireOrdinaryDirectory(roomFolder);
   await VerifyAsync(target, expected, token).ConfigureAwait(false);
   return new(target, []);
  }

  var remaining = required.GroupBy(file => file.Hash, StringComparer.OrdinalIgnoreCase)
   .ToDictionary(group => group.Key, group => new Queue<RoomModFile>(group), StringComparer.OrdinalIgnoreCase);
  var chosen = new List<(string Path, string Name)>();
  var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  if (required.Count > 0)
  {
   foreach (var file in Candidates(sourceDirectory, additionalFiles))
   {
    token.ThrowIfCancellationRequested();
    if (!seen.Add(Path.GetFullPath(file.Path))) continue;
    string hash;
    try { hash = await RoomModManifest.HashFileAsync(file.Path, token).ConfigureAwait(false); }
    catch (Exception ex) when (file.IsAdditional && (ex is IOException or UnauthorizedAccessException)) { continue; }
    if (!remaining.TryGetValue(hash, out var needed) || !needed.TryDequeue(out _)) continue;
    chosen.Add((file.Path, file.Name));
    if (chosen.Count == required.Count) break;
   }
  }
  if (chosen.Count != required.Count) return new(null, remaining.Values.SelectMany(files => files).ToArray());

  Directory.CreateDirectory(root);
  RequireOrdinaryDirectory(root);
  var pending = Path.Combine(root, $".pending-{Guid.NewGuid():N}");
  var mods = Path.Combine(pending, "mods");
  var outputs = new List<string>();
  var names = new HashSet<string>(chosen.Select(file => file.Name), StringComparer.OrdinalIgnoreCase);
  var written = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  var moved = false;
  try
  {
   Directory.CreateDirectory(mods);
   foreach (var file in chosen)
   {
    token.ThrowIfCancellationRequested();
    var name = file.Name;
    if (!written.Add(name))
    {
     do { name = $"mod-{Guid.NewGuid():N}.jar"; } while (!names.Add(name));
    }
    var output = Path.Combine(mods, name);
    using var source = new FileStream(file.Path, FileMode.Open, FileAccess.Read, FileShare.Read, 81920,
     FileOptions.Asynchronous | FileOptions.SequentialScan);
    using var destination = new FileStream(output, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, FileOptions.Asynchronous);
    outputs.Add(output);
    await source.CopyToAsync(destination, token).ConfigureAwait(false);
   }
   await VerifyAsync(mods, expected, token).ConfigureAwait(false);
   token.ThrowIfCancellationRequested();
   try { Directory.Move(pending, roomFolder); moved = true; }
   catch (IOException) when (Directory.Exists(roomFolder))
   {
    RequireOrdinaryDirectory(roomFolder);
    await VerifyAsync(target, expected, token).ConfigureAwait(false);
   }
   return new(target, []);
  }
  finally
  {
   if (!moved)
   {
    foreach (var output in outputs) File.Delete(output);
    if (Directory.Exists(mods)) Directory.Delete(mods);
    if (Directory.Exists(pending)) Directory.Delete(pending);
   }
  }
 }

 static IEnumerable<(string Path, string Name, bool IsAdditional)> Candidates(string sourceDirectory, IReadOnlyList<string>? additionalFiles)
 {
  foreach (var file in LocalModCatalog.Read(sourceDirectory).OrderByDescending(file => file.Enabled))
   yield return (file.FullPath, file.Enabled ? file.FileName : file.FileName[..^".disabled".Length], false);

  foreach (var path in additionalFiles ?? [])
   if (Path.IsPathFullyQualified(path) && path.EndsWith(".jar", StringComparison.OrdinalIgnoreCase) && File.Exists(path))
    yield return (path, Path.GetFileName(path), true);
 }

 static async Task VerifyAsync(string directory, RoomEnvironment expected, CancellationToken token)
 {
  RequireOrdinaryDirectory(directory);
  var files = new List<RoomModFile>();
  foreach (var path in Directory.EnumerateFileSystemEntries(directory))
  {
   if (files.Count >= expected.ModCount || !path.EndsWith(".jar", StringComparison.OrdinalIgnoreCase)
    || (File.GetAttributes(path) & (FileAttributes.Directory | FileAttributes.ReparsePoint)) != 0)
    throw new InvalidDataException("独立模组目录的内容与房间要求不符。");
   files.Add(new(Path.GetFileName(path), await RoomModManifest.HashFileAsync(path, token).ConfigureAwait(false)));
  }
  if (files.Count != expected.ModCount
   || !string.Equals(RoomModManifest.Digest(files), expected.ModDigest, StringComparison.OrdinalIgnoreCase))
   throw new InvalidDataException("独立模组目录的文件校验未通过。");
 }

 static void RequireOrdinaryDirectory(string path)
 {
  if (!Directory.Exists(path) || (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
   throw new InvalidDataException("独立模组目录无法验证。");
 }
}
