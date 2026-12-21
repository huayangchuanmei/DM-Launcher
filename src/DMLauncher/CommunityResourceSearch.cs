using System.IO;
using System.Net.Http;
using System.Text.Json;

namespace DMLauncher;

internal sealed record CommunityResource(string Title, string Author, string Description, Uri Address, string Source = "Modrinth")
{
 internal string? ExternalId { get; init; }
 internal string? IconAddress { get; init; }
 internal long Downloads { get; init; }
 internal DateTimeOffset? Updated { get; init; }
 internal IReadOnlyList<string> Tags { get; init; } = [];
}
internal sealed record CommunitySearchResult(IReadOnlyList<CommunityResource> Items, int Total);
internal sealed record CommunityVersionFile(string Name, long Size, Uri Address, bool Primary, string? Hash);
internal sealed record CommunityDependency(string Type, string? ProjectId, string? VersionId, string? FileName)
{
 public string Label => Type switch { "required" => "必需", "optional" => "可选", "incompatible" => "不兼容", "embedded" => "内嵌", _ => "未标注" };
 public Uri? ProjectAddress => ProjectId is null ? null : new Uri("https://modrinth.com/project/" + ProjectId);
}
internal sealed record CommunityDependencyCheck(CommunityDependency Dependency, string Name, string Status,
 CommunityVersionFile? Download = null, CommunityVersion? InstallVersion = null);
internal sealed record CommunityVersion(string Number, string Channel, IReadOnlyList<string> GameVersions, IReadOnlyList<string> Loaders,
 IReadOnlyList<CommunityVersionFile> Files, int RequiredDependencies, int OptionalDependencies, int IncompatibleDependencies)
{
 internal IReadOnlyList<CommunityDependency> Dependencies { get; init; } = [];
 internal string? DisplayName {get;init;}
 internal long Downloads { get; init; }
 internal DateTimeOffset? Updated { get; init; }
 internal string? Id { get; init; }
 internal string? ProjectId { get; init; }
 public string Label => $"{Number} · {Channel}";
 public override string ToString() => Label;
}

internal static class CommunityResourceSearch
{
 static readonly HttpClient Client = new(new HttpClientHandler { AllowAutoRedirect = false })
 {
  Timeout = TimeSpan.FromSeconds(20),
  DefaultRequestHeaders = { UserAgent = { new("DMLauncher", "1.0") } }
 };

 internal static async Task<CommunitySearchResult> SearchModrinthAsync(string category, string query, string? version,
  string? loader, CancellationToken token, int offset = 0, string? tag = null)
 {
  var type = category switch
  {
   "Mod" => "mod", "整合包" => "modpack", "数据包" => "datapack", "资源包" => "resourcepack", "光影包" => "shader",
   _ => throw new ArgumentOutOfRangeException(nameof(category))
  };
  var facets = new List<string[]> { new[] { "project_type:" + type } };
  if (!string.IsNullOrEmpty(version) && version != "不限") facets.Add(["versions:" + version]);
  if (category is "Mod" or "整合包" && !string.IsNullOrEmpty(loader) && loader != "不限")
   facets.Add(["categories:" + (loader == "原版" ? "vanilla" : loader.ToLowerInvariant())]);
  if (!string.IsNullOrEmpty(tag)) facets.Add(["categories:"+tag]);
  var filters = Uri.EscapeDataString(JsonSerializer.Serialize(facets));
  var url = $"https://api.modrinth.com/v2/search?query={Uri.EscapeDataString(query.Trim())}&facets={filters}&limit=15&offset={Math.Max(0, offset)}";
  using var json = await ReadSearchAsync(new Uri(url), token).ConfigureAwait(false);
  var root = json.RootElement;
  var hits = Property(root, "hits");
  var total = Property(root, "total_hits");
  if (hits.ValueKind != JsonValueKind.Array || total.ValueKind != JsonValueKind.Number || !total.TryGetInt32(out var matched) || matched < 0)
   throw new InvalidDataException("Modrinth 返回的搜索结果无效。");
  var projects = new List<CommunityResource>();
  foreach (var hit in hits.EnumerateArray())
  {
   var id = Text(hit, "project_id");
   var title = Text(hit, "title");
   if (id is not { Length: 8 } || !id.All(char.IsAsciiLetterOrDigit) || string.IsNullOrWhiteSpace(title)) continue;
   var address = new Uri("https://modrinth.com/project/" + id);
   DateTimeOffset.TryParse(Text(hit, "date_modified"), out var modified);
   var downloads = Property(hit, "downloads").TryGetInt64(out var count) ? count : 0;
   projects.Add(new(title, Text(hit, "author") ?? "", Text(hit, "description") ?? "", address)
   { IconAddress=Text(hit,"icon_url"), Downloads=downloads, Updated=modified == default ? null : modified, Tags=Entries(hit,"categories").Where(x=>x.ValueKind==JsonValueKind.String).Select(x=>x.GetString()!).ToArray() });
  }
  return new(projects, matched);
 }

