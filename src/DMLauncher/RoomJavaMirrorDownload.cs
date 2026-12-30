using System.IO;
using System.Net.Http;

namespace DMLauncher;

internal static class RoomJavaMirrorDownload
{
 static readonly HttpClient Transport=new(new SocketsHttpHandler{ConnectTimeout=TimeSpan.FromSeconds(15)}){Timeout=Timeout.InfiniteTimeSpan};
 internal static async Task SaveAsync(Uri address,string path,string checksum,long size,IProgress<string>? progress,CancellationToken token,HttpClient? transport=null)
  =>await SaveMeasuredAsync(address,path,checksum,size,progress,token,transport,null).ConfigureAwait(false);
 internal static async Task SaveMeasuredAsync(Uri address,string path,string checksum,long size,IProgress<string>? progress,CancellationToken token,HttpClient? transport,Action<long>? received)
 {
  var candidates=RoomJavaMirrors.Candidates(address);
  if(candidates.Count==0)throw new InvalidDataException("Java 官方安装包地址无法映射到受支持来源。");
  using var handler=new JavaMirrorHandler(candidates,transport??Transport,progress,downloadCancellation:token);
  // Every candidate has header/body deadlines. An aggregate HttpClient deadline
  // must not cancel the fallback phase before a usable source is attempted.
  using var client=new HttpClient(handler){Timeout=Timeout.InfiniteTimeSpan};
  for(var attempt=0;;attempt++)
  {
   handler.BeginAttempt(File.Exists(path)?new FileInfo(path).Length:0);
   try{await RoomJavaArchiveDownload.SaveMeasuredAsync(address,path,checksum,size,progress,token,client,received).ConfigureAwait(false);return;}
   catch(InvalidDataException)when(!token.IsCancellationRequested&&attempt<candidates.Count*2-1&&handler.RejectLast())
   {progress?.Report("Java 当前来源文件校验失败，正在换用另一来源重新校验…");}
  }
 }
}

