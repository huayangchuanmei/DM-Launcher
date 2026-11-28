using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

internal static class PeerDirectory
{
 internal sealed record Registration(string Invitation, string Password);
 internal sealed record Access(string Password);
 private sealed record Entry(string Invitation, byte[] Verifier, byte[] Salt, string Owner, DateTimeOffset Expires);
 internal static void Configure(IServiceCollection services) => services.AddRateLimiter(options =>
 {
  options.RejectionStatusCode = 429;
  options.AddPolicy("peer-directory", context => RateLimitPartition.GetFixedWindowLimiter(
   context.Connection.RemoteIpAddress?.ToString() ?? "local",
   _ => new FixedWindowRateLimiterOptions { PermitLimit = 30, Window = TimeSpan.FromMinutes(1) }));
 });
 internal static void Map(WebApplication app)
 {
  var rooms = new ConcurrentDictionary<string, Entry>();
  var group = app.MapGroup("/peer-rooms");
  group.MapPost("", (Registration request) =>
  {
   if (request.Invitation is not { Length: > 8 and <= 16384 } || !request.Invitation.StartsWith("DMJOIN1.") ||
       request.Password is null or { Length: > 128 }) return Results.BadRequest();
   foreach (var item in rooms)
    if (item.Value.Expires <= DateTimeOffset.UtcNow) rooms.TryRemove(item);
   if (rooms.Count >= 4096) return Results.StatusCode(503);
   var salt = RandomNumberGenerator.GetBytes(16);
   var room = new Entry(request.Invitation, Verify(request.Password,salt), salt, Convert.ToHexString(RandomNumberGenerator.GetBytes(32)), DateTimeOffset.UtcNow.AddMinutes(2));
   string code;
   do { code = RandomNumberGenerator.GetInt32(10000000,100000000).ToString(); } while (!rooms.TryAdd(code,room));
   return Results.Ok(new { code, room.Owner });
  });
  group.MapPost("/{code}/resolve", (string code, Access request) =>
  {
   if (!rooms.TryGetValue(code,out var room) || room.Expires <= DateTimeOffset.UtcNow) return Results.NotFound();
   if (request.Password is null or { Length: > 128 } || !CryptographicOperations.FixedTimeEquals(room.Verifier,Verify(request.Password,room.Salt))) return Results.Unauthorized();
   return Results.Ok(room.Invitation);
  });
  group.MapMethods("/{code}",new[]{"PUT","DELETE"},(string code,HttpContext context) =>
  {
   if (!rooms.TryGetValue(code,out var room) || room.Expires <= DateTimeOffset.UtcNow) return Results.NotFound();
   if (context.Request.Headers.Authorization.ToString() != "Bearer "+room.Owner) return Results.Unauthorized();
   if (HttpMethods.IsDelete(context.Request.Method)) rooms.TryRemove(new KeyValuePair<string,Entry>(code,room));
   else rooms.TryUpdate(code,room with {Expires=DateTimeOffset.UtcNow.AddMinutes(2)},room);
   return Results.NoContent();
  });
 }
 static byte[] Verify(string password,byte[] salt) => Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(password),salt,100000,HashAlgorithmName.SHA256,32);
}