 internal static async Task<CommunityResource> DependencyProjectAsync(CommunityDependency dependency, CancellationToken token)
 {
  var id = ResourceId(dependency.ProjectId);
  if(id is null && ResourceId(dependency.VersionId) is {} version)
  {
   using var record=await ReadSearchAsync(new Uri("https://api.modrinth.com/v2/version/"+version),token);
   id=ResourceId(Text(record.RootElement,"project_id"));
  }
  if(id is null)throw new InvalidDataException("前置资源缺少项目标识。");
  using var json=await ReadSearchAsync(new Uri("https://api.modrinth.com/v2/project/"+id),token);
  var root=json.RootElement;
  DateTimeOffset.TryParse(Text(root,"updated"),out var updated);
  var value=Property(root,"downloads");
  return new CommunityResource(Text(root,"title")??id,"",Text(root,"description")??"",new Uri("https://modrinth.com/project/"+id))
  {IconAddress=Text(root,"icon_url"),Downloads=value.ValueKind==JsonValueKind.Number?value.GetInt64():0,Updated=updated==default?null:updated};
 }

 internal static Uri? CurseForgeRelay()
 {
  var configured = Environment.GetEnvironmentVariable("DM_CURSEFORGE_RELAY_URL") ?? LauncherSettings.Active.CurseForgeRelay;
  if (!Uri.TryCreate(configured, UriKind.Absolute, out var uri) || uri.UserInfo.Length != 0
   || uri.Query.Length != 0 || uri.Fragment.Length != 0) return null;
  return uri.Scheme == "https" || (uri.Scheme == "http" && uri.IsLoopback) ? uri : null;
 }

 internal static async Task<CommunityVersion> ShaderRelease(string slug,GameInstance game,bool pack,CancellationToken token)
 {
  using var doc=await ReadSearchAsync(new Uri("https://api.modrinth.com/v2/project/"+slug),token,8388608);
  var id=ResourceId(Text(doc.RootElement,"id"))??throw new InvalidDataException("无效的光影项目");
  var project=new CommunityResource(slug,"","",new Uri("https://modrinth.com/"+(pack?"shader/":"mod/")+id));
  var versions=await ModrinthVersionsAsync(project,game.Version,pack?null:game.Loader,token);
  return versions.FirstOrDefault(v=>v.GameVersions.Contains(game.Version)&&v.Files.Count>0&&(pack||v.Loaders.Contains(game.Loader,StringComparer.OrdinalIgnoreCase)))
    ??throw new InvalidDataException("当前版本没有兼容的 "+slug);
 }
 internal static async Task<IReadOnlyList<CommunityVersion>> ModrinthVersionsAsync(CommunityResource project, string? version,
  string? loader, CancellationToken token)
 {
  var id = project.Address.Segments.LastOrDefault();
  if (project.Source != "Modrinth" || project.Address.Host != "modrinth.com"
   || id is not { Length: 8 } || !id.All(char.IsAsciiLetterOrDigit))
   throw new InvalidDataException("Modrinth 项目标识无效。");
  var endpoint = $"https://api.modrinth.com/v2/project/{id}/version?include_changelog=false";
  if (version is not null and not ("" or "不限"))
   endpoint += "&game_versions=" + Uri.EscapeDataString(JsonSerializer.Serialize(new[] { version }));
  if (loader is not null and not ("" or "不限"))
  {
   var loaderId = loader == "原版" ? "vanilla" : loader.ToLowerInvariant();
   endpoint += "&loaders=" + Uri.EscapeDataString(JsonSerializer.Serialize(new[] { loaderId }));
  }
  using var document = await ReadSearchAsync(new Uri(endpoint), token, 8 * 1024 * 1024).ConfigureAwait(false);
  if (document.RootElement.ValueKind != JsonValueKind.Array) throw new InvalidDataException("Modrinth 版本列表格式无效。");
  var versions = new List<CommunityVersion>();
  foreach (var entry in document.RootElement.EnumerateArray())
   if (ReadModrinthVersion(entry, id) is { } item) versions.Add(item);
  return versions;
 }

