using System.IO;
using System.Net.Sockets;
using System.Net.WebSockets;

namespace DMLauncher;

internal static class RoomRelayTunnel
{
 internal static async Task BridgeAsync(TcpClient connection, Uri address, string credential, CancellationToken token)
 {
  if (address.Scheme != "wss" && !(address.Scheme == "ws" && address.IsLoopback))
   throw new ArgumentException("中继连接需要加密地址。", nameof(address));
  using var socket = new ClientWebSocket();
  socket.Options.SetRequestHeader("Authorization", "Bearer " + credential);
  socket.Options.KeepAliveInterval = TimeSpan.FromSeconds(20);
  using var operation = CancellationTokenSource.CreateLinkedTokenSource(token);
  await socket.ConnectAsync(address, operation.Token).ConfigureAwait(false);
  var stream = connection.GetStream();
  var upload = Upload(stream, socket, operation.Token);
  var download = Download(socket, stream, operation.Token);
  await Task.WhenAny(upload, download).ConfigureAwait(false);
  operation.Cancel();
  socket.Abort();
  try { await Task.WhenAll(upload, download).ConfigureAwait(false); }
  catch (OperationCanceledException) when (!token.IsCancellationRequested) { }
  catch (WebSocketException) when (upload.IsCompletedSuccessfully || download.IsCompletedSuccessfully || token.IsCancellationRequested) { }
  token.ThrowIfCancellationRequested();
 }

 static async Task Upload(Stream stream, WebSocket socket, CancellationToken token)
 {
  var buffer = new byte[65536];
  while (true)
  {
   var count = await stream.ReadAsync(buffer, token).ConfigureAwait(false);
   if (count == 0) return;
   await socket.SendAsync(buffer.AsMemory(0, count), WebSocketMessageType.Binary, true, token).ConfigureAwait(false);
  }
 }

 static async Task Download(WebSocket socket, Stream stream, CancellationToken token)
 {
  var buffer = new byte[65536];
  while (true)
  {
   var result = await socket.ReceiveAsync(buffer.AsMemory(), token).ConfigureAwait(false);
   if (result.MessageType == WebSocketMessageType.Close) return;
   if (result.MessageType != WebSocketMessageType.Binary) throw new InvalidDataException("中继数据格式无效。");
   await stream.WriteAsync(buffer.AsMemory(0, result.Count), token).ConfigureAwait(false);
  }
 }
}
