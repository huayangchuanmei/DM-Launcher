using System.IO;
using System.Net.Sockets;
using System.Buffers.Binary;
using System.Text.Json;
using System.Windows.Media.Imaging;

namespace DMLauncher;

internal sealed class RoomSkins
{
 internal sealed record Skin(string Name,byte[] Png);
 static string Folder(string root)=>Path.Combine(root,"CustomSkinLoader","DMRoom");

 static bool Valid(string name)=>name is {Length:>=3 and <=16} && name.All(c=>char.IsAsciiLetterOrDigit(c)||c=='_') &&
  !System.Text.RegularExpressions.Regex.IsMatch(name,"^(CON|PRN|AUX|NUL|COM[0-9]|LPT[0-9])$",System.Text.RegularExpressions.RegexOptions.IgnoreCase);
 internal static byte[] Normalize(byte[] png)
 {
  if(png.Length is <33 or >65536 || !png.AsSpan(0,8).SequenceEqual(new byte[]{137,80,78,71,13,10,26,10}) ||
   BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(16))!=64 || BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(20)) is not (32 or 64))
   throw new InvalidDataException("请选择 64×64 或 64×32 的标准 PNG 皮肤。");
  using var input=new MemoryStream(png);
  var frame=new PngBitmapDecoder(input,BitmapCreateOptions.IgnoreColorProfile,BitmapCacheOption.OnLoad).Frames[0];
  var encoder=new PngBitmapEncoder();
  encoder.Frames.Add(BitmapFrame.Create(new System.Windows.Media.Imaging.WriteableBitmap(frame)));
  using var output=new MemoryStream();encoder.Save(output);return output.ToArray();
 }
 readonly string root;
 readonly Skin mine;
 readonly Dictionary<string,Skin> roster=new(StringComparer.OrdinalIgnoreCase);
 readonly HashSet<string> written=new(StringComparer.OrdinalIgnoreCase);
 RoomSkins(string dir,Skin skin){root=dir;mine=skin;if(skin.Png.Length>0)roster.Add(skin.Name,skin);}
 internal static RoomSkins? Open(string? root,string? name)
 {
  if(root==null)return null;
  name=Valid(name??"")?name:"DMReceiver";
  try{
   var path=Path.Combine(root,"CustomSkinLoader","LocalSkin","skins",name+".png");
   return new(root,new(name!,Normalize(File.ReadAllBytes(path))));
  }catch(Exception){return new(root,new(name!,Array.Empty<byte>()));}
 }
 static async Task Send(Stream stream,object value,CancellationToken token){
  var bytes=JsonSerializer.SerializeToUtf8Bytes(value);var header=new byte[4];
  BinaryPrimitives.WriteInt32BigEndian(header,bytes.Length);
  await stream.WriteAsync(header,token);await stream.WriteAsync(bytes,token);
 }
 static async Task<T> Read<T>(Stream stream,int limit,CancellationToken token){
  var header=new byte[4];await stream.ReadExactlyAsync(header,token);
  int length=BinaryPrimitives.ReadInt32BigEndian(header);
  if(length<1||length>limit)throw new InvalidDataException();
  var bytes=new byte[length];await stream.ReadExactlyAsync(bytes,token);
  return JsonSerializer.Deserialize<T>(bytes)??throw new InvalidDataException();
 }
 void Add(Skin skin){
  if(skin==null||skin.Png is null||skin.Png.Length==0||!Valid(skin.Name)||roster.Count>=16||roster.ContainsKey(skin.Name))return;
  var clean=skin with{Png=Normalize(skin.Png)};
  var path=Path.Combine(Folder(root),skin.Name+".png");
  Directory.CreateDirectory(Folder(root));
  using(var file=new FileStream(path,FileMode.CreateNew,FileAccess.Write))file.Write(clean.Png);
  written.Add(path);roster.Add(clean.Name,clean);
 }
 internal void Clear(){lock(roster)foreach(var path in written)try{File.Delete(path);}catch(IOException){}}
 internal async Task Serve(Stream stream,CancellationToken token){
  var skin=await Read<Skin>(stream,90000,token);
  Skin[] all;
  lock(roster){token.ThrowIfCancellationRequested();Add(skin);all=roster.Values.ToArray();}
  await Send(stream,all,token);
 }
 internal async Task Join(RoomResourceRoute route,CancellationToken token){
  try{
   while(!token.IsCancellationRequested){
    try{
     using var deadline=CancellationTokenSource.CreateLinkedTokenSource(token);deadline.CancelAfter(5000);
     using var client=new TcpClient();
     await client.ConnectAsync(route.Endpoint,deadline.Token);
     using var stream=client.GetStream();
     var id=route.Session.ToByteArray();id[0]^=0x10;
     await stream.WriteAsync(id,deadline.Token);await Send(stream,mine,deadline.Token);
     foreach(var skin in await Read<Skin[]>(stream,1500000,deadline.Token))Add(skin);
    }catch(Exception){if(token.IsCancellationRequested)return;}
    await Task.Delay(6000,token);
   }
  }catch(OperationCanceledException){}finally{Clear();}
 }
}
