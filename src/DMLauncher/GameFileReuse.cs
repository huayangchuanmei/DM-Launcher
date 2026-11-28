using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using CmlLib.Core.Files;

namespace DMLauncher;

// Only hash-verified public game files are copied. Instance mods and saves stay separate.
internal sealed class GameFileReuse
{
 readonly string shared;
 readonly string[] roots;

 internal GameFileReuse(string data, string? current = null)
 {
  data = Path.GetFullPath(data);
  shared = Path.Combine(data, "room-game");
  var candidates = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  if (current is not null) candidates.Add(Path.GetFullPath(current));
  var managed = Path.Combine(data, "network-instances");
  if (Directory.Exists(managed))
   foreach (var path in Directory.EnumerateDirectories(managed)) candidates.Add(path);
  try
  {
   foreach (var item in new InstanceLibrary(Path.Combine(data, "instances.json")).Items)
    candidates.Add(Path.GetFullPath(item.GameDirectory));
  }
  catch (Exception ex) when (ex is IOException or JsonException or ArgumentException or UnauthorizedAccessException) { }
  roots = candidates.ToArray();
 }

 internal Task<bool> TryRestoreClientAsync(string version, string target, long size, string hash, CancellationToken token) =>
  RestoreAsync(target, Path.Combine("versions", version, version + ".jar"), size, hash, token);

 internal Task<bool> TryRestoreAsync(GameFile file, CancellationToken token)
 {
  if (file.Path is null || file.Hash is not { Length: 40 }) return Task.FromResult(false);
  var relative = Path.GetRelativePath(shared, Path.GetFullPath(file.Path));
  var first = relative.Split(Path.DirectorySeparatorChar)[0];
  if (first is not ("assets" or "libraries" or "runtime")) return Task.FromResult(false);
  return RestoreAsync(file.Path, relative, file.Size > 0 ? file.Size : null, file.Hash, token);
 }

 async Task<bool> RestoreAsync(string target, string relative, long? size, string hash, CancellationToken token)
 {
  if (hash.Length != 40 || !hash.All(char.IsAsciiHexDigit)) return false;
  foreach (var root in roots)
  {
   token.ThrowIfCancellationRequested();
   var source = Path.Combine(root, relative);
   if (string.Equals(source, target, StringComparison.OrdinalIgnoreCase) || !File.Exists(source)) continue;
   var temporary = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
   try
   {
    if (size.HasValue && new FileInfo(source).Length != size) continue;
    Directory.CreateDirectory(Path.GetDirectoryName(target)!);
    using (var input = File.OpenRead(source))
    using (var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, FileOptions.Asynchronous))
     await input.CopyToAsync(output, token).ConfigureAwait(false);
    using (var check = File.OpenRead(temporary))
     if (!Convert.ToHexString(await SHA1.HashDataAsync(check, token).ConfigureAwait(false)).Equals(hash, StringComparison.OrdinalIgnoreCase)) continue;
    token.ThrowIfCancellationRequested();
    File.Move(temporary, target, overwrite: true);
    return true;
   }
   catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
   finally { if (File.Exists(temporary)) File.Delete(temporary); }
  }
  return false;
 }
}
