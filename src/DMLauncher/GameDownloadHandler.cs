using System.Collections.Concurrent;
using System.Net.Http;
using System.IO;

namespace DMLauncher;

internal sealed class GameDownloadHandler : HttpMessageHandler
{
 readonly HttpMessageInvoker transport;
 readonly HttpMessageInvoker mirrorTransport;

 internal GameDownloadHandler()
 {
  transport = new(CreateTransport(useProxy: true));
  mirrorTransport = new(CreateTransport(useProxy: false));
 }

 static SocketsHttpHandler CreateTransport(bool useProxy) => new()
 {
  MaxConnectionsPerServer = 32,
  ConnectTimeout = TimeSpan.FromSeconds(8),
  PooledConnectionLifetime = TimeSpan.FromMinutes(5),
  AllowAutoRedirect = true,
  UseProxy = useProxy
 };

 internal GameDownloadHandler(HttpMessageHandler handler) => mirrorTransport = transport = new(handler);
 readonly ConcurrentDictionary<string, bool> preferred = new();

 internal static Uri? Mirror(Uri source)
 {
  if (source.Scheme != "https" || !source.IsDefaultPort || source.UserInfo.Length != 0) return null;
  var prefix = source.Host switch
  {
   "resources.download.minecraft.net" => "/assets",
   "libraries.minecraft.net" or "maven.fabricmc.net" => "/maven",
   "meta.fabricmc.net" => "/fabric-meta",
   "piston-meta.mojang.com" or "launchermeta.mojang.com" or "piston-data.mojang.com" or "launcher.mojang.com" => "",
   _ => null
  };
  return prefix is null ? null : new Uri("https://bmclapi2.bangbang93.com" + prefix + source.PathAndQuery);
 }

 protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
 {
  var source = request.RequestUri;
  var mirror = source is null ? null : Mirror(source);
  if (mirror is null || request.Method != HttpMethod.Get || request.Headers.Authorization is not null
   || request.Content is not null) return await transport.SendAsync(request, token).ConfigureAwait(false);
  if (LauncherSettings.Active.DownloadMode is "Mirror" or "Official")
  {
   var preferMirror = LauncherSettings.Active.DownloadMode == "Mirror";
   try { return await Fetch(preferMirror ? mirror : source!, source!.Host, token).ConfigureAwait(false); }
   catch (Exception ex) when (!token.IsCancellationRequested && ex is HttpRequestException or TaskCanceledException)
   { return await Fetch(preferMirror ? source! : mirror, source!.Host, token).ConfigureAwait(false); }
  }
  if (preferred.TryGetValue(source!.Host, out var useMirror))
  {
   try { return await Fetch(useMirror ? mirror : source, source.Host, token).ConfigureAwait(false); }
   catch (Exception ex) when (!token.IsCancellationRequested && ex is HttpRequestException or TaskCanceledException)
   {
    preferred.TryRemove(source.Host, out _);
    return await Fetch(useMirror ? source : mirror, source.Host, token).ConfigureAwait(false);
   }
  }
  using var firstStop = CancellationTokenSource.CreateLinkedTokenSource(token);
  using var secondStop = CancellationTokenSource.CreateLinkedTokenSource(token);
  var officialTask = Fetch(source!, source!.Host, firstStop.Token);
  var mirrorTask = Fetch(mirror, source.Host, secondStop.Token);
  var first = await Task.WhenAny(officialTask, mirrorTask).ConfigureAwait(false);
  var second = first == officialTask ? mirrorTask : officialTask;
  try
  {
   var response = await first.ConfigureAwait(false);
   preferred[source!.Host] = first == mirrorTask;
   if (first == officialTask) secondStop.Cancel(); else firstStop.Cancel();
   _ = Discard(second);
   return response;
  }
  catch
  {
   var response = await second.ConfigureAwait(false);
   preferred[source!.Host] = second == mirrorTask;
   return response;
  }
 }