internal sealed class JavaMirrorHandler(IReadOnlyList<Uri> candidates,HttpClient transport,IProgress<string>? progress,TimeSpan? slowWindow=null,CancellationToken downloadCancellation=default):HttpMessageHandler
{
 readonly HashSet<Uri> rejected=[],contributors=[],slow=[];readonly object gate=new();Uri? last,retry;bool unknownPrefix;
 internal void BeginAttempt(long length){lock(gate){unknownPrefix=length>0;contributors.Clear();last=null;}}
 internal bool RejectLast()
 {
  lock(gate)
  {
   if(unknownPrefix||contributors.Count>1){retry=last;return true;}
   return last is not null&&rejected.Add(last);
  }
 }
 void Selected(Uri uri,HttpResponseMessage response)
 {
  lock(gate)
  {
   if(response.StatusCode==System.Net.HttpStatusCode.OK||response.Content.Headers.ContentRange?.From==0){unknownPrefix=false;contributors.Clear();}
   last=uri;contributors.Add(uri);
  }
 }
 bool Slow(Uri uri,string reason)
 {
  lock(gate)
  {
   if(!slow.Add(uri)||!candidates.Any(x=>!rejected.Contains(x)&&!slow.Contains(x)))return false;
  }
  progress?.Report("Java · "+Label(uri)+reason+"，正在保留断点并切换其他下载来源…");return true;
 }
 protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token)
 {
  Uri[] allowed,available;
  lock(gate){allowed=candidates.Where(x=>!rejected.Contains(x)).ToArray();available=allowed.Where(x=>!slow.Contains(x)).ToArray();}
  if(allowed.Length==0)throw new HttpRequestException("Java 所有下载来源均未通过校验。");
  if(available.Length==0)available=allowed;
  static async Task Discard(Task<HttpResponseMessage> task){try{(await task.ConfigureAwait(false)).Dispose();}catch{}}
  Exception? error=null;
  Uri? cleanRetry;lock(gate){cleanRetry=retry;retry=null;}
  if(cleanRetry is not null&&allowed.Contains(cleanRetry))
  {
   try{var clean=await Fetch(cleanRetry,request,false,token).ConfigureAwait(false);Selected(cleanRetry,clean);progress?.Report("Java · 已选择 "+Label(clean.RequestMessage!.RequestUri!)+"（从零校验重试）");return clean;}
   catch(Exception ex)when(!token.IsCancellationRequested&&ex is HttpRequestException or IOException or InvalidDataException or OperationCanceledException){error=ex;}
  }
  async Task<HttpResponseMessage?> Race(bool sample)
  {
   var stops=available.Select(_=>CancellationTokenSource.CreateLinkedTokenSource(token)).ToArray();
   var tasks=available.Select((uri,i)=>Fetch(uri,request,sample,stops[i].Token)).ToArray();var pending=tasks.ToList();var selected=-1;
   try
   {
    while(pending.Count>0)
    {
     var first=await Task.WhenAny(pending).ConfigureAwait(false);pending.Remove(first);
     try
     {
      var response=await first.ConfigureAwait(false);selected=Array.IndexOf(tasks,first);Selected(available[selected],response);
      progress?.Report("Java · 已选择 "+Label(response.RequestMessage!.RequestUri!)+(sample?"（比较实际文件数据，不按连接延迟）":"（可用来源回退）"));return response;
     }
     catch(Exception ex)when(!token.IsCancellationRequested&&ex is HttpRequestException or IOException or InvalidDataException or OperationCanceledException)
     {error=ex;progress?.Report("Java 暂未选用 "+Label(available[Array.IndexOf(tasks,first)])+"："+ex.Message);}
    }
    return null;
   }
   finally
   {
    for(var i=0;i<stops.Length;i++)if(i!=selected)stops[i].Cancel();
    await Task.WhenAll(tasks.Where((_,i)=>i!=selected).Select(Discard)).ConfigureAwait(false);
    foreach(var stop in stops)stop.Dispose();
   }
  }
  var chosen=await Race(true).ConfigureAwait(false);if(chosen is not null)return chosen;
  token.ThrowIfCancellationRequested();
  // Race short-prefix fallbacks as well, so an unavailable early mirror cannot
  // keep a usable slow official source waiting behind it.
  chosen=await Race(false).ConfigureAwait(false);if(chosen is not null)return chosen;
  // A slow source remains valid. Restore it if faster alternatives are down,
  // rather than turning a usable download into an availability failure.
  var tried=available;available=allowed.Except(tried).ToArray();
  if(available.Length>0){chosen=await Race(false).ConfigureAwait(false);if(chosen is not null)return chosen;}
  throw new HttpRequestException("Java 国内镜像与官方源均暂不可用。"+error?.Message,error);
 }
 async Task<HttpResponseMessage> Fetch(Uri uri,HttpRequestMessage original,bool sample,CancellationToken token)
 {
  using var request=new HttpRequestMessage(HttpMethod.Get,uri);
  foreach(var header in original.Headers)if(header.Key is "Range" or "Accept-Encoding" or "User-Agent")request.Headers.TryAddWithoutValidation(header.Key,header.Value);
  if(request.Headers.UserAgent.Count==0)request.Headers.UserAgent.ParseAdd("DMLauncher/1.0");
  using var headers=CancellationTokenSource.CreateLinkedTokenSource(token);headers.CancelAfter(TimeSpan.FromSeconds(12));
  var response=await transport.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,headers.Token).ConfigureAwait(false);
  try
  {
   response.EnsureSuccessStatusCode();
   if(response.RequestMessage?.RequestUri is not{} final||!RoomJavaMirrors.Trusted(final))throw new InvalidDataException("Java 来源重定向地址无法验证。");
   var owner=response.Content;var mime=owner.Headers.ContentType?.MediaType;
   if(mime is not null&&(mime.StartsWith("text/",StringComparison.OrdinalIgnoreCase)||mime.Contains("json",StringComparison.OrdinalIgnoreCase)))throw new InvalidDataException("Java 镜像返回了网页，未返回安装包。");
   using var deadline=CancellationTokenSource.CreateLinkedTokenSource(token);deadline.CancelAfter(TimeSpan.FromSeconds(8));
   var stream=await owner.ReadAsStreamAsync(deadline.Token).ConfigureAwait(false);var prefix=new byte[sample?256*1024:4];
   var count=await stream.ReadAtLeastAsync(prefix,prefix.Length,false,deadline.Token).ConfigureAwait(false);
   var from=original.Headers.Range?.Ranges.FirstOrDefault()?.From??0;
   if(count==0||(from==0&&(count<4||prefix[0]!=80||prefix[1]!=75||prefix[2]!=3||prefix[3]!=4)))throw new InvalidDataException("Java 镜像响应不是 ZIP 安装包。");
   var content=new StreamContent(new JavaPrefixStream(stream,prefix.AsMemory(0,count),owner,reason=>Slow(uri,reason),slowWindow??TimeSpan.FromSeconds(8),downloadCancellation));
   foreach(var header in owner.Headers)content.Headers.TryAddWithoutValidation(header.Key,header.Value);
   response.Content=content;return response;
  }
  catch{response.Dispose();throw;}
 }
 static string Label(Uri uri)=>uri.Host switch{"mirrors.ustc.edu.cn" or "ipv4.mirrors.ustc.edu.cn"=>"中国科学技术大学镜像（USTC）","mirrors.tuna.tsinghua.edu.cn" or "mirrors4.tuna.tsinghua.edu.cn"=>"清华大学镜像（TUNA）",_=>"Adoptium 官方源"};
 sealed class JavaPrefixStream(Stream source,ReadOnlyMemory<byte> prefix,HttpContent owner,Func<string,bool> switchSlow,TimeSpan window,CancellationToken downloadCancellation):Stream
 {
  int position;long received=prefix.Length,windowBytes;readonly System.Diagnostics.Stopwatch rate=System.Diagnostics.Stopwatch.StartNew();
  public override async ValueTask<int> ReadAsync(Memory<byte> buffer,CancellationToken token=default)
  {
   token.ThrowIfCancellationRequested();
   if(position<prefix.Length){var count=Math.Min(buffer.Length,prefix.Length-position);prefix.Slice(position,count).CopyTo(buffer);position+=count;return count;}
   int read;
   try{read=await source.ReadAsync(buffer,token).ConfigureAwait(false);}
   catch(Exception ex)when(!downloadCancellation.IsCancellationRequested&&ex is IOException or HttpRequestException or OperationCanceledException)
   {switchSlow(ex is OperationCanceledException?"长时间无数据":"传输中断");throw;}
   received+=read;windowBytes+=read;
   if(read>0&&rate.Elapsed>=window)
   {
    var low=windowBytes/Math.Max(.01,rate.Elapsed.TotalSeconds)<128*1024;windowBytes=0;rate.Restart();
    if(low&&(owner.Headers.ContentLength is not long length||received<length)&&switchSlow("持续低速"))throw new IOException("Java 来源持续低速，正在从已有断点换源。");
   }
   return read;
  }
  public override int Read(byte[] buffer,int offset,int count)=>ReadAsync(buffer.AsMemory(offset,count)).AsTask().GetAwaiter().GetResult();
  public override Task<int> ReadAsync(byte[] buffer,int offset,int count,CancellationToken token)=>ReadAsync(buffer.AsMemory(offset,count),token).AsTask();
  protected override void Dispose(bool disposing){if(disposing)owner.Dispose();base.Dispose(disposing);}
  public override bool CanRead=>true;public override bool CanSeek=>false;public override bool CanWrite=>false;
  public override long Length=>throw new NotSupportedException();public override long Position{get=>throw new NotSupportedException();set=>throw new NotSupportedException();}
  public override void Flush(){}public override long Seek(long offset,SeekOrigin origin)=>throw new NotSupportedException();public override void SetLength(long value)=>throw new NotSupportedException();public override void Write(byte[] buffer,int offset,int count)=>throw new NotSupportedException();
 }
}
