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
 internal const int MaxTransferBytes=1024*1024*1024;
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

 internal static string SourceDirectory(GameInstance instance)
 {
  return InstancePaths.Game(instance);
 }

 internal static async Task ServeAsync(TcpListener listener, Guid session, byte[] payload, CancellationToken token, string? gameDirectory = null,string? dataDirectory=null,byte[]? profile=null,string? skinPlayer=null)
 {
  var skins=RoomSkins.Open(gameDirectory,skinPlayer);
  var skinId=session.ToByteArray();skinId[0]^=0x10;
  var expected = session.ToByteArray();
  var transfer = session.ToByteArray(); transfer[0] ^= 0x80;
  var java= session.ToByteArray();java[0]^=0x40;
  var allowed = JsonSerializer.Deserialize<RoomModFile[]>(payload) ?? [];
  var sources = gameDirectory is null ? [] : RoomEffectiveMods.Read(gameDirectory).ToArray();
  var length = new byte[4];
  BinaryPrimitives.WriteInt32BigEndian(length, payload.Length);
  using var lifetime=CancellationTokenSource.CreateLinkedTokenSource(token);
  using var slots=new SemaphoreSlim(4,4);var clients=new List<Task>();
  async Task Handle(TcpClient client)
  {
   using var owned=client;
   using var timeout=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
   timeout.CancelAfter(TimeSpan.FromSeconds(2));
   try
   {
    using var stream=client.GetStream();var request=new byte[16];
    async Task Reject(int code){var error=new byte[4];BinaryPrimitives.WriteInt32BigEndian(error,code);await stream.WriteAsync(error,timeout.Token);}
    await stream.ReadExactlyAsync(request,timeout.Token).ConfigureAwait(false);
    if(request.AsSpan().SequenceEqual(skinId)){
     if(skins!=null)try{await skins.Serve(stream,timeout.Token);}catch(Exception){return;}
     return;
    }
    if(profile!=null){
     var meta=session.ToByteArray();meta[0]^=0x20;
     if(request.AsSpan().SequenceEqual(meta)){
      var prefix=new byte[4];BinaryPrimitives.WriteInt32BigEndian(prefix,profile.Length);
      await stream.WriteAsync(prefix,timeout.Token);await stream.WriteAsync(profile,timeout.Token);return;
     }
    }
    if(request.AsSpan().SequenceEqual(java)&&dataDirectory is not null)
    {
     timeout.CancelAfter(TimeSpan.FromMinutes(15));
     await RoomJavaHostTransfer.ServeAsync(stream,dataDirectory,timeout.Token).ConfigureAwait(false);return;
    }
    if(request.AsSpan().SequenceEqual(transfer))
    {
     var hashBytes=new byte[64];await stream.ReadExactlyAsync(hashBytes,timeout.Token);
     timeout.CancelAfter(TimeSpan.FromMinutes(15));
     var hash=Encoding.ASCII.GetString(hashBytes);
     var requested=allowed.FirstOrDefault(m=>m.Hash.Equals(hash,StringComparison.OrdinalIgnoreCase));
     if(requested is null){await Reject(-1);return;}
     var oversized=false;
     foreach(var source in sources.Where(s=>s.FileName.Equals(requested.Name,StringComparison.OrdinalIgnoreCase)))
     {
      if((File.GetAttributes(source.FullPath)&FileAttributes.ReparsePoint)!=0)continue;
      using var input=File.OpenRead(source.FullPath);
      if(input.Length>MaxTransferBytes){oversized=true;continue;}
      var actual=Convert.ToHexString(await SHA256.HashDataAsync(input,timeout.Token));
      if(!actual.Equals(hash,StringComparison.OrdinalIgnoreCase))continue;
      input.Position=0;var size=new byte[4];BinaryPrimitives.WriteInt32BigEndian(size,(int)input.Length);
      await stream.WriteAsync(size,timeout.Token);await input.CopyToAsync(stream,timeout.Token);return;
     }
     await Reject(oversized?-3:-2);return;
    }
    if(!request.AsSpan().SequenceEqual(expected)){await Reject(-1);return;}
    await stream.WriteAsync(length,timeout.Token).ConfigureAwait(false);
    await stream.WriteAsync(payload,timeout.Token).ConfigureAwait(false);
   }
   catch(IOException){}
   catch(InvalidDataException){}
   catch(SocketException){}
   catch(UnauthorizedAccessException){}
   catch(OperationCanceledException){}
   finally{slots.Release();}
  }
  try
  {
   while (!token.IsCancellationRequested)
   {
    await slots.WaitAsync(token).ConfigureAwait(false);TcpClient client;
    try{client=await listener.AcceptTcpClientAsync(token).ConfigureAwait(false);}catch{slots.Release();throw;}
    clients.RemoveAll(task=>task.IsCompletedSuccessfully);clients.Add(Handle(client));
   }
  }
  catch (OperationCanceledException) when (token.IsCancellationRequested) { }
  finally{lifetime.Cancel();await Task.WhenAll(clients).ConfigureAwait(false);skins?.Clear();}
 }

 internal static async Task<IReadOnlyList<RoomModFile>> FetchAsync(
  IPEndPoint endpoint, Guid session, RoomEnvironment profile, CancellationToken token)
 {
  for(var attempt=0;;attempt++)try{return await FetchManifestOnceAsync(endpoint,session,profile,token);}
  catch(IOException)when(attempt<2 && !token.IsCancellationRequested){await Task.Delay(500*(attempt+1),token);}
  catch(EndOfStreamException ex){throw new IOException("获取房主模组清单时连接提前关闭，重连三次仍失败。请检查房主共享服务是否仍在运行。",ex);}
 }
 static async Task<IReadOnlyList<RoomModFile>> FetchManifestOnceAsync(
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
  if(size==-1)throw new IOException("房间邀请已失效或会话不匹配，请让房主重新建房并使用新邀请。");
  if (size is <= 0 or > MaxBytes) throw new InvalidDataException("房间模组清单长度无效。");
  var payload = new byte[size];
  await stream.ReadExactlyAsync(payload, timeout.Token).ConfigureAwait(false);
  var files = JsonSerializer.Deserialize<RoomModFile[]>(payload);
  if (files is null || files.Length != profile.ModCount || files.Length > MaxFiles || files.Any(file => !Valid(file))
   || !string.Equals(Digest(files), profile.ModDigest, StringComparison.OrdinalIgnoreCase))
   throw new InvalidDataException("房间模组清单与已广播的摘要不一致。");
  return files;
 }

 internal static async Task<string> FetchModAsync(IPEndPoint endpoint, Guid session, RoomModFile mod, string data, CancellationToken token,Action<long>? received=null,bool isolatedCache=false)
 {
  if(!Valid(mod))throw new InvalidDataException("房主模组文件记录无效。");
  var cached=Path.Combine(Path.GetFullPath(data),isolatedCache?"room-host-mod-cache":"room-mod-cache",mod.Hash.ToLowerInvariant()+".jar");
  if(File.Exists(cached)&&(File.GetAttributes(cached)&FileAttributes.ReparsePoint)==0&&string.Equals(await HashFileAsync(cached,token),mod.Hash,StringComparison.OrdinalIgnoreCase))return cached;
  for(var attempt=0;;attempt++)try{return await FetchModOnceAsync(endpoint,session,mod,data,token,received,isolatedCache);}
  catch(IOException)when(attempt<2 && !token.IsCancellationRequested){await Task.Delay(500*(attempt+1),token);}
  catch(EndOfStreamException ex){throw new IOException("同步房主 Mod 中断，自动重连三次仍失败："+mod.Name+"。已完成文件会保留，下次继续同步。",ex);}
 }
 static async Task<string> FetchModOnceAsync(IPEndPoint endpoint, Guid session, RoomModFile mod, string data, CancellationToken token,Action<long>? received,bool isolatedCache)
 {
  using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
  timeout.CancelAfter(TimeSpan.FromMinutes(15));
  using var client = new TcpClient(AddressFamily.InterNetwork);
  using var handshake=CancellationTokenSource.CreateLinkedTokenSource(timeout.Token);handshake.CancelAfter(TimeSpan.FromSeconds(8));
  await client.ConnectAsync(endpoint, handshake.Token);
  using var stream = client.GetStream();
  var request = session.ToByteArray(); request[0] ^= 0x80;
  await stream.WriteAsync(request, handshake.Token);
  await stream.WriteAsync(Encoding.ASCII.GetBytes(mod.Hash), handshake.Token);
  var header = new byte[4]; await stream.ReadExactlyAsync(header, handshake.Token);
  var size = BinaryPrimitives.ReadInt32BigEndian(header);
  if(size==-1)throw new IOException("模组共享会话已失效，请使用房主重新生成的邀请。");
  if(size==-2)throw new IOException("房主 Mod 与发布清单不一致或文件不可用："+mod.Name+"。请房主停止分享后重新建房。");
  if(size==-3)throw new IOException("房主 Mod 超过单文件 1 GiB 传输上限："+mod.Name);
  if (size <= 0 || size > MaxTransferBytes) throw new InvalidDataException("房主模组文件大小无效。");
  var root = Path.Combine(Path.GetFullPath(data), isolatedCache?"room-host-mod-cache":"room-mod-cache");
  Directory.CreateDirectory(root);
  if ((File.GetAttributes(root) & FileAttributes.ReparsePoint) != 0) throw new IOException("模组缓存目录无法验证。");
  var target = Path.Combine(root, mod.Hash.ToLowerInvariant() + ".jar");
  var temporary = Path.Combine(root, Guid.NewGuid().ToString("N") + ".tmp");
  try
  {
   using (var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
   {
    var buffer = new byte[81920]; var remaining = size;
    while (remaining > 0)
    {
     using var idle=CancellationTokenSource.CreateLinkedTokenSource(timeout.Token);idle.CancelAfter(TimeSpan.FromSeconds(8));
     var count = await stream.ReadAsync(buffer.AsMemory(0, Math.Min(buffer.Length, remaining)), idle.Token);
     if (count == 0) throw new EndOfStreamException("房主模组传输中断。");
     await output.WriteAsync(buffer.AsMemory(0, count), timeout.Token); remaining -= count;received?.Invoke(count);
    }
   }
   if (!string.Equals(await HashFileAsync(temporary, timeout.Token), mod.Hash, StringComparison.OrdinalIgnoreCase))
    throw new InvalidDataException("房主模组校验失败：" + mod.Name);
   File.Move(temporary, target, true); return target;
  }
  finally { File.Delete(temporary); }
 }

 static bool Valid(RoomModFile? file) =>
  file?.Name is { Length: > 4 and <= 255 } name && name.EndsWith(".jar", StringComparison.OrdinalIgnoreCase)
  && !name.Any(c => char.IsControl(c) || c is '/' or '\\' or ':')
  && file.Hash is { Length: 64 } hash && hash.All(char.IsAsciiHexDigit)
  && (file.LookupHash is null || file.LookupHash is { Length: 128 } lookup && lookup.All(char.IsAsciiHexDigit));
}
