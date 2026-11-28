using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Security.Cryptography;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = 2 * 1024 * 1024);
PeerDirectory.Configure(builder.Services);
var app = builder.Build();
app.UseRateLimiter();
app.UseWebSockets(new WebSocketOptions { KeepAliveInterval = TimeSpan.FromSeconds(20) });
PeerDirectory.Map(app);
var pending = new ConcurrentDictionary<string, RelayPair>();
var secret = Environment.GetEnvironmentVariable("DM_RELAY_SECRET");
if (string.IsNullOrWhiteSpace(secret) || secret.Length < 32)
 throw new InvalidOperationException("Set DM_RELAY_SECRET to at least 32 random characters.");
app.MapGet("/health", () => Results.Ok(new { status = "ready" }));
var rooms = new ConcurrentDictionary<string, RelayRoom>();
var invitations = new ConcurrentDictionary<string, TunnelInvitation>();
app.MapPost("/rooms/{code}/connections", (string code) =>
{
 if (!rooms.TryGetValue(code, out var room) || room.Expires <= DateTimeOffset.UtcNow) return Results.NotFound();
 foreach (var entry in invitations)
  if (entry.Value.Expires <= DateTimeOffset.UtcNow) invitations.TryRemove(entry);
 if (invitations.Count >= 1024 || invitations.Values.Count(item => item.Code == code) >= 16)
  return Results.StatusCode(429);
 var ticket = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
 var guestToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
 invitations.TryAdd(ticket, new(code, guestToken, DateTimeOffset.UtcNow.AddSeconds(60)));
 return Results.Ok(new { Ticket = ticket, GuestToken = guestToken });
});
app.MapGet("/rooms/{code}/connections", (string code, HttpContext context) =>
{
 if (!rooms.TryGetValue(code, out var room) || room.Expires <= DateTimeOffset.UtcNow) return Results.NotFound();
 if (context.Request.Headers.Authorization.ToString() != "Bearer " + room.HostToken) return Results.Unauthorized();
 return Results.Ok(invitations.Where(item => item.Value.Code == code && item.Value.Expires > DateTimeOffset.UtcNow)
  .Select(item => new { Ticket = item.Key }).ToArray());
});
app.MapGet("/connections/{ticket}/ready", (string ticket, HttpContext context) =>
{
 if (!invitations.TryGetValue(ticket, out var invitation) || invitation.Expires <= DateTimeOffset.UtcNow
  || !rooms.TryGetValue(invitation.Code, out var room) || room.Expires <= DateTimeOffset.UtcNow)
  return Results.NotFound();
 if (context.Request.Headers.Authorization.ToString() != "Bearer " + invitation.GuestToken) return Results.Unauthorized();
 return Results.Ok(new { Ready = pending.ContainsKey(ticket) });
});
app.MapPost("/rooms", async (HttpContext context) =>
{
 if (context.Request.Headers.Authorization.ToString() != "Bearer " + secret)
  return Results.Unauthorized();
 var request = await context.Request.ReadFromJsonAsync<RoomRequest>(context.RequestAborted);
 if (request is null || string.IsNullOrWhiteSpace(request.Name) || request.Name.Length > 40
  || request.Environment is not { ValueKind: System.Text.Json.JsonValueKind.Object } environment
  || environment.GetRawText().Length > 65536
  || request.Mods is not { ValueKind: System.Text.Json.JsonValueKind.Array } manifest
  || manifest.GetArrayLength() > 2048)
  return Results.BadRequest();
 foreach (var entry in rooms)
  if (entry.Value.Expires <= DateTimeOffset.UtcNow) rooms.TryRemove(entry);
 if (rooms.Count >= 1024) return Results.StatusCode(503);
 for (var attempt = 0; attempt < 10; attempt++)
 {
  var code = RandomNumberGenerator.GetInt32(10_000_000, 100_000_000).ToString(System.Globalization.CultureInfo.InvariantCulture);
  var room = new RelayRoom(code, request.Name.Trim(), Convert.ToHexString(RandomNumberGenerator.GetBytes(32)),
   DateTimeOffset.UtcNow.AddMinutes(2), request.Environment, request.Mods);
  if (rooms.TryAdd(code, room)) return Results.Ok(room);
 }
 return Results.StatusCode(503);
});
app.MapGet("/rooms/{code}", (string code) =>
{
 if (!rooms.TryGetValue(code, out var room) || room.Expires <= DateTimeOffset.UtcNow)
  return Results.NotFound();
 return Results.Ok(new { room.Code, room.Name, room.Expires, room.Environment, room.Mods });
});
app.MapPost("/rooms/{code}/heartbeat", (string code, HttpContext context) =>
{
 if (!rooms.TryGetValue(code, out var room) || room.Expires <= DateTimeOffset.UtcNow) return Results.NotFound();
 if (context.Request.Headers.Authorization.ToString() != "Bearer " + room.HostToken) return Results.Unauthorized();
 return rooms.TryUpdate(code, room with { Expires = DateTimeOffset.UtcNow.AddMinutes(2) }, room)
  ? Results.Ok() : Results.Conflict();
});
app.MapDelete("/rooms/{code}", (string code, HttpContext context) =>
{
 if (!rooms.TryGetValue(code, out var room)) return Results.NotFound();
 if (context.Request.Headers.Authorization.ToString() != "Bearer " + room.HostToken) return Results.Unauthorized();
 return rooms.TryRemove(new KeyValuePair<string, RelayRoom>(code, room)) ? Results.Ok() : Results.Conflict();
});
app.Map("/tunnel/{ticket}/{side}", async context =>
{
 var ticket = context.Request.RouteValues["ticket"]?.ToString();
 var side = context.Request.RouteValues["side"]?.ToString();
 if (ticket is not { Length: 64 } || !ticket.All(char.IsAsciiHexDigit)
  || side is not ("host" or "guest") || !context.WebSockets.IsWebSocketRequest)
 { context.Response.StatusCode = 400; return; }
 if (!invitations.TryGetValue(ticket, out var invitation) || invitation.Expires <= DateTimeOffset.UtcNow
  || !rooms.TryGetValue(invitation.Code, out var owningRoom) || owningRoom.Expires <= DateTimeOffset.UtcNow)
 { context.Response.StatusCode = 404; return; }
 var provided = System.Text.Encoding.UTF8.GetBytes(context.Request.Headers.Authorization.ToString());
 var expected = System.Text.Encoding.UTF8.GetBytes("Bearer " + (side == "host" ? owningRoom.HostToken : invitation.GuestToken));
 if (!CryptographicOperations.FixedTimeEquals(provided, expected))
 { context.Response.StatusCode = 401; return; }
 using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(context.RequestAborted);
 lifetime.CancelAfter(TimeSpan.FromHours(12));
 if (side == "host")
 {
  var pair = new RelayPair();
  if (pending.Count >= 1024 || !pending.TryAdd(ticket, pair))
  { context.Response.StatusCode = 409; return; }
  try
  {
   using var host = await context.WebSockets.AcceptWebSocketAsync();
   using var deadline = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
   deadline.CancelAfter(TimeSpan.FromSeconds(60));
   var guest = await pair.Guest.Task.WaitAsync(deadline.Token);
   var outgoing = Copy(host, guest, lifetime.Token);
   var incoming = Copy(guest, host, lifetime.Token);
   await Task.WhenAny(outgoing, incoming);
   lifetime.Cancel();
   try { await Task.WhenAll(outgoing, incoming); }
   catch (Exception ex) when (ex is OperationCanceledException or WebSocketException) { }
  }
  catch (Exception ex) when (ex is OperationCanceledException or WebSocketException) { }
  finally
  {
   ((ICollection<KeyValuePair<string, RelayPair>>)pending).Remove(new(ticket, pair));
   pair.Guest.TrySetCanceled();
   pair.Finished.TrySetResult();
   invitations.TryRemove(ticket, out _);
  }
 }
 else
 {
  if (!pending.TryGetValue(ticket, out var pair) || Interlocked.CompareExchange(ref pair.Claimed, 1, 0) != 0)
  { context.Response.StatusCode = 404; return; }
  using var guest = await context.WebSockets.AcceptWebSocketAsync();
  if (!pair.Guest.TrySetResult(guest)) return;
  try
  {
   await pair.Finished.Task.WaitAsync(lifetime.Token);
  }
  catch (OperationCanceledException) { }
 }
});
app.Run();

