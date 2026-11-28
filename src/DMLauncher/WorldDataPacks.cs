using System.Buffers.Binary;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace DMLauncher;

// Patch only the two DataPacks lists; all other NBT bytes remain unchanged.
internal static class WorldDataPacks
{
 internal static string[] Enabled(string world) => new Reader(Read(world)).Enabled;

 internal static async Task SetEnabledAsync(string data, string world, string name, bool enabled, CancellationToken token)
 {
  var candidate = InstancePaths.Inside(world, "datapacks/" + name);
  if (!File.Exists(candidate) && !Directory.Exists(candidate)) throw new InvalidDataException("数据包文件不存在。");
  await WorldStorage.BackupAsync(data, world, token).ConfigureAwait(false);
  using var worldLock = WorldStorage.Lock(world);
  var original = Read(world); var reader = new Reader(original);
  var key = "file/" + name;
  var yes = reader.Enabled.Where(item => item != key).ToList(); var no = reader.Disabled.Where(item => item != key).ToList();
  (enabled ? yes : no).Add(key);
  var changed = reader.Replace(yes, no);
  var path = InstancePaths.Inside(world, "level.dat"); var pending = path + ".dm-tmp";
  try
  {
   using (var output = File.Create(pending))
   using (var gzip = new GZipStream(output, CompressionLevel.Optimal)) await gzip.WriteAsync(changed, token).ConfigureAwait(false);
   token.ThrowIfCancellationRequested(); File.Move(pending, path, true);
  }
  finally { File.Delete(pending); }
 }

 static byte[] Read(string world)
 {
  using var file = File.OpenRead(InstancePaths.Inside(world, "level.dat")); using var gzip = new GZipStream(file, CompressionMode.Decompress);
  using var output = new MemoryStream(); var buffer = new byte[81920]; int read;
  while ((read = gzip.Read(buffer)) > 0) { if (output.Length + read > 32 * 1024 * 1024) throw new InvalidDataException("世界元数据过大。"); output.Write(buffer, 0, read); }
  return output.ToArray();
 }

