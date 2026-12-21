using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
namespace DMLauncher;
internal static class OfflineSkinInstall {
 internal static string Player(bool offline,string local,string? profile){
  var name=offline?local:profile;
  if(string.IsNullOrWhiteSpace(name))throw new InvalidDataException(offline?"请先设置离线玩家名。":"请先登录正版账号或刷新登录状态。");
  return name;
 }
 static readonly HttpClient Http=new(){Timeout=TimeSpan.FromMinutes(3)};
 internal static async Task ApplyAsync(string data,GameInstance instance,string player,CancellationToken token=default,bool sync=false){
  if(player.Length is <3 or >16||!player.All(c=>char.IsAsciiLetterOrDigit(c)||c=='_'))throw new InvalidDataException("请先设置有效的游戏角色名。");
  var source=Path.Combine(data,"local-skin.png");if(!File.Exists(source))throw new InvalidDataException("请先选择并保存皮肤图片。");
  var loader=instance.Loader.Split(' ')[0].ToLowerInvariant();if(loader is not ("fabric" or "forge" or "neoforge" or "quilt"))throw new InvalidDataException("当前原版游戏没有皮肤加载组件；请使用 Fabric、Forge 或 NeoForge 实例。");
  var root=InstancePaths.Game(instance);var mods=Path.Combine(root,"mods");Directory.CreateDirectory(mods);
  var installed=Directory.GetFiles(mods,"*.jar").Where(x=>Path.GetFileName(x).Contains("CustomSkinLoader",StringComparison.OrdinalIgnoreCase)).ToArray();
  if(installed.Length>1)throw new InvalidDataException("已有多个皮肤组件，请先处理重复模组。");
  if(installed.Length==1){Configure(data,root,player,sync);return;}
  var versions=Uri.EscapeDataString(JsonSerializer.Serialize(new[]{instance.Version}));var loaders=Uri.EscapeDataString(JsonSerializer.Serialize(new[]{loader}));
  using var request=new HttpRequestMessage(HttpMethod.Get,"https://api.modrinth.com/v2/project/customskinloader/version?game_versions="+versions+"&loaders="+loaders);request.Headers.UserAgent.ParseAdd("DMLauncher/1.0");
  using var response=await Http.SendAsync(request,token);response.EnsureSuccessStatusCode();using var json=JsonDocument.Parse(await response.Content.ReadAsStringAsync(token));
  var release=json.RootElement.EnumerateArray().FirstOrDefault();if(release.ValueKind==JsonValueKind.Undefined)throw new InvalidDataException("当前游戏版本尚无兼容的皮肤组件，未修改游戏。");
  var files=release.GetProperty("files").EnumerateArray().ToArray();var file=files.FirstOrDefault(x=>x.GetProperty("primary").GetBoolean());if(file.ValueKind==JsonValueKind.Undefined)file=files.First();
  var url=new Uri(file.GetProperty("url").GetString()!);if(url.Scheme!="https"||url.Host!="cdn.modrinth.com")throw new InvalidDataException("皮肤组件下载地址无效。");
  if(file.GetProperty("size").GetInt64()>33554432)throw new InvalidDataException("皮肤组件超出大小限制。");
  var bytes=await Http.GetByteArrayAsync(url,token);if(!Convert.ToHexString(SHA512.HashData(bytes)).Equals(file.GetProperty("hashes").GetProperty("sha512").GetString(),StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("皮肤组件校验失败，未安装。");
  var name=Path.GetFileName(file.GetProperty("filename").GetString()!);if(!name.EndsWith(".jar",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("组件格式无效。");
  // Refuse conflicting older installations instead of silently deleting user mods.
  var existing=Directory.GetFiles(mods,"*.jar").Where(x=>Path.GetFileName(x).Contains("CustomSkinLoader",StringComparison.OrdinalIgnoreCase)&&!Path.GetFileName(x).Equals(name,StringComparison.OrdinalIgnoreCase)).ToArray();
  if(existing.Length>0)throw new InvalidDataException("实例已有其他版本的 CustomSkinLoader，请先在模组管理中处理旧版本，避免重复加载。");
  var target=Path.Combine(mods,name);await File.WriteAllBytesAsync(target+".download",bytes,token);File.Move(target+".download",target,true);
  Configure(data,root,player,sync);
 }
 internal static void Configure(string data,string root,string player,bool sync=false){
  var folder=Path.Combine(root,"CustomSkinLoader");var skins=Path.Combine(folder,"LocalSkin","skins");Directory.CreateDirectory(skins);File.Copy(Path.Combine(data,"local-skin.png"),Path.Combine(skins,player+".png"),true);
  var cape=Path.Combine(data,"local-cape.png");
  if(File.Exists(cape)){
   var capes=Path.Combine(folder,"LocalSkin","capes");Directory.CreateDirectory(capes);
   File.Copy(cape,Path.Combine(capes,player+".png"),true);
  }
  var configPath=Path.Combine(folder,"CustomSkinLoader.json");JsonObject config=File.Exists(configPath)?JsonNode.Parse(File.ReadAllText(configPath))!.AsObject():new JsonObject();
  var list=config["loadlist"] as JsonArray??new JsonArray();if(config["loadlist"] is null)config["loadlist"]=list;
  for(int i=list.Count-1;i>=0;i--)if(list[i]?["name"]?.GetValue<string>()=="DMLauncherLocal")list.RemoveAt(i);
  list.Insert(0,new JsonObject{["name"]="DMLauncherLocal",["type"]="Legacy",["skin"]="LocalSkin/skins/{USERNAME}.png"});
  for(int i=list.Count-1;i>=0;i--)if(list[i]?["name"]?.GetValue<string>()=="DMRoom")list.RemoveAt(i);
  if(sync)list.Insert(1,new JsonObject{["name"]="DMRoom",["type"]="Legacy",["skin"]="DMRoom/{USERNAME}.png"});
  if(File.Exists(cape))list[0]!["cape"]="LocalSkin/capes/{USERNAME}.png";
  if(File.Exists(configPath))File.Copy(configPath,configPath+".dm-backup",true);
  File.WriteAllText(configPath+".tmp",config.ToJsonString(new JsonSerializerOptions{WriteIndented=true}));File.Move(configPath+".tmp",configPath,true);
 }
 internal static void ConfigureRoom(string root){
  var folder=Path.Combine(root,"CustomSkinLoader");Directory.CreateDirectory(folder);
  var path=Path.Combine(folder,"CustomSkinLoader.json");
  JsonObject config=File.Exists(path)?JsonNode.Parse(File.ReadAllText(path))!.AsObject():new JsonObject();
  var list=config["loadlist"] as JsonArray??new JsonArray();if(config["loadlist"] is null)config["loadlist"]=list;
  for(int i=list.Count-1;i>=0;i--)if(list[i]?["name"]?.GetValue<string>()=="DMRoom")list.RemoveAt(i);
  list.Insert(0,new JsonObject{["name"]="DMRoom",["type"]="Legacy",["skin"]="DMRoom/{USERNAME}.png"});
  if(File.Exists(path))File.Copy(path,path+".dm-backup",true);
  File.WriteAllText(path+".tmp",config.ToJsonString(new JsonSerializerOptions{WriteIndented=true}));File.Move(path+".tmp",path,true);
 }
}