 internal static CommunityVersion ParseModrinthVersionJson(string json,string project)
 {
  using var document=JsonDocument.Parse(json);
  return ReadModrinthVersion(document.RootElement,project)??throw new InvalidDataException("Modrinth 版本记录无效。");
 }
 static string DependencyType(JsonElement dependency)
 {
  var type=Property(dependency,"dependency_type");
  if(type.ValueKind==JsonValueKind.String)return type.GetString()??"";
  if(type.ValueKind==JsonValueKind.Number&&type.TryGetInt32(out var code))return code switch{1=>"required",2=>"optional",3=>"incompatible",4=>"embedded",_=>"unknown"};
  return "unknown";
 }

 static CommunityVersion? ReadModrinthVersion(JsonElement entry, string project)
 {
  var number = Text(entry, "version_number");
  if (Text(entry, "project_id") != project || string.IsNullOrWhiteSpace(number)) return null;
  var channel = Text(entry, "version_type") switch { "release" => "正式", "beta" => "测试", "alpha" => "早期", _ => "未标注" };
  var files = Entries(entry, "files").Select(file => ReadModrinthFile(file, project)).OfType<CommunityVersionFile>()
   .OrderByDescending(file => file.Primary).ToArray();
  var dependencies = Entries(entry, "dependencies").Select(item => new CommunityDependency(
   DependencyType(item), ResourceId(Text(item, "project_id")),
   ResourceId(Text(item, "version_id")), Text(item, "file_name"))).ToArray();
  DateTimeOffset.TryParse(Text(entry, "date_published"), out var published);
  var downloadElement = Property(entry, "downloads");
  var downloads = downloadElement.ValueKind == JsonValueKind.Number && downloadElement.TryGetInt64(out var count) ? count : 0;
  return new(number, channel,
   Entries(entry, "game_versions").Where(value => value.ValueKind == JsonValueKind.String).Select(value => value.GetString()!).ToArray(),
   Entries(entry, "loaders").Where(value => value.ValueKind == JsonValueKind.String).Select(value => value.GetString()!).ToArray(),
   files, dependencies.Count(item => item.Type == "required"),
   dependencies.Count(item => item.Type == "optional"), dependencies.Count(item => item.Type == "incompatible"))
  { DisplayName=Text(entry,"name"), Downloads=downloads, Updated=published == default ? null : published,
    Dependencies = dependencies, Id = ResourceId(Text(entry, "id")), ProjectId = project };
 }

 internal static async Task<CommunityVersion> ResolveDependencyAsync(CommunityDependency dependency, GameInstance target, CancellationToken token)
 {
  if (ResourceId(dependency.VersionId) is { } versionId)
  {
   using var document = await ReadSearchAsync(new Uri($"https://api.modrinth.com/v2/version/{versionId}"), token, 8 * 1024 * 1024).ConfigureAwait(false);
   var project = ResourceId(Text(document.RootElement, "project_id"));
   if (project is null || dependency.ProjectId is not null && dependency.ProjectId != project
    || ReadModrinthVersion(document.RootElement, project) is not { } found) throw new InvalidDataException("依赖版本记录不一致。");
   return found;
  }
  if (ResourceId(dependency.ProjectId) is not { } projectId) throw new InvalidDataException("依赖缺少项目或版本信息，无法自动安装。");
  var resource = new CommunityResource(projectId, "", "", new Uri("https://modrinth.com/project/" + projectId));
  return (await ModrinthVersionsAsync(resource, target.Version, target.Loader, token).ConfigureAwait(false))
   .FirstOrDefault(version => version.Files.FirstOrDefault() is { } file && CommunityResourceInstall.CanInstall("Mod",
    version with { RequiredDependencies = 0, IncompatibleDependencies = 0 }, file, target))
   ?? throw new InvalidDataException("未找到适合此游戏版本和加载器的必需依赖：" + projectId);
 }