 sealed class Reader
 {
  readonly byte[] bytes; int position; int dataEnd = -1, packsEnd = -1;
  (int Start, int End)? enabled, disabled;
  internal string[] Enabled { get; private set; } = [];
  internal string[] Disabled { get; private set; } = [];
  internal Reader(byte[] data)
  {
   bytes = data; if (Byte() != 10) throw new InvalidDataException("世界元数据不是 NBT Compound。"); String(); Compound("", 0);
   if (dataEnd < 0) throw new InvalidDataException("世界元数据缺少 Data 标签。");
  }
  byte Byte() { if (position >= bytes.Length) throw new InvalidDataException("NBT 数据不完整。"); return bytes[position++]; }
  void Skip(long size) { if (size < 0 || size > bytes.Length - position) throw new InvalidDataException("NBT 长度无效。"); position += (int)size; }
  int Int() { if (bytes.Length - position < 4) throw new InvalidDataException("NBT 数据不完整。"); var value = BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(position, 4)); position += 4; return value; }
  string String()
  {
   var length = (Byte() << 8) | Byte(); if (length > bytes.Length - position) throw new InvalidDataException("NBT 字符串不完整。");
   var end = position + length; var result = new StringBuilder();
   while (position < end)
   {
    var value = Byte();
    if (value < 128) result.Append((char)value);
    else if ((value & 224) == 192 && position < end) result.Append((char)(((value & 31) << 6) | (Byte() & 63)));
    else if ((value & 240) == 224 && position + 1 < end) result.Append((char)(((value & 15) << 12) | ((Byte() & 63) << 6) | (Byte() & 63)));
    else throw new InvalidDataException("NBT 字符串编码不支持。");
   }
   return result.ToString();
  }
  void Compound(string path, int depth)
  {
   if (depth > 64) throw new InvalidDataException("NBT 层级过深。");
   while (true)
   {
    var start = position; var type = Byte();
    if (type == 0) { if (path == "Data") dataEnd = start; if (path == "Data/DataPacks") packsEnd = start; return; }
    var name = String();
    if (type == 10 && (path == "" && name == "Data" || path == "Data" && name == "DataPacks")) { Compound(path.Length == 0 ? name : path + "/" + name, depth + 1); continue; }
    if (path == "Data/DataPacks" && name is "Enabled" or "Disabled")
    {
     if (type != 9) throw new InvalidDataException("世界数据包配置无效。");
     var payload = position; var elementType = Byte(); var count = Int();
     if (count is < 0 or > 20000 || count != 0 && elementType != 8) throw new InvalidDataException("世界数据包列表无效。");
     var values = new string[count]; for (var index = 0; index < count; index++) values[index] = String();
     if (name == "Enabled") { if (enabled is not null) throw new InvalidDataException("世界数据包配置重复。"); enabled = (payload, position); Enabled = values; }
     else { if (disabled is not null) throw new InvalidDataException("世界数据包配置重复。"); disabled = (payload, position); Disabled = values; }
    }
    else Payload(type, depth + 1);
   }
  }
  void Payload(byte type, int depth)
  {
   if (depth > 64) throw new InvalidDataException("NBT 层级过深。");
   switch (type)
   {
    case 1: Skip(1); break; case 2: Skip(2); break; case 3: case 5: Skip(4); break; case 4: case 6: Skip(8); break;
    case 7: Skip(Int()); break; case 8: var length = (Byte() << 8) | Byte(); Skip(length); break;
    case 9: var child = Byte(); var count = Int(); if (count is < 0 or > 4000000) throw new InvalidDataException("NBT 数组过大。"); for (var index = 0; index < count; index++) Payload(child, depth + 1); break;
    case 10: while (true) { var childType = Byte(); if (childType == 0) break; var size = (Byte() << 8) | Byte(); Skip(size); Payload(childType, depth + 1); } break;
    case 11: Skip((long)Int() * 4); break; case 12: Skip((long)Int() * 8); break;
    default: throw new InvalidDataException("NBT 标签类型无效。");
   }
  }
  internal byte[] Replace(List<string> yes, List<string> no)
  {
   var changes = new List<(int Start, int End, byte[] Data)>(); using var additions = new MemoryStream();
   foreach (var item in new[] { (Name: "Enabled", Location: enabled, Values: yes), (Name: "Disabled", Location: disabled, Values: no) })
   {
    var value = List(item.Values);
    if (item.Location is { } range) changes.Add((range.Start, range.End, value));
    else { additions.WriteByte(9); WriteString(additions, item.Name); additions.Write(value); }
   }
   if (additions.Length > 0)
   {
    var extra = additions.ToArray();
    if (packsEnd >= 0) changes.Add((packsEnd, packsEnd, extra));
    else { using var compound = new MemoryStream(); compound.WriteByte(10); WriteString(compound, "DataPacks"); compound.Write(extra); compound.WriteByte(0); changes.Add((dataEnd, dataEnd, compound.ToArray())); }
   }
   using var output = new MemoryStream(); var copied = 0;
   foreach (var change in changes.OrderBy(item => item.Start)) { output.Write(bytes, copied, change.Start - copied); output.Write(change.Data); copied = change.End; }
   output.Write(bytes, copied, bytes.Length - copied); return output.ToArray();
  }
  static byte[] List(List<string> values)
  {
   using var output = new MemoryStream(); output.WriteByte(8); var count = new byte[4]; BinaryPrimitives.WriteInt32BigEndian(count, values.Count); output.Write(count);
   foreach (var value in values) WriteString(output, value); return output.ToArray();
  }
  static void WriteString(Stream output, string value)
  {
   using var encoded = new MemoryStream();
   foreach (var c in value)
   {
    if (c is > '\0' and < '\u0080') encoded.WriteByte((byte)c);
    else if (c < '\u0800') { encoded.WriteByte((byte)(192 | c >> 6)); encoded.WriteByte((byte)(128 | c & 63)); }
    else { encoded.WriteByte((byte)(224 | c >> 12)); encoded.WriteByte((byte)(128 | c >> 6 & 63)); encoded.WriteByte((byte)(128 | c & 63)); }
   }
   if (encoded.Length > ushort.MaxValue) throw new InvalidDataException("NBT 字符串过长。");
   output.WriteByte((byte)(encoded.Length >> 8)); output.WriteByte((byte)encoded.Length); encoded.Position = 0; encoded.CopyTo(output);
  }
 }
}