 async Task<HttpResponseMessage> Fetch(Uri address, string originalHost, CancellationToken token)
 {
  using var request = new HttpRequestMessage(HttpMethod.Get, address);
  var response = await (address.Host == "bmclapi2.bangbang93.com" ? mirrorTransport : transport)
   .SendAsync(request, token).ConfigureAwait(false);
  if (!response.IsSuccessStatusCode)
  {
   var status = response.StatusCode;
   response.Dispose();
   throw new HttpRequestException("下载源返回错误。", null, status);
  }
  try
  {
   var content = response.Content;
   var stream = await content.ReadAsStreamAsync(token).ConfigureAwait(false);
   // Compare delivery of actual bytes, rather than accepting the first headers.
   var prefix = new byte[16 * 1024];
   using var sampleDeadline = CancellationTokenSource.CreateLinkedTokenSource(token);
   sampleDeadline.CancelAfter(TimeSpan.FromSeconds(8));
   int length;
   try { length = await stream.ReadAtLeastAsync(prefix, prefix.Length, false, sampleDeadline.Token).ConfigureAwait(false); }
   catch (OperationCanceledException ex) when (!token.IsCancellationRequested)
   { throw new HttpRequestException("下载源传输过慢，正在切换。", ex); }
   catch (IOException ex) { throw new HttpRequestException("下载源传输中断，正在切换。", ex); }
   var buffered = new StreamContent(new DownloadStream(stream, prefix.AsMemory(0, length), content,
    () => preferred[originalHost] = address.Host != "bmclapi2.bangbang93.com"));
   foreach (var header in content.Headers) buffered.Headers.TryAddWithoutValidation(header.Key, header.Value);
   response.Content = buffered;
   return response;
  }
  catch { response.Dispose(); throw; }
 }

 static async Task Discard(Task<HttpResponseMessage> pending)
 {
  try { (await pending.ConfigureAwait(false)).Dispose(); }
  catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or IOException) { }
 }
 protected override void Dispose(bool disposing)
 {
  if (disposing) { transport.Dispose(); if (!ReferenceEquals(transport, mirrorTransport)) mirrorTransport.Dispose(); }
  base.Dispose(disposing);
 }

 sealed class DownloadStream(Stream source, ReadOnlyMemory<byte> prefix, HttpContent owner, Action stalled) : Stream
 {
  int position;
  public override bool CanRead => true;
  public override bool CanSeek => false;
  public override bool CanWrite => false;
  public override long Length => throw new NotSupportedException();
  public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
  public override int Read(byte[] buffer, int offset, int count) => ReadAsync(buffer.AsMemory(offset, count)).AsTask().GetAwaiter().GetResult();
  public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken token) => ReadAsync(buffer.AsMemory(offset, count), token).AsTask();
  public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken token = default)
  {
   token.ThrowIfCancellationRequested();
   if (buffer.Length == 0) return 0;
   if (position < prefix.Length)
   {
    var count = Math.Min(buffer.Length, prefix.Length - position);
    prefix.Slice(position, count).CopyTo(buffer);
    position += count; DownloadRate.Add(count);
    return count;
   }
   using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
   deadline.CancelAfter(TimeSpan.FromSeconds(8));
   try { int n=await source.ReadAsync(buffer, deadline.Token).ConfigureAwait(false); DownloadRate.Add(n); return n; }
   catch (OperationCanceledException ex) when (!token.IsCancellationRequested)
   {
    stalled();
    throw new HttpRequestException("下载连接停止传输，正在切换下载源。", ex);
   }
   catch (IOException) { stalled(); throw; }
  }
  public override void Flush() => throw new NotSupportedException();
  public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
  public override void SetLength(long value) => throw new NotSupportedException();
  public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
  protected override void Dispose(bool disposing) { if (disposing) owner.Dispose(); base.Dispose(disposing); }
 }
}
