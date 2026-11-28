using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.Sockets;

namespace DMLauncher;

internal sealed record InternetRoom(string Code, string Name, string HostToken, DateTimeOffset Expires);
internal sealed record InternetConnection(string Ticket, string GuestToken);
internal sealed record InternetPending(string Ticket);
internal sealed record InternetReady(bool Ready);
internal sealed record InternetRoomDetails(string Code, string Name, DateTimeOffset Expires, RoomEnvironment? Environment, IReadOnlyList<RoomModFile>? Mods);

internal sealed class InternetRoomClient : IDisposable
{
 readonly HttpClient http;
 readonly Uri service;
 internal InternetRoomClient(Uri service)
 {
  if (service.Scheme != "https" && !(service.Scheme == "http" && service.IsLoopback))
   throw new ArgumentException("联机服务需要 HTTPS 地址。");
  this.service = service;
  http = new HttpClient { BaseAddress = service, Timeout = TimeSpan.FromSeconds(15) };
 }

 internal async Task<InternetRoom> CreateAsync(string name, string credential, RoomEnvironment environment, IReadOnlyList<RoomModFile> mods, CancellationToken token)
 {
  using var request = new HttpRequestMessage(HttpMethod.Post, "/rooms") { Content = JsonContent.Create(new { Name = name, Environment = environment, Mods = mods }) };
  request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", credential);
  using var response = await http.SendAsync(request, token).ConfigureAwait(false);
  response.EnsureSuccessStatusCode();
  return await response.Content.ReadFromJsonAsync<InternetRoom>(token).ConfigureAwait(false)
   ?? throw new HttpRequestException("房间服务未返回房间。");
 }

 internal async Task<InternetRoomDetails> LookupAsync(string code, CancellationToken token)
 {
  if (code.Length != 8 || !code.All(char.IsAsciiDigit)) throw new ArgumentException("房间号应为八位数字。");
  var room = await http.GetFromJsonAsync<InternetRoomDetails>($"/rooms/{code}", token).ConfigureAwait(false);
  if (room?.Code != code || room.Environment is not { } environment || !environment.IsValid())
   throw new HttpRequestException("房间未提供有效的游戏环境。");
  return room;
 }

 internal async Task HostAsync(InternetRoom room, IPEndPoint game, CancellationToken token)
 {
  var active = new Dictionary<string, Task>();
  var observed = new HashSet<string>();
  using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(token);
  try
  {
   var nextHeartbeat = DateTimeOffset.MinValue;
   while (true)
   {
    token.ThrowIfCancellationRequested();
    if (DateTimeOffset.UtcNow >= nextHeartbeat)
    {
     using var heartbeat = Authorized(HttpMethod.Post, $"/rooms/{room.Code}/heartbeat", room.HostToken);
     using var response = await http.SendAsync(heartbeat, token).ConfigureAwait(false);
     response.EnsureSuccessStatusCode();
     nextHeartbeat = DateTimeOffset.UtcNow.AddSeconds(30);
    }
    using var request = Authorized(HttpMethod.Get, $"/rooms/{room.Code}/connections", room.HostToken);
    using var result = await http.SendAsync(request, token).ConfigureAwait(false);
    result.EnsureSuccessStatusCode();
    var pending = await result.Content.ReadFromJsonAsync<InternetPending[]>(token).ConfigureAwait(false) ?? [];
    foreach (var item in pending)
     if (observed.Add(item.Ticket)) active[item.Ticket] = HostConnection(item.Ticket, room.HostToken, game, lifetime.Token);
    foreach (var entry in active.Where(entry => entry.Value.IsCompleted).ToArray())
    {
     try { await entry.Value.ConfigureAwait(false); }
     catch (Exception ex) when (ex is HttpRequestException or System.Net.WebSockets.WebSocketException or SocketException or System.IO.IOException) { }
     active.Remove(entry.Key);
    }
    observed.IntersectWith(pending.Select(item => item.Ticket).Concat(active.Keys));
    await Task.Delay(500, token).ConfigureAwait(false);
   }
  }
  finally
  {
   lifetime.Cancel();
   try { await Task.WhenAll(active.Values).ConfigureAwait(false); }
   catch (Exception ex) when (ex is OperationCanceledException or HttpRequestException or System.Net.WebSockets.WebSocketException or SocketException or System.IO.IOException) { }
   try
   {
    using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(5));
    using var request = Authorized(HttpMethod.Delete, $"/rooms/{room.Code}", room.HostToken);
    using var response = await http.SendAsync(request, cleanup.Token).ConfigureAwait(false);
   }
   catch (Exception ex) when (ex is OperationCanceledException or HttpRequestException) { }
  }
 }

 async Task HostConnection(string ticket, string credential, IPEndPoint game, CancellationToken token)
 {
  using var connection = new TcpClient();
  await connection.ConnectAsync(game, token).ConfigureAwait(false);
  await RoomRelayTunnel.BridgeAsync(connection, Tunnel(ticket, "host"), credential, token).ConfigureAwait(false);
 }

 internal async Task JoinConnectionAsync(string code, TcpClient connection, CancellationToken token)
 {
  if (code.Length != 8 || !code.All(char.IsAsciiDigit)) throw new ArgumentException("房间号应为八位数字。");
  using var result = await http.PostAsync($"/rooms/{code}/connections", null, token).ConfigureAwait(false);
  result.EnsureSuccessStatusCode();
  var invite = await result.Content.ReadFromJsonAsync<InternetConnection>(token).ConfigureAwait(false)
   ?? throw new HttpRequestException("房间未返回连接凭证。");
  using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
  deadline.CancelAfter(TimeSpan.FromSeconds(50));
  while (true)
  {
   using var statusRequest = Authorized(HttpMethod.Get, $"/connections/{invite.Ticket}/ready", invite.GuestToken);
   using var status = await http.SendAsync(statusRequest, deadline.Token).ConfigureAwait(false);
   status.EnsureSuccessStatusCode();
   if ((await status.Content.ReadFromJsonAsync<InternetReady>(deadline.Token).ConfigureAwait(false))?.Ready == true) break;
   await Task.Delay(250, deadline.Token).ConfigureAwait(false);
  }
  await RoomRelayTunnel.BridgeAsync(connection, Tunnel(invite.Ticket, "guest"), invite.GuestToken, token).ConfigureAwait(false);
 }

 Uri Tunnel(string ticket, string side) => new UriBuilder(service)
 { Scheme = service.Scheme == "https" ? "wss" : "ws", Path = $"/tunnel/{ticket}/{side}", Query = "", Fragment = "" }.Uri;

 static HttpRequestMessage Authorized(HttpMethod method, string path, string credential)
 {
  var request = new HttpRequestMessage(method, path);
  request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", credential);
  return request;
 }
 public void Dispose() => http.Dispose();
}
