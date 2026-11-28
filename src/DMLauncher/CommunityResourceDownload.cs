using System.IO;
using System.Net.Http;
using System.Security.Cryptography;

namespace DMLauncher;

internal static class CommunityResourceDownload
{
 const long MaxSize = 1024L * 1024 * 1024;
 static readonly HttpClient Client = new(new HttpClientHandler { AllowAutoRedirect = false })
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

 internal static async Task<string> SaveAsync(string data, CommunityVersionFile file, CancellationToken token)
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
  deadline.CancelAfter(TimeSpan.FromMinutes(8));
  try
  {
   try { await DownloadAsync(path, file, hash, deadline.Token).ConfigureAwait(false); }
   catch (Exception ex) when (!deadline.IsCancellationRequested && ex is IOException or HttpRequestException)
   { await DownloadAsync(path, file, hash, deadline.Token).ConfigureAwait(false); }
   return path;
  }
  catch (OperationCanceledException) when (!token.IsCancellationRequested)
  { throw new TimeoutException("资源下载超时。"); }
 }

 static async Task DownloadAsync(string path, CommunityVersionFile file, string hash, CancellationToken token)
 {
  var temporary = Path.Combine(Path.GetDirectoryName(path)!, $".pending-{Guid.NewGuid():N}");
  try
  {
   long size = 0;
   using (var response = await FetchAsync(file.Address, token).ConfigureAwait(false))
   {
    response.EnsureSuccessStatusCode();
    using var input = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
    using var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, FileOptions.Asynchronous);
    var buffer = new byte[81920];
    int read;
    while ((read = await input.ReadAsync(buffer.AsMemory(), token).ConfigureAwait(false)) > 0)
    {
     size += read;
     if (size > file.Size) throw new InvalidDataException("下载大小超过官方文件记录。");
     await output.WriteAsync(buffer.AsMemory(0, read), token).ConfigureAwait(false);
    }
   }
   if (size != file.Size || !await VerifyAsync(temporary, hash, token).ConfigureAwait(false))
    throw new InvalidDataException("下载不完整或文件校验失败。");
   token.ThrowIfCancellationRequested();
   File.Move(temporary, path, overwrite: true);
  }
  finally { File.Delete(temporary); }
 }

 static async Task<HttpResponseMessage> FetchAsync(Uri address,CancellationToken token)
 {
  for(var hop=0;hop<6;hop++)
  {
   if(address.Scheme!="https"||!address.IsDefaultPort||address.UserInfo.Length!=0||address.Host is not("cdn.modrinth.com" or "mediafilez.forgecdn.net" or "edge.forgecdn.net" or "media.forgecdn.net"))throw new InvalidDataException("下载重定向地址不受支持。");
   var response=await Client.GetAsync(address,HttpCompletionOption.ResponseHeadersRead,token);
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
