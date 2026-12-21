using System.IO;
using System.Text.Json;
namespace DMLauncher;
public record GameInstance(string Id, string Name, string GameDirectory, string VersionId, string Version, string Loader, string? CollectionId=null, bool Favorite=false)
{[System.Text.Json.Serialization.JsonIgnore] internal string? SettingsDirectory{get;init;}}
public sealed record GameCollection(string Id,string Name,string Note,string Icon);
public static class CollectionIcons
{
 public static IReadOnlyList<(string Key,string Name,string Glyph)> All {get;}=Array.AsReadOnly(new[]{("folder","文件夹","\uE8B7"),("forest","生存","\uE8BE"),("friends","联机","\uE716"),("build","建造","\uE90F"),("adventure","冒险","\uE707"),("science","科技","\uE950"),("magic","魔法","\uE734"),("heart","喜爱","\uEB51"),("star","星星","\uE735"),("archive","整合包","\uE7B8"),("game","游戏","\uE7FC"),("flag","目标","\uE7C1")});
}
public sealed class InstanceLibrary
{
 sealed record State(List<GameInstance> Items, string? SelectedId, List<GameCollection>? Collections=null);
 readonly string file;
 readonly object gate = new();
 State state = new(new(), null);
 public IReadOnlyList<GameInstance> Items { get { lock(gate) return state.Items.Select(item=>item with{SettingsDirectory=Path.GetDirectoryName(Path.GetFullPath(file))}).ToArray(); } }
 public IReadOnlyList<GameCollection> Collections {get{lock(gate)return state.Collections?.ToArray()??Array.Empty<GameCollection>();}}
 public GameInstance? Selected => Items.FirstOrDefault(x => x.Id == state.SelectedId) ?? Items.FirstOrDefault();
 public InstanceLibrary(string file):this(file,false){}
 internal InstanceLibrary(string file,bool deferOthers)
 {
  this.file = file;
  if (File.Exists(file)) state = JsonSerializer.Deserialize<State>(File.ReadAllText(file)) ?? throw new InvalidDataException("实例列表无法读取。");
  if(!deferOthers || state.Items.Count<2)
  {
   state=state with {Items=state.Items.Select(ResolveMetadata).ToList()};
   return;
  }
  var current=Selected?.Id;
  state=state with {Items=state.Items.Select(i=>i.Id==current?ResolveMetadata(i):i).ToList()};
  var snapshot=state;
  _=System.Threading.Tasks.Task.Run(()=>
  {
   var refreshed=snapshot.Items.Select(i=>i.Id==current?i:ResolveMetadata(i)).ToList();
   lock(gate)
    if(ReferenceEquals(state,snapshot))state=snapshot with {Items=refreshed};
  });
 }
 internal static string MetadataVersion(JsonElement value,string fallback)
 =>new[]{"clientVersion","minecraftVersion","inheritsFrom"}.Select(key=>value.TryGetProperty(key,out var item)&&item.ValueKind==JsonValueKind.String?item.GetString():null).FirstOrDefault(x=>!string.IsNullOrWhiteSpace(x))??fallback;
 internal static string MetadataLoader(JsonElement value)
 {
  var raw=value.GetRawText();return raw.Contains("net.neoforged:")||raw.Contains("net.neoforged.fancymodloader:")?"NeoForge":raw.Contains("net.minecraftforge:")?"Forge":raw.Contains("net.fabricmc:fabric-loader:")?"Fabric":raw.Contains("optifine:OptiFine:",StringComparison.OrdinalIgnoreCase)?"OptiFine":"原版 / 未识别组件";
 }
 public static GameInstance ResolveMetadata(GameInstance item)
 {
  try
  {
   var file=InstancePaths.Inside(item.GameDirectory,"versions/"+item.VersionId+"/"+item.VersionId+".json");if(!File.Exists(file)||new FileInfo(file).Length>4194304)return item;
   using var json=JsonDocument.Parse(File.ReadAllText(file));var value=json.RootElement;
   if(value.GetProperty("id").GetString()!=item.VersionId)return item;
   return item with {Version=MetadataVersion(value,item.Version),Loader=MetadataLoader(value)};
  }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or InvalidDataException or JsonException or ArgumentException or InvalidOperationException or KeyNotFoundException){return item;}
 }
 void Commit(State next)
 {
  Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);
  var temp = file + ".tmp";
  File.WriteAllText(temp, JsonSerializer.Serialize(next, new JsonSerializerOptions { WriteIndented = true }));
  File.Move(temp, file, true);
  state = next;
 }
 public int Import(string folder) { lock(gate) return ImportCore(folder); }
 int ImportCore(string folder)
 {
  var root = Path.GetFullPath(folder);
  if (!Directory.Exists(Path.Combine(root,"versions")) && Directory.Exists(Path.Combine(root,".minecraft","versions"))) root = Path.Combine(root,".minecraft");
  var versions = Path.Combine(root,"versions");
  if (!Directory.Exists(versions)) throw new InvalidDataException("所选目录没有 versions 文件夹，请选择 Minecraft 游戏目录。");
  var found = new List<GameInstance>();
  foreach (var dir in Directory.EnumerateDirectories(versions))
  {
   var id = Path.GetFileName(dir);
   var metadata = Path.Combine(dir, id + ".json");
   if (!File.Exists(metadata)) continue;
   try {
    using var json = JsonDocument.Parse(File.ReadAllText(metadata));
    var value = json.RootElement;
    if (!value.TryGetProperty("id", out var identifier) || identifier.GetString() != id) throw new InvalidDataException("版本标识与目录不一致：" + id);
    var version=MetadataVersion(value,id);
    var loader=MetadataLoader(value);
    found.Add(new(Guid.NewGuid().ToString("N"), id, root, id, version, loader));
   } catch (JsonException) { throw new InvalidDataException("版本描述文件无效：" + id); }
  }
  if (found.Count == 0) throw new InvalidDataException("目录中没有可识别的版本描述文件。");
  var added = found.Where(x => !Items.Any(y => string.Equals(x.GameDirectory, y.GameDirectory, StringComparison.OrdinalIgnoreCase) && x.VersionId == y.VersionId)).ToList();
  if (added.Count > 0) Commit(state with {Items=[..state.Items, ..added],SelectedId=state.SelectedId ?? added[0].Id});
  return added.Count;
 }
 internal int ImportDetected(IEnumerable<GameInstance> candidates)
 {
  lock(gate)
  {
   string Identity(GameInstance item)=>Path.GetFullPath(Path.Combine(item.GameDirectory,"versions",item.VersionId,item.VersionId+".json"));
   var known=new HashSet<string>(state.Items.Select(Identity),StringComparer.OrdinalIgnoreCase);var added=new List<GameInstance>();
   foreach(var item in candidates)
   {
    var metadata=InstancePaths.Inside(item.GameDirectory,"versions/"+item.VersionId+"/"+item.VersionId+".json");
    if(File.Exists(metadata)&&known.Add(metadata))added.Add(item);
   }
   if(added.Count>0)Commit(state with {Items=[..state.Items,..added],SelectedId=state.SelectedId??added[0].Id});return added.Count;
  }
 }
 public void Select(string id) { lock(gate) { if (!Items.Any(x => x.Id == id)) throw new InvalidDataException("实例不存在。"); Commit(state with { SelectedId = id }); } }
 public void Rename(string id, string name) { lock(gate) RenameCore(id,name); }
 void RenameCore(string id,string name)
 {
  name = name.Trim();
  if (name.Length is 0 or > 100 || name.Any(char.IsControl)) throw new InvalidDataException("实例名称应为 1–100 个可见字符。");
  if (!Items.Any(item => item.Id == id)) throw new InvalidDataException("实例不存在。");
  Commit(state with { Items = Items.Select(item => item.Id == id ? item with { Name = name } : item).ToList() });
 }
 public void Remove(string id) { lock(gate) { var remaining = Items.Where(x => x.Id != id).ToList(); Commit(state with {Items=remaining,SelectedId=state.SelectedId == id ? remaining.FirstOrDefault()?.Id : state.SelectedId}); } }
 public void Organize(string id,string name,string? collectionId,bool favorite)
 {
  lock(gate)
  {
   name=name.Trim();
   if(name.Length is 0 or >100||name.Any(char.IsControl))throw new InvalidDataException("游戏名称应为 1–100 个可见字符。");
   if(collectionId is not null&&!Collections.Any(x=>x.Id==collectionId))throw new InvalidDataException("合集不存在。");
   UpdateGame(id,x=>x with {Name=name,CollectionId=collectionId,Favorite=favorite});
  }
 }
 public GameCollection SaveCollection(string? id,string name,string note,string icon)
 {
  lock(gate)
  {
   name=name.Trim();note=note.Trim();
   if(name.Length is 0 or >100||name.Any(char.IsControl))throw new InvalidDataException("合集名称应为 1–100 个可见字符。");
   if(note.Length>1000||note.Any(c=>char.IsControl(c)&&c is not '\r' and not '\n' and not '\t'))throw new InvalidDataException("备注最多 1000 字。");
   if(!CollectionIcons.All.Any(x=>x.Key==icon))throw new InvalidDataException("请选择图标库中的图标。");
   var groups=Collections.ToList();
   if(id is not null&&!groups.Any(x=>x.Id==id))throw new InvalidDataException("合集不存在。");
   var item=new GameCollection(id??Guid.NewGuid().ToString("N"),name,note,icon);
   if(id is null)groups.Add(item);else groups[groups.FindIndex(x=>x.Id==id)]=item;
   Commit(state with {Collections=groups});return item;
  }
 }
 public void MoveToCollection(string id,string? collectionId)
 {
  lock(gate)
  {
   if(collectionId is not null&&!Collections.Any(x=>x.Id==collectionId))throw new InvalidDataException("合集不存在。");
   UpdateGame(id,x=>x with {CollectionId=collectionId});
  }
 }
 public void SetFavorite(string id,bool favorite){lock(gate)UpdateGame(id,x=>x with {Favorite=favorite});}
 void UpdateGame(string id,Func<GameInstance,GameInstance> update)
 {
  if(!state.Items.Any(x=>x.Id==id))throw new InvalidDataException("实例不存在。");
  Commit(state with {Items=state.Items.Select(x=>x.Id==id?update(x):x).ToList()});
 }
 public void DeleteCollection(string id)
 {
  lock(gate)
  {
   if(!Collections.Any(x=>x.Id==id))throw new InvalidDataException("合集不存在。");
   Commit(state with {Collections=Collections.Where(x=>x.Id!=id).ToList(),Items=state.Items.Select(x=>x.CollectionId==id?x with {CollectionId=null}:x).ToList()});
  }
 }

}
