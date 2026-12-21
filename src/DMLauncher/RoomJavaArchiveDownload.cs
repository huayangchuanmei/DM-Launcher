using System.Collections.Concurrent;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;

namespace DMLauncher;

internal static class RoomJavaArchiveDownload
{
 static readonly HttpClient Client=new(new SocketsHttpHandler{ConnectTimeout=TimeSpan.FromSeconds(15)}){Timeout=Timeout.InfiniteTimeSpan};
 static readonly ConcurrentDictionary<string,SemaphoreSlim> Gates=new(StringComparer.OrdinalIgnoreCase);
 internal static async Task SaveAsync(Uri address,string path,string checksum,long size,IProgress<string>? progress,CancellationToken token,HttpClient? transport=null)
  =>await SaveMeasuredAsync(address,path,checksum,size,progress,token,transport,null).ConfigureAwait(false);

 internal static async Task SaveMeasuredAsync(Uri address,string path,string checksum,long size,IProgress<string>? progress,CancellationToken token,HttpClient? transport,Action<long>? received)
 {
  token.ThrowIfCancellationRequested();
  if(size is <=0 or >256L*1024*1024 || checksum.Length!=64 || !checksum.All(char.IsAsciiHexDigit) || !Trusted(address))throw new InvalidDataException("Java 下载记录无效。");
  var gate=Gates.GetOrAdd(Path.GetFullPath(path),_=>new(1,1));await gate.WaitAsync(token).ConfigureAwait(false);
  try
  {
   if(File.Exists(path)&&(File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException("Java 缓存位置无法验证。");
   for(var attempt=0;;attempt++)
   {
    token.ThrowIfCancellationRequested();
    var offset=File.Exists(path)?new FileInfo(path).Length:0;
    if(offset>size){File.Delete(path);offset=0;}
    try
    {
     if(offset<size)
     {
      using var request=new HttpRequestMessage(HttpMethod.Get,address);
      request.Headers.AcceptEncoding.Add(new("identity"));
      if(offset>0){request.Headers.Range=new RangeHeaderValue(offset,null);progress?.Report($"继续下载 Java：已保留 {offset/1048576d:F1} MB…");}
      using var response=await (transport??Client).SendAsync(request,HttpCompletionOption.ResponseHeadersRead,token).ConfigureAwait(false);
      response.EnsureSuccessStatusCode();
      if(response.RequestMessage?.RequestUri is not{} final||!Trusted(final))throw new InvalidDataException("Java 下载地址无法验证。");
      if(response.StatusCode==HttpStatusCode.PartialContent)
      {
       var range=response.Content.Headers.ContentRange;
       if(range?.Unit!="bytes"||range.From!=offset||range.To!=size-1||range.Length!=size)throw new InvalidDataException("Java 断点下载范围不匹配。");
      }
      else if(response.StatusCode==HttpStatusCode.OK)offset=0;
      else throw new InvalidDataException("Java 下载响应无效。");
      if(response.Content.Headers.ContentEncoding.Count!=0 || response.Content.Headers.ContentLength is long length&&length!=size-offset)throw new InvalidDataException("Java 下载长度与记录不符。");
      using var input=await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
      using var output=new FileStream(path,offset==0?FileMode.Create:FileMode.Open,FileAccess.Write,FileShare.None,65536,true);
      output.Position=offset;
      var buffer=new byte[65536];var clock=System.Diagnostics.Stopwatch.StartNew();var start=offset;double last=-1;
      while(true)
      {
       using var idle=CancellationTokenSource.CreateLinkedTokenSource(token);idle.CancelAfter(TimeSpan.FromSeconds(30));
       int count;
       try{count=await input.ReadAsync(buffer,idle.Token).ConfigureAwait(false);}
       catch(OperationCanceledException) when(!token.IsCancellationRequested){throw new TimeoutException("Java 下载连续 30 秒没有收到数据，已保留下载进度。");}
       if(count==0)break;
       if(count>size-offset)throw new InvalidDataException("Java 下载大小超过记录。");
       await output.WriteAsync(buffer.AsMemory(0,count),token).ConfigureAwait(false);offset+=count;received?.Invoke(count);
       if(clock.Elapsed.TotalSeconds-last>=0.5||offset==size)
       {
        last=clock.Elapsed.TotalSeconds;
        progress?.Report($"Java 下载 {offset/1048576d:F1} / {size/1048576d:F1} MB · {(offset-start)/Math.Max(clock.Elapsed.TotalSeconds,0.1)/1024:F0} KB/s · {100d*offset/size:F0}%");
       }
      }
      if(offset!=size)throw new IOException("Java 下载中断，已保留下载进度。");
     }
     using var file=File.OpenRead(path);
     var actual=Convert.ToHexString(await SHA256.HashDataAsync(file,token).ConfigureAwait(false));
     if(!actual.Equals(checksum,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Java 下载文件的 SHA-256 校验失败。");
     return;
    }
    catch(InvalidDataException){File.Delete(path);throw;}
    catch(Exception ex) when(!token.IsCancellationRequested&&ex is IOException or HttpRequestException or TimeoutException or OperationCanceledException)
    {
     if(attempt>=2)throw new IOException("Java 下载暂时无法继续，已保留进度；重新加入会继续下载。"+ex.Message,ex);
     progress?.Report("Java 连接中断，正在从已下载的位置重试…");
     await Task.Delay(250,token).ConfigureAwait(false);
    }
   }
  }
  finally{gate.Release();}
 }
 static bool Trusted(Uri address)=>RoomJavaMirrors.Trusted(address);
}
