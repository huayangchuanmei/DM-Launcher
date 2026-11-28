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
  if(Images.Count>128)Images.Clear();return Images.GetOrAdd(uri.AbsoluteUri,_=>ReadAsync(uri));
 }
 static async Task<BitmapSource?> ReadAsync(Uri uri)
 {
  try
  {
   using var deadline=new CancellationTokenSource(TimeSpan.FromSeconds(15));
   using var response=await Http.GetAsync(uri,HttpCompletionOption.ResponseHeadersRead,deadline.Token).ConfigureAwait(false);response.EnsureSuccessStatusCode();using var stream=await response.Content.ReadAsStreamAsync(deadline.Token).ConfigureAwait(false);
   var bytes=new byte[2097153];var size=await stream.ReadAtLeastAsync(bytes,bytes.Length,false,deadline.Token).ConfigureAwait(false);if(size==bytes.Length)return null;
   return await Task.Run<BitmapSource?>(()=>
   {
    using var data=SKData.CreateCopy(bytes.AsSpan(0,size));using var codec=SKCodec.Create(data);if(codec is null||codec.Info.Width>2048||codec.Info.Height>2048)return null;
    using var bitmap=SKBitmap.Decode(codec);if(bitmap is null)return null;using var image=SKImage.FromBitmap(bitmap);using var png=image.Encode(SKEncodedImageFormat.Png,100);using var input=new MemoryStream(png.ToArray());
    var result=new BitmapImage();result.BeginInit();result.CacheOption=BitmapCacheOption.OnLoad;result.DecodePixelWidth=96;result.StreamSource=input;result.EndInit();result.Freeze();return result;
   }).ConfigureAwait(false);
  }catch(Exception ex) when(ex is IOException or HttpRequestException or OperationCanceledException or NotSupportedException or ArgumentException){return null;}
 }
}