 internal static async Task<IReadOnlyList<(CommunityVersion Version, LocalModFile File)>> InstalledModrinthVersionsAsync(GameInstance target, CancellationToken token)
 {
  return await IdentifyModrinthFilesAsync(LocalModCatalog.Read(InstancePaths.Game(target)),token).ConfigureAwait(false);
 }
 internal static async Task<IReadOnlyList<(CommunityVersion Version, LocalModFile File)>> IdentifyModrinthFilesAsync(IReadOnlyList<LocalModFile> paths, CancellationToken token)
 {
  if (paths.Count == 0) return [];
  if (paths.Count > 2048) throw new InvalidDataException("实例中的模组过多，无法自动检查依赖。");
  var hashes = new Dictionary<string, LocalModFile>(StringComparer.OrdinalIgnoreCase);
  foreach (var path in paths)
  {
   using var stream = File.OpenRead(path.FullPath);
   hashes[Convert.ToHexString(await System.Security.Cryptography.SHA512.HashDataAsync(stream, token).ConfigureAwait(false)).ToLowerInvariant()] = path;
  }
  using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.modrinth.com/v2/version_files")
   { Content = System.Net.Http.Json.JsonContent.Create(new { hashes = hashes.Keys, algorithm = "sha512" }) };
  using var response = await Client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false);
  response.EnsureSuccessStatusCode();
  using var content = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
  var bytes = new byte[8 * 1024 * 1024 + 1];
  var length = await content.ReadAtLeastAsync(bytes, bytes.Length, false, token).ConfigureAwait(false);
  if (length == bytes.Length) throw new InvalidDataException("模组识别结果过大。");
  using var json = JsonDocument.Parse(bytes.AsMemory(0, length));
  var found = new List<(CommunityVersion, LocalModFile)>();
  foreach (var item in json.RootElement.EnumerateObject())
   if (hashes.TryGetValue(item.Name, out var path) && ResourceId(Text(item.Value, "project_id")) is { } project
    && ReadModrinthVersion(item.Value, project) is { } version) found.Add((version, path));
  return found;
 }

 internal static async Task<IReadOnlyList<CommunityDependencyCheck>> CheckModrinthDependenciesAsync(
  IReadOnlyList<CommunityDependency> dependencies, GameInstance target, CancellationToken token)
 {
  var ids = dependencies.Where(item => item.Type != "embedded").Select(item => ResourceId(item.VersionId)).OfType<string>()
   .Distinct(StringComparer.Ordinal).Take(50).ToArray();
  var remote = new Dictionary<string, (string? Project, string? Name, string? Hash, CommunityVersionFile? Download, CommunityVersion? Install)>(StringComparer.Ordinal);
  if (ids.Length > 0)
  {
   var query = Uri.EscapeDataString(JsonSerializer.Serialize(ids));
   using var json = await ReadSearchAsync(new Uri($"https://api.modrinth.com/v2/versions?ids={query}"), token, 8 * 1024 * 1024).ConfigureAwait(false);
   if (json.RootElement.ValueKind != JsonValueKind.Array) throw new InvalidDataException("依赖版本列表无效。");
   foreach (var entry in json.RootElement.EnumerateArray())
   {
    var id = Text(entry, "id");
    if (id is null || !ids.Contains(id, StringComparer.Ordinal)) continue;
    var file = Entries(entry, "files").OrderByDescending(item => Property(item, "primary").ValueKind == JsonValueKind.True).FirstOrDefault();
    var name = Text(file, "filename");
    var hash = Text(Property(file, "hashes"), "sha512");
    var project = ResourceId(Text(entry, "project_id"));
    var jarHash = name?.EndsWith(".jar", StringComparison.OrdinalIgnoreCase) == true
     && hash is { Length: 128 } && hash.All(char.IsAsciiHexDigit) ? hash : null;
    var compatible = Entries(entry, "game_versions").Any(item => item.ValueKind == JsonValueKind.String && item.GetString() == target.Version)
     && Entries(entry, "loaders").Any(item => item.ValueKind == JsonValueKind.String &&
      string.Equals(item.GetString(), target.Loader, StringComparison.OrdinalIgnoreCase));
    var download = jarHash is not null && compatible && project is not null ? ReadModrinthFile(file, project) : null;
    var install = download is not null && project is not null && Property(entry, "dependencies").ValueKind == JsonValueKind.Array
     && ReadModrinthVersion(entry, project) is { } version
     && version.Dependencies.All(item => item.Type is "optional" or "embedded")
     && CommunityResourceInstall.CanInstall("Mod", version, download, target) ? version : null;
    remote[id] = (project, name, jarHash, download, install);
   }
  }
  var enabled = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  var disabled = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  if (remote.Values.Any(item => item.Hash is not null))
   foreach (var file in LocalModCatalog.Read(target.GameDirectory))
   {
    token.ThrowIfCancellationRequested();
    using var stream = File.OpenRead(file.FullPath);
    var hash = Convert.ToHexString(await System.Security.Cryptography.SHA512.HashDataAsync(stream, token).ConfigureAwait(false));
    (file.Enabled ? enabled : disabled).Add(hash);
   }
  return dependencies.Select(item =>
  {
   var fallback = item.FileName ?? item.ProjectId ?? item.VersionId ?? "未命名依赖";
   if (item.Type == "embedded") return new CommunityDependencyCheck(item, fallback, "已包含在发布文件中");
   if (item.VersionId is null) return new CommunityDependencyCheck(item, fallback, "未指定版本，需手动确认");
   if (!remote.TryGetValue(item.VersionId, out var match) || (item.ProjectId is not null && item.ProjectId != match.Project) || match.Hash is null)
    return new CommunityDependencyCheck(item, fallback, "无法核对指定版本");
   var state = enabled.Contains(match.Hash) ? "已启用指定版本" : disabled.Contains(match.Hash) ? "已禁用指定版本" : "缺少指定版本";
   var download = state == "缺少指定版本" && item.Type == "required" && match.Download is { } file
    && CommunityResourceDownload.CanSave(file) ? file : null;
   return new CommunityDependencyCheck(item, match.Name ?? fallback, state, download, download is null ? null : match.Install);
  }).ToArray();
 }

 internal static async Task<CommunitySearchResult> SearchCurseForgeAsync(Uri relay, string category, string query,
  string? version, string? loader, CancellationToken token, int offset = 0)
 {
  var address = new Uri(relay.AbsoluteUri.TrimEnd('/') + "/v1/curseforge/search?category=" + Uri.EscapeDataString(category)
   + "&query=" + Uri.EscapeDataString(query.Trim()) + "&version=" + Uri.EscapeDataString(version ?? "")
   + "&loader=" + Uri.EscapeDataString(loader ?? "") + "&offset=" + Math.Max(0, offset));
  using var json = await ReadSearchAsync(address, token).ConfigureAwait(false);
  var items = Property(json.RootElement, "items");
  var total = Property(json.RootElement, "total");
  if (items.ValueKind != JsonValueKind.Array || total.ValueKind != JsonValueKind.Number || !total.TryGetInt32(out var matched) || matched < 0)
   throw new InvalidDataException("CurseForge 返回的搜索结果无效。");
  var projects = new List<CommunityResource>();
  foreach (var item in items.EnumerateArray().Take(20))
  {
   var title = Text(item, "title");
   if (string.IsNullOrWhiteSpace(title) || !Uri.TryCreate(Text(item, "address"), UriKind.Absolute, out var url)
    || url.Scheme != "https" || url.Host is not ("curseforge.com" or "www.curseforge.com")
    || !url.IsDefaultPort || url.UserInfo.Length != 0 || !url.AbsolutePath.StartsWith("/minecraft/", StringComparison.Ordinal)) continue;
   projects.Add(new(title, Text(item, "author") ?? "", Text(item, "description") ?? "", url, "CurseForge"));
  }
  return new(projects, matched);
 }

 static async Task<JsonDocument> ReadSearchAsync(Uri url, CancellationToken token, int maxBytes = 1024 * 1024)
 {
  using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
  deadline.CancelAfter(TimeSpan.FromSeconds(25));
  using var response = await Client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, deadline.Token).ConfigureAwait(false);
  response.EnsureSuccessStatusCode();
  using var content = await response.Content.ReadAsStreamAsync(deadline.Token).ConfigureAwait(false);
  var bytes = new byte[maxBytes + 1];
  var count = await content.ReadAtLeastAsync(bytes, bytes.Length, false, deadline.Token).ConfigureAwait(false);
  if (count == bytes.Length) throw new InvalidDataException("资源搜索结果过大。");
  return JsonDocument.Parse(bytes.AsMemory(0, count));
 }

 static JsonElement Property(JsonElement value, string name) =>
  value.ValueKind == JsonValueKind.Object && value.TryGetProperty(name, out var property) ? property : default;
 static string? Text(JsonElement value, string name) =>
  Property(value, name) is { ValueKind: JsonValueKind.String } property ? property.GetString() : null;
 static CommunityVersionFile? ReadModrinthFile(JsonElement file, string project)
 {
  var filename = Text(file, "filename");
  var size = Property(file, "size");
  if (string.IsNullOrWhiteSpace(filename) || size.ValueKind != JsonValueKind.Number || !size.TryGetInt64(out var bytes) || bytes <= 0
   || !Uri.TryCreate(Text(file, "url"), UriKind.Absolute, out var address)
   || address.Scheme != "https" || address.Host != "cdn.modrinth.com" || !address.IsDefaultPort || address.UserInfo.Length != 0
   || !address.AbsolutePath.StartsWith($"/data/{project}/versions/", StringComparison.Ordinal)) return null;
  return new(filename, bytes, address, Property(file, "primary").ValueKind == JsonValueKind.True, Text(Property(file, "hashes"), "sha512"));
 }
 static IEnumerable<JsonElement> Entries(JsonElement value, string name) =>
  Property(value, name) is { ValueKind: JsonValueKind.Array } array ? array.EnumerateArray() : [];
 static string? ResourceId(string? id) => id is { Length: 8 } && id.All(char.IsAsciiLetterOrDigit) ? id : null;
}
