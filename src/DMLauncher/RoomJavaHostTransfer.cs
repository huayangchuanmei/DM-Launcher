using System.Buffers.Binary;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace DMLauncher;

internal static class RoomJavaHostTransfer
{
 const int MaxBytes=256*1024*1024;
 internal static async Task ServeAsync(Stream stream,string data,CancellationToken token)
 {
  using var handshake=CancellationTokenSource.CreateLinkedTokenSource(token);handshake.CancelAfter(TimeSpan.FromSeconds(2));
  var hashBytes=new byte[64];await stream.ReadExactlyAsync(hashBytes,handshake.Token).ConfigureAwait(false);
  var hash=Encoding.ASCII.GetString(hashBytes);var header=new byte[4];
  async Task Reject(){BinaryPrimitives.WriteInt32BigEndian(header,-2);await stream.WriteAsync(header,token).ConfigureAwait(false);}
  if(hash.Length!=64||!hash.All(char.IsAsciiHexDigit)){await Reject();return;}
  foreach(var suffix in new[]{".zip.part",".host.zip"})
  {
   var path=InstancePaths.Inside(data,"room-java/"+hash.ToLowerInvariant()+suffix);
   if(!File.Exists(path)||(File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)continue;
   using var input=File.OpenRead(path);
   if(input.Length is <=0 or >MaxBytes)continue;
   var actual=Convert.ToHexString(await System.Security.Cryptography.SHA256.HashDataAsync(input,token).ConfigureAwait(false));
   if(!actual.Equals(hash,StringComparison.OrdinalIgnoreCase))continue;
   input.Position=0;BinaryPrimitives.WriteInt32BigEndian(header,(int)input.Length);
   await stream.WriteAsync(header,token).ConfigureAwait(false);await input.CopyToAsync(stream,token).ConfigureAwait(false);return;
  }
  await Reject();
 }
 internal static async Task FetchAsync(IPEndPoint endpoint,Guid session,string checksum,long size,string target,IProgress<string>? progress,CancellationToken token,Action<long>? received=null)
 {
  token.ThrowIfCancellationRequested();
  if(checksum.Length!=64||!checksum.All(char.IsAsciiHexDigit)||size is <=0 or >MaxBytes)throw new InvalidDataException("Java 官方安装包记录无效。");
  using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);timeout.CancelAfter(TimeSpan.FromMinutes(15));
  using var handshake=CancellationTokenSource.CreateLinkedTokenSource(timeout.Token);handshake.CancelAfter(TimeSpan.FromSeconds(8));
  using var client=new TcpClient(AddressFamily.InterNetwork);await client.ConnectAsync(endpoint,handshake.Token).ConfigureAwait(false);
  using var stream=client.GetStream();var request=session.ToByteArray();request[0]^=0x40;
  await stream.WriteAsync(request,handshake.Token).ConfigureAwait(false);await stream.WriteAsync(Encoding.ASCII.GetBytes(checksum),handshake.Token).ConfigureAwait(false);
  var header=new byte[4];await stream.ReadExactlyAsync(header,handshake.Token).ConfigureAwait(false);
  var length=BinaryPrimitives.ReadInt32BigEndian(header);
  if(length<0)throw new IOException("房主未缓存与官方记录一致的 Java 安装包。");
  if(length!=size)throw new InvalidDataException("房主 Java 安装包长度与官方记录不符。");
  var parent=Path.GetDirectoryName(Path.GetFullPath(target))!;Directory.CreateDirectory(parent);
  if((File.GetAttributes(parent)&FileAttributes.ReparsePoint)!=0)throw new IOException("Java 缓存位置无法验证。");
  var pending=Path.Combine(parent,".host-"+Guid.NewGuid().ToString("N"));
  try
  {
   progress?.Report("正在从房主接收官方 Java 安装包…");
   using(var output=new FileStream(pending,FileMode.CreateNew,FileAccess.Write,FileShare.None,65536,true))
   {
    var buffer=new byte[65536];var remaining=size;
    while(remaining>0)
    {
     using var idle=CancellationTokenSource.CreateLinkedTokenSource(timeout.Token);idle.CancelAfter(TimeSpan.FromSeconds(8));
     var count=await stream.ReadAsync(buffer.AsMemory(0,(int)Math.Min(buffer.Length,remaining)),idle.Token).ConfigureAwait(false);
     if(count==0)throw new EndOfStreamException("房主 Java 传输中断。");
     await output.WriteAsync(buffer.AsMemory(0,count),timeout.Token).ConfigureAwait(false);remaining-=count;received?.Invoke(count);
    }
   }
   if(!string.Equals(await RoomModManifest.HashFileAsync(pending,timeout.Token).ConfigureAwait(false),checksum,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("房主 Java 安装包未通过官方 SHA-256 校验。");
   timeout.Token.ThrowIfCancellationRequested();File.Move(pending,target,true);
  }
  finally{File.Delete(pending);}
 }
}
