using System.IO;
using System.Net.Http;
using System.Collections.Concurrent;
using System.Windows.Media.Imaging;
using SkiaSharp;
namespace DMLauncher;
internal static class ResourceProjectImages
{
 static readonly HttpClient Http=new(new HttpClientHandler{AllowAutoRedirect=false}){Timeout=TimeSpan.FromSeconds(12)};
 static readonly ConcurrentDictionary<string,Task<BitmapSource?>> Images=new();
 internal static Task<BitmapSource?> LoadAsync(string? address)
 {
  if(!Uri.TryCreate(address,UriKind.Absolute,out var uri)||uri.Scheme!="https"||!uri.IsDefaultPort||uri.UserInfo.Length!=0||uri.Host is not("cdn.modrinth.com" or "media.forgecdn.net" or "mediafilez.forgecdn.net"))return Task.FromResult<BitmapSource?>(null);
  if(Images.Count>=192)
   foreach(var pair in Images.Where(x=>x.Value.IsCompleted).Take(24))Images.TryRemove(pair);
  var task=Images.GetOrAdd(uri.AbsoluteUri,_=>ReadAsync(uri));
  if(task.IsCompletedSuccessfully && task.Result is null)Images.TryRemove(new KeyValuePair<string,Task<BitmapSource?>>(uri.AbsoluteUri,task));
  return task;
 }
 static async Task<BitmapSource?> ReadAsync(Uri uri)
 {
  try
  {
   using var deadline=new CancellationTokenSource(TimeSpan.FromSeconds(15));
   using var response=await Http.GetAsync(uri,HttpCompletionOption.ResponseHeadersRead,deadline.Token).ConfigureAwait(false);response.EnsureSuccessStatusCode();using var stream=await response.Content.ReadAsStreamAsync(deadline.Token).ConfigureAwait(false);
   using var buffer=new MemoryStream();
   var chunk=new byte[16384];
   while(true)
   {
    int count=await stream.ReadAsync(chunk,deadline.Token).ConfigureAwait(false);
    if(count==0)break;
    if(buffer.Length+count>2097152)return null;
    buffer.Write(chunk,0,count);
   }
   return await Task.Run<BitmapSource?>(()=>
   {
    using var data=SKData.CreateCopy(buffer.GetBuffer().AsSpan(0,(int)buffer.Length));using var codec=SKCodec.Create(data);if(codec is null||codec.Info.Width>2048||codec.Info.Height>2048)return null;
    using var bitmap=SKBitmap.Decode(codec);if(bitmap is null)return null;
    var scale=Math.Min(1d,96d/Math.Max(bitmap.Width,bitmap.Height));
    using var thumb=new SKBitmap(Math.Max(1,(int)(bitmap.Width*scale)),Math.Max(1,(int)(bitmap.Height*scale)),SKColorType.Bgra8888,SKAlphaType.Premul);
    if(!bitmap.ScalePixels(thumb,new SKSamplingOptions(SKFilterMode.Linear)))return null;
    var result=BitmapSource.Create(thumb.Width,thumb.Height,96,96,System.Windows.Media.PixelFormats.Pbgra32,null,thumb.GetPixels(),thumb.ByteCount,thumb.RowBytes);
    result.Freeze();return result;
   }).ConfigureAwait(false);
  }catch(Exception ex) when(ex is IOException or HttpRequestException or OperationCanceledException or NotSupportedException or ArgumentException){return null;}
 }
}
