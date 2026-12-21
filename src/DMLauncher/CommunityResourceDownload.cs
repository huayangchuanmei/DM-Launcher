using System.IO;
using System.Net.Http;
using System.Security.Cryptography;

namespace DMLauncher;

internal static partial class CommunityResourceDownload
{
 const long MaxSize = 1024L * 1024 * 1024;
 static readonly HttpClient Client = new(new SocketsHttpHandler { AllowAutoRedirect = false, ConnectTimeout=TimeSpan.FromSeconds(8), MaxConnectionsPerServer=16, PooledConnectionLifetime=TimeSpan.FromMinutes(5) })
 {
  Timeout = TimeSpan.FromSeconds(25),
  DefaultRequestHeaders = { UserAgent = { new("DMLauncher", "1.0") } }
 };

 internal static bool CanSave(CommunityVersionFile file)
 {
  if (file.Hash is not { } hash || hash.Length is not (40 or 128) || !hash.All(char.IsAsciiHexDigit)
   || file.Size is <= 0 or > MaxSize || file.Name.Length is 0 or > 160
   || file.Name.Trim() != file.Name || file.Name.EndsWith('.') || file.Name.Any(c => char.IsControl(c) || c is '/' or '\\' or ':' or '<' or '>' or '"' or '|' or '?' or '*')
   || !file.Address.IsAbsoluteUri || file.Address.Scheme != "https" || file.Address.Host is not ("cdn.modrinth.com" or "mediafilez.forgecdn.net" or "edge.forgecdn.net")
   || !file.Address.IsDefaultPort || file.Address.UserInfo.Length != 0 || !(file.Address.Host=="cdn.modrinth.com" ? file.Address.AbsolutePath.StartsWith("/data/",StringComparison.Ordinal) : file.Address.AbsolutePath.StartsWith("/files/",StringComparison.Ordinal)))
   return false;
  var stem = file.Name.Split('.', 2)[0].TrimEnd().ToUpperInvariant();
  if (stem is "CON" or "PRN" or "AUX" or "NUL" || (stem.Length == 4
   && (stem.StartsWith("COM", StringComparison.Ordinal) || stem.StartsWith("LPT", StringComparison.Ordinal))
   && (char.IsAsciiDigit(stem[3]) || stem[3] is '¹' or '²' or '³'))) return false;
  return Path.GetExtension(file.Name).ToLowerInvariant() is ".jar" or ".zip" or ".mrpack";
 }

 internal static async Task<string> SaveAsync(string data, CommunityVersionFile file, CancellationToken token,
  Action<long>? received = null, HttpClient? transport = null,Action<string>? retry=null)
 {
  token.ThrowIfCancellationRequested();
  if (!CanSave(file)) throw new InvalidDataException("此文件缺少可校验的下载记录。");
  var root = Path.Combine(Path.GetFullPath(data), "community-downloads");
  EnsureDirectory(root);
  var hash = file.Hash!;
  var folder = Path.Combine(root, hash.ToLowerInvariant());
  EnsureDirectory(folder);
  var path = Path.Combine(folder, file.Name);
  if (File.Exists(path) && (File.GetAttributes(path) & FileAttributes.ReparsePoint) == 0
   && new FileInfo(path).Length == file.Size && await VerifyAsync(path, hash, token).ConfigureAwait(false)) return path;

  using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
  deadline.CancelAfter(TransferBudget(file.Size));
  try
  {
   await DownloadAsync(path, file, hash, deadline.Token, received, transport,retry:retry).ConfigureAwait(false);
   return path;
  }
  catch (OperationCanceledException) when (!token.IsCancellationRequested)
  { throw new TimeoutException("资源下载超时。"); }
 }

 internal static Uri? Mirror(Uri url)
 {
  if(url.Query.Length!=0||url.Fragment.Length!=0||url.UserInfo.Length!=0||url.Scheme!="https"||!url.IsDefaultPort)return null;
  if(!(url.Host=="cdn.modrinth.com"&&url.AbsolutePath.StartsWith("/data/",StringComparison.Ordinal))&&
     !(url.Host is "mediafilez.forgecdn.net" or "edge.forgecdn.net"&&url.AbsolutePath.StartsWith("/files/",StringComparison.Ordinal)))return null;
  return new Uri("https://mod.mcimirror.top"+url.AbsolutePath);
 }