static async Task Copy(WebSocket source, WebSocket destination, CancellationToken token)
{
 var buffer = new byte[65536];
 while (true)
 {
  var received = await source.ReceiveAsync(buffer.AsMemory(), token);
  if (received.MessageType == WebSocketMessageType.Close)
  {
   await destination.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "", token);
   return;
  }
  if (received.MessageType != WebSocketMessageType.Binary)
   throw new WebSocketException("Only binary tunnel traffic is supported.");
  await destination.SendAsync(buffer.AsMemory(0, received.Count), WebSocketMessageType.Binary, received.EndOfMessage, token);
 }
}

sealed class RelayPair
{
 public readonly TaskCompletionSource<WebSocket> Guest = new(TaskCreationOptions.RunContinuationsAsynchronously);
 public readonly TaskCompletionSource Finished = new(TaskCreationOptions.RunContinuationsAsynchronously);
 public int Claimed;
}

sealed record RoomRequest(string Name, System.Text.Json.JsonElement? Environment, System.Text.Json.JsonElement? Mods);
sealed record RelayRoom(string Code, string Name, string HostToken, DateTimeOffset Expires, System.Text.Json.JsonElement? Environment, System.Text.Json.JsonElement? Mods);
sealed record TunnelInvitation(string Code, string GuestToken, DateTimeOffset Expires);

