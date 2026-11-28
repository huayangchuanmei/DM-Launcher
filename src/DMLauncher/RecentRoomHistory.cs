using System.IO;
using System.Text.Json;

namespace DMLauncher;

internal sealed record RecentRoom(string Name, string Code, Guid Session, DateTimeOffset ViewedAt);

internal static class RecentRoomHistory
{
 const int Limit = 20;
 const int MaxFileBytes = 64 * 1024;
 const string FileName = "recent-lan-rooms.json";

 internal static RecentRoom[] Read(string directory)
 {
  var path = Path.Combine(directory, FileName);
  FileStream file;
  try { file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete); }
  catch (FileNotFoundException) { return []; }
  catch (DirectoryNotFoundException) { return []; }
  using (file)
  {
   if (file.Length > MaxFileBytes) throw new InvalidDataException("最近房间文件超过大小限制。");
   var rows = JsonSerializer.Deserialize<RecentRoom[]>(file) ?? [];
   return rows.Where(row => row is not null && row.Name is { Length: > 0 and <= 40 } && row.Code is not null
    && LanRoomDirectory.NormalizeCode(row.Code) == row.Code && row.Session != Guid.Empty)
    .OrderByDescending(row => row.ViewedAt).DistinctBy(row => row.Session).Take(Limit).ToArray();
  }
 }

 internal static void Remember(string directory, LanRoomOffer room) =>
  Update(directory, current => new[] { new RecentRoom(room.Name, room.Code, room.Session, DateTimeOffset.UtcNow) }
   .Concat(current.Where(row => row.Session != room.Session)).Take(Limit).ToArray());

 internal static void Remove(string directory, Guid session) =>
  Update(directory, current => current.Where(row => row.Session != session).ToArray());

 static void Update(string directory, Func<RecentRoom[], RecentRoom[]> update)
 {
  Directory.CreateDirectory(directory);
  var path = Path.Combine(directory, FileName);
  using var gate = new FileStream(path + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
  var next = update(Read(directory));
  var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
  try
  {
   using (var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
   {
    JsonSerializer.Serialize(output, next);
    output.Flush(flushToDisk: true);
   }
   File.Move(temporary, path, overwrite: true);
  }
  finally
  {
   try { File.Delete(temporary); }
   catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
  }
 }
}
