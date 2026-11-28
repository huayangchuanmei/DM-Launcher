using System.Buffers.Binary;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DMLauncher;

internal sealed record RoomModFile(string Name, string Hash)
{
 [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
 public string? LookupHash { get; init; }
}
internal sealed record RoomModDifference(IReadOnlyList<RoomModFile> Missing, IReadOnlyList<RoomModFile> Extra);

internal static class RoomModManifest
{
 const int MaxFiles = 2048;
 const int MaxBytes = 1024 * 1024;

 internal static async Task<string> HashFileAsync(string path, CancellationToken token)
 {
  token.ThrowIfCancellationRequested();
  using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 81920,
   FileOptions.Asynchronous | FileOptions.SequentialScan);
  return Convert.ToHexString(await SHA256.HashDataAsync(file, token).ConfigureAwait(false));
 }

 internal static async Task<RoomModFile> ReadModAsync(LocalModFile mod, CancellationToken token)
 {
  using var stream = new FileStream(mod.FullPath, FileMode.Open, FileAccess.Read, FileShare.Read, 81920,
   FileOptions.Asynchronous | FileOptions.SequentialScan);
  using var content = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
  using var lookup = IncrementalHash.CreateHash(HashAlgorithmName.SHA512);
  var buffer = new byte[81920];
  int count;
  while ((count = await stream.ReadAsync(buffer.AsMemory(), token).ConfigureAwait(false)) > 0)
  {
   content.AppendData(buffer, 0, count);
   lookup.AppendData(buffer, 0, count);
  }
  return new(mod.FileName, Convert.ToHexString(content.GetHashAndReset()))
   { LookupHash = Convert.ToHexString(lookup.GetHashAndReset()) };
 }

 internal static string Digest(IEnumerable<RoomModFile> files)
 {
  var hashes = files.Select(file => file.Hash.ToUpperInvariant()).OrderBy(hash => hash, StringComparer.Ordinal);
  return Convert.ToHexString(SHA256.HashData(Encoding.ASCII.GetBytes(string.Concat(hashes))));
 }

 internal static RoomModDifference Compare(IReadOnlyList<RoomModFile> host, IReadOnlyList<RoomModFile> guest)
 {
  static IReadOnlyList<RoomModFile> Unmatched(IReadOnlyList<RoomModFile> first, IReadOnlyList<RoomModFile> second)
  {
   var counts = second.GroupBy(file => file.Hash, StringComparer.OrdinalIgnoreCase)
    .ToDictionary(group => group.Key, group => group.Count(), StringComparer.OrdinalIgnoreCase);
   var remaining = new List<RoomModFile>();
   foreach (var file in first)
   {
    if (counts.TryGetValue(file.Hash, out var count) && count > 0) counts[file.Hash] = count - 1;
    else remaining.Add(file);
   }
   return remaining;
  }
  return new(Unmatched(host, guest), Unmatched(guest, host));
 }

 internal static byte[]? Encode(IReadOnlyList<RoomModFile> files)
 {
  if (files.Count > MaxFiles || files.Any(file => !Valid(file))) return null;
  var data = JsonSerializer.SerializeToUtf8Bytes(files);
  return data.Length <= MaxBytes ? data : null;
 }

 internal static async Task ServeAsync(TcpListener listener, Guid session, byte[] payload, CancellationToken token)
 {
  var expected = session.ToByteArray();
  var length = new byte[4];
  BinaryPrimitives.WriteInt32BigEndian(length, payload.Length);
  try
  {
   while (!token.IsCancellationRequested)
   {
    using var client = await listener.AcceptTcpClientAsync(token).ConfigureAwait(false);
    using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
    timeout.CancelAfter(TimeSpan.FromSeconds(2));
    using var stream = client.GetStream();
    var request = new byte[16];
    try
    {
     await stream.ReadExactlyAsync(request, timeout.Token).ConfigureAwait(false);
     if (!request.AsSpan().SequenceEqual(expected)) continue;
     await stream.WriteAsync(length, timeout.Token).ConfigureAwait(false);
     await stream.WriteAsync(payload, timeout.Token).ConfigureAwait(false);
    }
    catch (IOException) { }
    catch (OperationCanceledException) when (timeout.IsCancellationRequested) { }
   }
  }
  catch (OperationCanceledException) when (token.IsCancellationRequested) { }
 }

 internal static async Task<IReadOnlyList<RoomModFile>> FetchAsync(
  IPEndPoint endpoint, Guid session, RoomEnvironment profile, CancellationToken token)
 {
  using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
  timeout.CancelAfter(TimeSpan.FromSeconds(4));
  using var client = new TcpClient(AddressFamily.InterNetwork);
  await client.ConnectAsync(endpoint, timeout.Token).ConfigureAwait(false);
  using var stream = client.GetStream();
  await stream.WriteAsync(session.ToByteArray(), timeout.Token).ConfigureAwait(false);
  var length = new byte[4];
  await stream.ReadExactlyAsync(length, timeout.Token).ConfigureAwait(false);
  var size = BinaryPrimitives.ReadInt32BigEndian(length);
  if (size is <= 0 or > MaxBytes) throw new InvalidDataException("房间模组清单长度无效。");
  var payload = new byte[size];
  await stream.ReadExactlyAsync(payload, timeout.Token).ConfigureAwait(false);
  var files = JsonSerializer.Deserialize<RoomModFile[]>(payload);
  if (files is null || files.Length != profile.ModCount || files.Length > MaxFiles || files.Any(file => !Valid(file))
   || !string.Equals(Digest(files), profile.ModDigest, StringComparison.OrdinalIgnoreCase))
   throw new InvalidDataException("房间模组清单与已广播的摘要不一致。");
  return files;
 }

 static bool Valid(RoomModFile? file) =>
  file?.Name is { Length: > 4 and <= 255 } name && name.EndsWith(".jar", StringComparison.OrdinalIgnoreCase)
  && !name.Any(c => char.IsControl(c) || c is '/' or '\\' or ':')
  && file.Hash is { Length: 64 } hash && hash.All(char.IsAsciiHexDigit)
  && (file.LookupHash is null || file.LookupHash is { Length: 128 } lookup && lookup.All(char.IsAsciiHexDigit));
}
