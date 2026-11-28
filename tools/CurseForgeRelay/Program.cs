using System.Text.Json;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Caching.Memory;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddMemoryCache();
builder.Services.AddHttpClient("CurseForge", client =>
{
 client.BaseAddress = new Uri("https://api.curseforge.com/");
 client.Timeout = TimeSpan.FromSeconds(12);
}).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })
 .RedactLoggedHeaders(["x-api-key"]);
builder.Services.AddRateLimiter(options =>
{
 options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
 options.AddFixedWindowLimiter("search", limiter =>
 {
  limiter.PermitLimit = 60;
  limiter.Window = TimeSpan.FromMinutes(1);
  limiter.QueueLimit = 0;
 });
});

var app = builder.Build();
app.UseRateLimiter();
app.MapGet("/v1/curseforge/search", async (string category, string? query, string? version, string? loader,
 IConfiguration config, IHttpClientFactory clients, IMemoryCache cache, CancellationToken token) =>
{
 var categorySlug = category switch
 {
  "Mod" => "mc-mods", "整合包" => "modpacks", "数据包" => "data-packs", "资源包" => "texture-packs", "光影包" => "shaders", _ => null
 };
 var loaderType = loader switch
 {
  "Forge" => 1, "Fabric" => 4, "Quilt" => 5, "NeoForge" => 6, null or "" or "不限" or "原版" => 0, _ => -1
 };
 if (categorySlug is null || query?.Length > 256 || version?.Length > 80 || loaderType < 0
  || (version is not null && version.Any(char.IsControl)) || query?.Any(char.IsControl) == true)
  return Results.BadRequest();
 var key = config["DM_CURSEFORGE_API_KEY"];
 if (string.IsNullOrWhiteSpace(key)) return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);

 try
 {
  using var client = clients.CreateClient("CurseForge");
  using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
  deadline.CancelAfter(TimeSpan.FromSeconds(18));
  var work = deadline.Token;
  var classes = await cache.GetOrCreateAsync("minecraft-classes", async entry =>
  {
   entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(6);
   using var json = await QueryAsync(client, key, "v1/categories?gameId=432&classesOnly=true", work);
   return json.RootElement.GetProperty("data").EnumerateArray()
    .Where(item => item.TryGetProperty("isClass", out var isClass) && isClass.ValueKind == JsonValueKind.True)
    .ToDictionary(item => item.GetProperty("slug").GetString()!, item => item.GetProperty("id").GetInt32(), StringComparer.OrdinalIgnoreCase);
  });
  if (classes is null || !classes.TryGetValue(categorySlug, out var classId)) return Results.StatusCode(StatusCodes.Status502BadGateway);

  var path = $"v1/mods/search?gameId=432&classId={classId}&pageSize=20&index=0";
  if (!string.IsNullOrWhiteSpace(query)) path += "&searchFilter=" + Uri.EscapeDataString(query.Trim());
  if (!string.IsNullOrWhiteSpace(version) && version != "不限") path += "&gameVersion=" + Uri.EscapeDataString(version);
  if (loaderType > 0 && category is "Mod" or "整合包") path += "&modLoaderType=" + loaderType;
  using var result = await QueryAsync(client, key, path, work);
  var root = result.RootElement;
  var items = new List<object>();
  foreach (var item in root.GetProperty("data").EnumerateArray().Take(20))
  {
   var title = item.GetProperty("name").GetString();
   var summary = item.GetProperty("summary").GetString();
   var link = item.GetProperty("links").GetProperty("websiteUrl").GetString();
   if (string.IsNullOrWhiteSpace(title) || !Uri.TryCreate(link, UriKind.Absolute, out var address)
    || address.Scheme != "https" || address.Host is not ("www.curseforge.com" or "curseforge.com")
    || !address.IsDefaultPort || address.UserInfo.Length != 0 || !address.AbsolutePath.StartsWith("/minecraft/", StringComparison.Ordinal)) continue;
   var author = item.GetProperty("authors").EnumerateArray().FirstOrDefault();
   items.Add(new { title, author = author.ValueKind == JsonValueKind.Object ? author.GetProperty("name").GetString() : "", description = summary, address });
  }
  var total = root.GetProperty("pagination").GetProperty("totalCount").GetInt32();
  return Results.Ok(new { items, total = Math.Max(total, items.Count) });
 }
 catch (OperationCanceledException) when (token.IsCancellationRequested)
 { return Results.StatusCode(499); }
 catch (Exception ex) when (ex is HttpRequestException or IOException or InvalidDataException or JsonException
  or OperationCanceledException or InvalidOperationException or KeyNotFoundException or ArgumentException or FormatException)
 { return Results.StatusCode(StatusCodes.Status502BadGateway); }
}).RequireRateLimiting("search");
app.Run();

static async Task<JsonDocument> QueryAsync(HttpClient client, string key, string route, CancellationToken token)
{
 using var request = new HttpRequestMessage(HttpMethod.Get, route);
 request.Headers.Add("x-api-key", key);
 using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token);
 response.EnsureSuccessStatusCode();
 using var content = await response.Content.ReadAsStreamAsync(token);
 var buffer = new byte[2 * 1024 * 1024 + 1];
 var length = await content.ReadAtLeastAsync(buffer, buffer.Length, false, token);
 if (length == buffer.Length) throw new InvalidDataException("CurseForge response exceeded the limit.");
 return JsonDocument.Parse(buffer.AsMemory(0, length));
}