 internal static async Task DownloadAsync(string path, CommunityVersionFile file, string hash, CancellationToken token, Action<long>? received, HttpClient? transport,
  IReadOnlyList<Uri>? packSources=null,Action<string>? retry=null)
 {
  var temporary = Path.Combine(Path.GetDirectoryName(path)!, $".pending-{Guid.NewGuid():N}");
  try
  {
   long size = 0;
   long reported=0;
   var sources=(packSources??new[]{file.Address}).Distinct().ToList();
   if(Mirror(file.Address) is {} mirror)sources.Add(mirror);
   if(file.Size>=ChunkSize*2){
    try{
     await DownloadPartsAsync(temporary,file.Size,sources,packSources!=null,transport,token,
      n=>{reported+=n;received?.Invoke(n);},retry).ConfigureAwait(false);
     if(!await VerifyAsync(temporary,hash,token).ConfigureAwait(false))throw new InvalidDataException("分段文件校验失败");
     token.ThrowIfCancellationRequested();
     File.Move(temporary,path,true);
     return;
    }catch(Exception ex) when(!token.IsCancellationRequested && ex is InvalidDataException or HttpRequestException or IOException or OperationCanceledException){
     File.Delete(temporary);
     retry?.Invoke("改用普通下载 · "+file.Address.Host);
    }
   }
   int attempts=Math.Max(4,sources.Count+1);
   for(int attempt=0;;attempt++)
   try
   {
   var url=sources[attempt%sources.Count];
   if(attempt>0)retry?.Invoke(url.Host);
   using (var response = await FetchAsync(url, token, transport,size,packSources!=null).ConfigureAwait(false))
   {
    response.EnsureSuccessStatusCode();
    if(response.StatusCode==System.Net.HttpStatusCode.PartialContent){
     var range=response.Content.Headers.ContentRange;
     if(range?.From!=size || range.Length!=file.Size || range.Unit!="bytes")throw new InvalidDataException("续传位置与文件记录不符。");
    }else size=0;
    using var input = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
    using var output = new FileStream(temporary, size==0?FileMode.Create:FileMode.Append, FileAccess.Write, FileShare.None, 81920, FileOptions.Asynchronous);
    long started=Environment.TickCount64,initialSize=size;
    var buffer = new byte[81920];
    while (true)
    {
     using var stall=CancellationTokenSource.CreateLinkedTokenSource(token);
     stall.CancelAfter(TimeSpan.FromSeconds(attempt==0?10:20));
     int read;
     try { read=await input.ReadAsync(buffer.AsMemory(),stall.Token).ConfigureAwait(false); }
     catch(OperationCanceledException) when(!token.IsCancellationRequested) { throw new IOException("资源传输超时。"); }
     if(read==0)break;
     if(transport==null)DownloadRate.Add(read); size += read;
     if (size > file.Size) throw new InvalidDataException("下载大小超过官方文件记录。");
     await output.WriteAsync(buffer.AsMemory(0, read), token).ConfigureAwait(false);
     if(size>reported){received?.Invoke(size-reported);reported=size;}
     long elapsed=Environment.TickCount64-started;
     if(attempt==0&&sources.Count>1&&elapsed>8000&&file.Size-size>262144&&size-initialSize<elapsed*48)
      throw new IOException("当前线路传输过慢，尝试备用来源。");
    }
   }
   if(size<file.Size)throw new IOException("资源传输提前结束。");
   if(size!=file.Size||!await VerifyAsync(temporary,hash,token).ConfigureAwait(false))
    throw new InvalidDataException("下载不完整或文件校验失败。");
   break;
   }
   catch(Exception e) when(!token.IsCancellationRequested && e is IOException or InvalidDataException or HttpRequestException or OperationCanceledException){
    if(attempt+1>=attempts)throw new IOException("下载重试失败："+file.Name+" · "+e.Message,e);
    size=File.Exists(temporary)?new FileInfo(temporary).Length:0;
    if(size>=file.Size||e is InvalidDataException||e is HttpRequestException {StatusCode:System.Net.HttpStatusCode.RequestedRangeNotSatisfiable})size=0;
    await Task.Delay(250<<Math.Min(3,attempt),token).ConfigureAwait(false);
   }
   token.ThrowIfCancellationRequested();
   File.Move(temporary, path, overwrite: true);
  }
  finally { File.Delete(temporary); }
 }

 static async Task<HttpResponseMessage> FetchAsync(Uri address,CancellationToken token,HttpClient? transport,long offset,bool pack,long? end=null)
 {
  for(var hop=0;hop<6;hop++)
  {
   bool allowed=pack?ModpackManifest.DownloadHost(address):address.Host is "cdn.modrinth.com" or "mediafilez.forgecdn.net" or "edge.forgecdn.net" or "media.forgecdn.net";
   if(address.Scheme!="https"||!address.IsDefaultPort||address.UserInfo.Length!=0||(!allowed&&!(hop==0&&address.Host=="mod.mcimirror.top")))throw new InvalidDataException("下载重定向地址不受支持。");
   using var request=new HttpRequestMessage(HttpMethod.Get,address);
   if(offset>0||end.HasValue)request.Headers.Range=new System.Net.Http.Headers.RangeHeaderValue(offset,end);
   using var headers=CancellationTokenSource.CreateLinkedTokenSource(token);
   headers.CancelAfter(TimeSpan.FromSeconds(12));
   var response=await (transport??Client).SendAsync(request,HttpCompletionOption.ResponseHeadersRead,headers.Token);
   if((int)response.StatusCode is not(301 or 302 or 303 or 307 or 308))return response;
   var next=response.Headers.Location;response.Dispose();if(next is null)throw new InvalidDataException("下载重定向缺少地址。");address=new Uri(address,next);
  }throw new InvalidDataException("下载重定向次数过多。");
 }
 internal static async Task<bool> VerifyAsync(string path, string hash, CancellationToken token)
 {
  using var file = File.OpenRead(path);
  return Convert.ToHexString(await (hash.Length==40 ? SHA1.HashDataAsync(file,token) : SHA512.HashDataAsync(file, token)).ConfigureAwait(false)).Equals(hash, StringComparison.OrdinalIgnoreCase);
 }

 internal static async Task ExportAsync(string source,string destination,CancellationToken token)
 {
  var target=Path.GetFullPath(destination);if(string.Equals(Path.GetFullPath(source),target,StringComparison.OrdinalIgnoreCase))return;
  var pending=Path.Combine(Path.GetDirectoryName(target)!,".dm-export-"+Guid.NewGuid().ToString("N"));
  try
  {
   using(var input=new FileStream(source,FileMode.Open,FileAccess.Read,FileShare.Read,81920,true))
   using(var output=new FileStream(pending,FileMode.CreateNew,FileAccess.Write,FileShare.None,81920,true))await input.CopyToAsync(output,token).ConfigureAwait(false);
   token.ThrowIfCancellationRequested();File.Move(pending,target,true);
  }finally{File.Delete(pending);}
 }

 static void EnsureDirectory(string path)
 {
  Directory.CreateDirectory(path);
  if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) throw new InvalidDataException("下载目录无法验证。");
 }
}
