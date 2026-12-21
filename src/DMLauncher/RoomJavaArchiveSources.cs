using System.IO;
using System.Net.Http;

namespace DMLauncher;

internal static class RoomJavaArchiveSources
{
 internal static async Task<string> FetchAsync(Uri address,string root,string checksum,long size,IProgress<string>? progress,CancellationToken token,RoomResourceRoute? route=null,HttpClient? transport=null)
 {
  token.ThrowIfCancellationRequested();
  if(checksum.Length!=64||!checksum.All(char.IsAsciiHexDigit)||size is <=0 or >256L*1024*1024)throw new InvalidDataException("Java 官方安装包记录无效。");
  Directory.CreateDirectory(root);
  if((File.GetAttributes(root)&FileAttributes.ReparsePoint)!=0)throw new IOException("Java 缓存位置无法验证。");
  var onlineArchive=Path.Combine(root,checksum.ToLowerInvariant()+".zip.part");var hostArchive=Path.Combine(root,checksum.ToLowerInvariant()+".host.zip");
  async Task<string?> Cached(CancellationToken ct)
  {
   foreach(var path in new[]{onlineArchive,hostArchive})
   {
    try
    {
     if(!File.Exists(path)||(File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0||new FileInfo(path).Length!=size)continue;
     if(string.Equals(await RoomModManifest.HashFileAsync(path,ct).ConfigureAwait(false),checksum,StringComparison.OrdinalIgnoreCase))return path;
     File.Delete(path);
    }
    catch(IOException){/* A concurrent download may still own this archive. */}
   }
   return null;
  }
  if(await Cached(token).ConfigureAwait(false) is{} local){progress?.Report("Java · 已复用本机完整且通过官方校验的安装包。");return local;}
  async Task<string> Online(CancellationToken ct,Action<long> received)
  {
   if(await Cached(ct).ConfigureAwait(false) is{} cached)return cached;
   await RoomJavaMirrorDownload.SaveMeasuredAsync(address,onlineArchive,checksum,size,progress,ct,transport,received).ConfigureAwait(false);return onlineArchive;
  }
  if(route is null){progress?.Report("Java · 当前来源：网上下载。");return await Online(token,_=>{}).ConfigureAwait(false);}
  async Task<string> Host(CancellationToken ct,Action<long> received)
  {
   if(await Cached(ct).ConfigureAwait(false) is{} cached)return cached;
   await RoomJavaHostTransfer.FetchAsync(route.Endpoint,route.Session,checksum,size,hostArchive,null,ct,received).ConfigureAwait(false);return hostArchive;
  }
  return await RoomSourceSelector.FetchAsync("Java",route.PreferHost,Host,Online,progress,token).ConfigureAwait(false);
 }
}
