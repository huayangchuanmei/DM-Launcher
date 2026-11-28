using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;

namespace DMLauncher;

internal static class WorldStorage
{
 internal static FileStream Lock(string world)
 {
  if (!File.Exists(Path.Combine(world, "level.dat"))) throw new InvalidDataException("目录不是有效世界。");
  return new FileStream(Path.Combine(world, "session.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
 }

 internal static string BackupFolder(string data, string world) => Path.Combine(Path.GetFullPath(data), "world-backups",
  Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Path.GetFullPath(world).ToUpperInvariant()))));

 internal static async Task<string> BackupAsync(string data, string world, CancellationToken token)
 {
  using var worldLock = Lock(world);
  var root = BackupFolder(data, world); Directory.CreateDirectory(root);
  var target = InstancePaths.Inside(root, DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N")[..8] + ".zip");
  var pending = target + ".tmp";
  try
  {
   using (var output = new FileStream(pending, FileMode.CreateNew, FileAccess.Write, FileShare.None))
   using (var zip = new ZipArchive(output, ZipArchiveMode.Create))
   {
    long size = 0; var count = 0;
    foreach (var file in SafeFiles(world))
    {
     token.ThrowIfCancellationRequested();
     var relative = Path.GetRelativePath(world, file).Replace('\\', '/');
     if (relative == "session.lock") continue;
     if (++count > 100000 || (size += new FileInfo(file).Length) > 32L * 1024 * 1024 * 1024) throw new InvalidDataException("世界大小超过备份限制。");
     var entry = zip.CreateEntry(relative, CompressionLevel.Fastest);
     using var input = File.OpenRead(file); using var destination = entry.Open();
     await input.CopyToAsync(destination, token).ConfigureAwait(false);
    }
   }
   using (var check = ZipFile.OpenRead(pending))
    if (check.GetEntry("level.dat") is null) throw new InvalidDataException("世界备份缺少 level.dat。");
   token.ThrowIfCancellationRequested(); File.Move(pending, target); return target;
  }
  finally { File.Delete(pending); }
 }

 internal static IEnumerable<string> SafeFiles(string root)
 {
  foreach (var entry in Directory.EnumerateFileSystemEntries(root))
  {
   if ((File.GetAttributes(entry) & FileAttributes.ReparsePoint) != 0) throw new InvalidDataException("目录内含有链接，无法安全复制。");
   if (Directory.Exists(entry)) { foreach (var nested in SafeFiles(entry)) yield return nested; }
   else yield return entry;
  }
 }

 internal static async Task<string> ImportAsync(GameInstance instance, string archive, CancellationToken token)
 {
  var saves = InstancePaths.Inside(InstancePaths.Game(instance), "saves"); Directory.CreateDirectory(saves);
  var destination = InstancePaths.Inside(saves, "Imported-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N")[..6]);
  try { await ExtractAsync(archive, destination, token).ConfigureAwait(false); return destination; }
  catch { if (Directory.Exists(destination)) Directory.Delete(destination, true); throw; }
 }

 internal static async Task RestoreAsync(string data, string world, string archive, CancellationToken token)
 {
  await BackupAsync(data, world, token).ConfigureAwait(false);
  var parent = Path.GetDirectoryName(Path.GetFullPath(world))!;
  var staging = InstancePaths.Inside(parent, ".dm-restore-" + Guid.NewGuid().ToString("N"));
  var retained = InstancePaths.Inside(parent, ".dm-retained-" + Guid.NewGuid().ToString("N"));
  try
  {
   await ExtractAsync(archive, staging, token).ConfigureAwait(false);
   using (Lock(world)) { token.ThrowIfCancellationRequested(); }
   Directory.Move(world, retained);
   try { Directory.Move(staging, world); }
   catch { Directory.Move(retained, world); throw; }
  }
  finally { if (Directory.Exists(staging)) Directory.Delete(staging, true); }
 }

 internal static async Task ExtractAsync(string archive, string destination, CancellationToken token)
 {
  using var zip = ZipFile.OpenRead(archive);
  if (zip.Entries.Count > 100000) throw new InvalidDataException("世界归档文件过多。");
  var levels = zip.Entries.Where(entry => entry.FullName == "level.dat" || entry.FullName.EndsWith("/level.dat", StringComparison.Ordinal)
   && entry.FullName.Count(c => c == '/') == 1).ToArray();
  if (levels.Length != 1) throw new InvalidDataException("归档必须包含一个可识别的世界。");
  var prefix = levels[0].FullName[..^"level.dat".Length];
  Directory.CreateDirectory(destination); long total = 0;
  foreach (var entry in zip.Entries)
  {
   token.ThrowIfCancellationRequested();
   if (!entry.FullName.StartsWith(prefix, StringComparison.Ordinal)) continue;
   var relative = entry.FullName[prefix.Length..];
   if (relative.Length == 0 || relative.EndsWith('/') || relative == "session.lock") continue;
   var path = InstancePaths.Inside(destination, relative);
   if (entry.Length > 4L * 1024 * 1024 * 1024 || (total += entry.Length) > 32L * 1024 * 1024 * 1024) throw new InvalidDataException("世界解压大小超过限制。");
   Directory.CreateDirectory(Path.GetDirectoryName(path)!);
   using var source = entry.Open(); using var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write);
   var buffer = new byte[81920]; long copied = 0; int read;
   while ((read = await source.ReadAsync(buffer, token).ConfigureAwait(false)) > 0)
   {
    if ((copied += read) > entry.Length) throw new InvalidDataException("世界解压长度与归档不一致。");
    await output.WriteAsync(buffer.AsMemory(0, read), token).ConfigureAwait(false);
   }
  }
 }
}
