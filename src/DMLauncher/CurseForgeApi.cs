using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
namespace DMLauncher;
internal static class CurseForgeApi
{
 static string KeyPath=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DMLauncher","curseforge-key.bin");
 internal static bool Available=>ReadKey() is {Length:>0};
 internal static bool HasPersonalKey=>File.Exists(KeyPath);
 internal static string? ReadKey(string? personalPath=null)
 {
  var path=personalPath??KeyPath;
  try
  {
   if(File.Exists(path))
   {
    var personal=Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(path),null,DataProtectionScope.CurrentUser)).Trim();
    if(personal.Length>0)return personal;
   }
  }
  catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or CryptographicException) { }
  using var resource=typeof(CurseForgeApi).Assembly.GetManifestResourceStream("DMLauncher.Distribution.CurseForgeKey");
  if(resource is null)return null;
  using var reader=new StreamReader(resource,Encoding.UTF8);var shared=reader.ReadToEnd().Trim();return shared.Length>0?shared:null;
 }
 internal static void SaveKey(string key){Directory.CreateDirectory(Path.GetDirectoryName(KeyPath)!);File.WriteAllBytes(KeyPath,ProtectedData.Protect(Encoding.UTF8.GetBytes(key.Trim()),null,DataProtectionScope.CurrentUser));}
 static readonly HttpClient Http=new(new HttpClientHandler{AllowAutoRedirect=false}){Timeout=TimeSpan.FromSeconds(25)};
 internal static async Task<JsonDocument> Get(string route,CancellationToken token)
 {
  using var request=new HttpRequestMessage(HttpMethod.Get,"https://api.curseforge.com/v1/"+route);
  request.Headers.Add("x-api-key",ReadKey()??throw new InvalidDataException("当前发布版本未配置 CurseForge 访问密钥。"));
  using var response=await Http.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,token);response.EnsureSuccessStatusCode();
  using var stream=await response.Content.ReadAsStreamAsync(token);var bytes=new byte[8388609];var size=await stream.ReadAtLeastAsync(bytes,bytes.Length,false,token);if(size==bytes.Length)throw new InvalidDataException("资源响应过大。");return JsonDocument.Parse(bytes.AsMemory(0,size));
 }
 static volatile Dictionary<string,int>? classIds;
 internal static async Task<CommunitySearchResult> Search(string category,string query,string? version,string? loader,CancellationToken token,int offset=0,string? tag=null)
 {
  var map=classIds;
  if(map is null)
  {
   using var classes=await Get("categories?gameId=432&classesOnly=true",token);
   map=new Dictionary<string,int>();
   foreach(var item in classes.RootElement.GetProperty("data").EnumerateArray())
    if(item.TryGetProperty("slug",out var slugValue) && slugValue.GetString() is string name && item.TryGetProperty("id",out var id) && id.TryGetInt32(out var number))
     map[name]=number;
   if(map.Count>0)classIds=map;
  }
  var slug=category switch{"Mod"=>"mc-mods","整合包"=>"modpacks","资源包"=>"texture-packs","光影包"=>"shaders",_=>"data-packs"};
  if(!map.TryGetValue(slug,out var sectionId))return new([],0);
  var route=$"mods/search?gameId=432&classId={sectionId}&pageSize=15&index={Math.Max(0,offset)}&sortField=2&sortOrder=desc&searchFilter={Uri.EscapeDataString(query)}";
  if(!string.IsNullOrEmpty(tag)){
   using var categories=await Get("categories?gameId=432&classId="+sectionId,token);
   var match=categories.RootElement.GetProperty("data").EnumerateArray().FirstOrDefault(x=>x.TryGetProperty("slug",out var value)&&string.Equals(value.GetString(),tag,StringComparison.OrdinalIgnoreCase));
   if(match.ValueKind!=JsonValueKind.Object)return new([],0);
   route+="&categoryId="+match.GetProperty("id").GetInt32();
  }
  if(version is not null and not("" or "不限"))route+="&gameVersion="+Uri.EscapeDataString(version);
  var type=loader switch{"Forge"=>1,"Fabric"=>4,"NeoForge"=>6,_=>0};if(type>0)route+="&modLoaderType="+type;
  using var json=await Get(route,token);var items=new List<CommunityResource>();
  foreach(var item in json.RootElement.GetProperty("data").EnumerateArray())
  {var url=item.GetProperty("links").GetProperty("websiteUrl").GetString();if(!Uri.TryCreate(url,UriKind.Absolute,out var address)||address.Host is not("www.curseforge.com" or "curseforge.com"))continue;items.Add(new(item.GetProperty("name").GetString()!,string.Join(", ",item.GetProperty("authors").EnumerateArray().Select(x=>x.GetProperty("name").GetString())),item.GetProperty("summary").GetString()??"",address,"CurseForge"){ExternalId=item.GetProperty("id").GetInt32().ToString(),Tags=item.TryGetProperty("categories",out var tags)&&tags.ValueKind==JsonValueKind.Array?tags.EnumerateArray().Where(x=>x.TryGetProperty("name",out _)).Select(x=>x.GetProperty("name").GetString()??"").Where(x=>x.Length>0).ToArray():[],IconAddress=item.TryGetProperty("logo",out var logo)&&logo.ValueKind==JsonValueKind.Object?logo.GetProperty("thumbnailUrl").GetString():null});}
  return new(items,json.RootElement.GetProperty("pagination").GetProperty("totalCount").GetInt32());
 }
 internal static async Task<CommunityVersion> Resolve(CommunityDependency dependency,GameInstance target,CancellationToken token)
 {
  var id=dependency.ProjectId![3..];
  var versions=await Versions(new("Dependency","","",new Uri("https://www.curseforge.com/minecraft/mc-mods/dependency"),"CurseForge"){ExternalId=id},target.Version,target.Loader,token);
  return versions.FirstOrDefault()??throw new InvalidDataException("未找到兼容的 CurseForge 必需依赖："+id);
 }
 internal static async Task<IReadOnlyList<CommunityVersion>> Versions(CommunityResource project,string? version,string? loader,CancellationToken token)
 {
  if(!int.TryParse(project.ExternalId,out var id))throw new InvalidDataException("项目编号无效。");
  var route=$"mods/{id}/files?pageSize=50";if(version is not null and not("" or "不限"))route+="&gameVersion="+Uri.EscapeDataString(version);
  var type=loader switch{"Forge"=>1,"Fabric"=>4,"NeoForge"=>6,_=>0};if(type>0)route+="&modLoaderType="+type;
  var result=new List<CommunityVersion>();
  for(var offset=0;offset<10000;offset+=50)
  {
  using var json=await Get(route+"&index="+offset,token);var entries=json.RootElement.GetProperty("data");
  foreach(var item in entries.EnumerateArray())
  {
   var games=item.GetProperty("gameVersions").EnumerateArray().Select(x=>x.GetString()!).ToArray();
   var url=item.GetProperty("downloadUrl").GetString();if(!Uri.TryCreate(url,UriKind.Absolute,out var address))continue;
   var hash=item.GetProperty("hashes").EnumerateArray().FirstOrDefault(x=>x.GetProperty("algo").GetInt32()==1);if(hash.ValueKind!=JsonValueKind.Object)continue;
   var files=new[]{new CommunityVersionFile(item.GetProperty("fileName").GetString()!,item.GetProperty("fileLength").GetInt64(),address,true,hash.GetProperty("value").GetString())};
   var required=item.GetProperty("dependencies").EnumerateArray().Count(x=>x.GetProperty("relationType").GetInt32()==3);
   result.Add(new(item.GetProperty("displayName").GetString()!,item.GetProperty("releaseType").GetInt32() switch{1=>"release",2=>"beta",_=>"alpha"},games.Where(x=>char.IsDigit(x[0])).ToArray(),games.Where(x=>x is "Forge" or "Fabric" or "NeoForge").Select(x=>x.ToLowerInvariant()).Append("minecraft").ToArray(),files,required,0,0){Id="cf-"+item.GetProperty("id").GetInt32(),ProjectId="cf-"+id,Dependencies=item.GetProperty("dependencies").EnumerateArray().Where(x=>x.GetProperty("relationType").GetInt32()==3).Select(x=>new CommunityDependency("required","cf-"+x.GetProperty("modId").GetInt32(),null,null)).ToArray()});
  }
  if(entries.GetArrayLength()<50||offset+50>=json.RootElement.GetProperty("pagination").GetProperty("totalCount").GetInt32())break;
  }return result;
 }
}
