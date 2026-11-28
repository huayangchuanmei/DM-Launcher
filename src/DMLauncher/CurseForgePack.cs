using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
namespace DMLauncher;
internal sealed record CurseForgePack(string Name,string Game,string Loader,string? LoaderVersion,string Overrides,IReadOnlyList<(int Project,int File)> Files)
{
 internal static CurseForgePack? Read(string path)
 {
  using var zip=ZipFile.OpenRead(path);if(zip.GetEntry("modrinth.index.json") is not null)return null;
  var entries=zip.Entries.Where(x=>x.FullName=="manifest.json").ToArray();if(entries.Length!=1||entries[0].Length>4194304||zip.Entries.Count>20000)throw new InvalidDataException("CurseForge 清单缺失、重复或过大。");
  try
  {
   using var stream=entries[0].Open();using var json=JsonDocument.Parse(stream);var root=json.RootElement;
   if(root.GetProperty("manifestType").GetString()!="minecraftModpack"||root.GetProperty("manifestVersion").GetInt32()!=1)throw new InvalidDataException("不支持的 CurseForge 清单格式。");
   var game=root.GetProperty("minecraft");var version=game.GetProperty("version").GetString()!;
   if(!RoomGameClient.CanPrepare(version))throw new InvalidDataException("游戏版本无效。");
   var loaders=game.GetProperty("modLoaders").EnumerateArray().ToArray();if(loaders.Length>1)throw new InvalidDataException("整合包有多个加载器，请选择单加载器客户端包。");
   var loader="Vanilla";string? loaderVersion=null;
   if(loaders.Length==1){var id=loaders[0].GetProperty("id").GetString()!;var split=id.IndexOf('-');if(split<1)throw new InvalidDataException("加载器格式无效。");loader=id[..split] switch{"forge"=>"Forge","neoforge"=>"NeoForge","fabric"=>"Fabric",_=>throw new InvalidDataException("不支持的整合包加载器。")};loaderVersion=id[(split+1)..];if(!RoomGameClient.CanPrepare(loaderVersion))throw new InvalidDataException("加载器版本无效。");}
   var name=root.GetProperty("name").GetString()!;if(string.IsNullOrWhiteSpace(name)||name.Length>100)throw new InvalidDataException("整合包名称无效。");
   var overrides=root.TryGetProperty("overrides",out var o)?o.GetString()!:"overrides";_ = InstancePaths.Inside(Path.GetTempPath(),overrides);
   var files=new List<(int,int)>();var seen=new HashSet<int>();
   foreach(var item in root.GetProperty("files").EnumerateArray())
   {if(item.TryGetProperty("required",out var required)&&required.ValueKind==JsonValueKind.False)continue;var project=item.GetProperty("projectID").GetInt32();var file=item.GetProperty("fileID").GetInt32();if(project<=0||file<=0||!seen.Add(project)||files.Count>=4096)throw new InvalidDataException("整合包文件编号重复或无效。");files.Add((project,file));}
   return new(name,version,loader,loaderVersion,overrides,files);
  }catch(Exception ex) when(ex is JsonException or KeyNotFoundException or InvalidOperationException or ArgumentException){throw new InvalidDataException("CurseForge 清单无效。",ex);}
 }
 internal static async Task<string> ConvertAsync(string data,string source,CurseForgePack manifest,IProgress<string>? progress,CancellationToken token)
 {
  using var packInput=File.OpenRead(source);var packHash=Convert.ToHexString(await SHA512.HashDataAsync(packInput,token));var convertedPath=Path.Combine(data,"converted-packs",packHash+".mrpack");if(File.Exists(convertedPath)){_ = ModpackManifest.Read(convertedPath);return convertedPath;}
  if(!CurseForgeApi.Available&&manifest.Files.Count>0)throw new InvalidDataException("请先在设置 → 网络保存 CurseForge API 密钥。");
  var rows=new object[manifest.Files.Count];var count=0;
  await Parallel.ForEachAsync(Enumerable.Range(0,rows.Length),new ParallelOptions{MaxDegreeOfParallelism=4,CancellationToken=token},async(index,work)=>
  {
   var item=manifest.Files[index];using var json=await CurseForgeApi.Get($"mods/{item.Project}/files/{item.File}",work);var file=json.RootElement.GetProperty("data");
   if(file.GetProperty("modId").GetInt32()!=item.Project||file.GetProperty("id").GetInt32()!=item.File)throw new InvalidDataException("CurseForge 文件标识不一致。");
   var name=file.GetProperty("fileName").GetString()!;var url=file.GetProperty("downloadUrl").GetString();if(!Uri.TryCreate(url,UriKind.Absolute,out var address))throw new InvalidDataException($"作者未开放直接下载：项目 {item.Project}，文件 {item.File}。请通过原站取得文件。");
   var sha=file.GetProperty("hashes").EnumerateArray().FirstOrDefault(x=>x.GetProperty("algo").GetInt32()==1);if(sha.ValueKind!=JsonValueKind.Object)throw new InvalidDataException("文件缺少 SHA-1 校验值。");
   var record=new CommunityVersionFile(name,file.GetProperty("fileLength").GetInt64(),address,true,sha.GetProperty("value").GetString());
   var saved=await CommunityResourceDownload.SaveAsync(data,record,work);using var input=File.OpenRead(saved);var hash=Convert.ToHexString(await SHA512.HashDataAsync(input,work)).ToLowerInvariant();
   var cache=Path.Combine(data,"pack-file-cache");Directory.CreateDirectory(cache);var target=InstancePaths.Inside(cache,hash);if(!File.Exists(target))File.Copy(saved,target);
   var folder=Path.GetExtension(name).Equals(".jar",StringComparison.OrdinalIgnoreCase)?"mods":"resourcepacks";
   rows[index]=new{path=folder+"/"+name,hashes=new{sha512=hash},fileSize=record.Size,downloads=new[]{address.AbsoluteUri}};progress?.Report($"CurseForge 文件校验 {Interlocked.Increment(ref count)} / {rows.Length}");
  });
  var parent=Path.Combine(data,"converted-packs");Directory.CreateDirectory(parent);var pending=Path.Combine(parent,Guid.NewGuid().ToString("N")+".mrpack");
  try
  {
   using(var original=ZipFile.OpenRead(source))using(var output=ZipFile.Open(pending,ZipArchiveMode.Create))
   {
    var dependencies=new Dictionary<string,string>{{"minecraft",manifest.Game}};if(manifest.LoaderVersion is not null)dependencies[manifest.Loader switch{"Fabric"=>"fabric-loader","Forge"=>"forge",_=>"neoforge"}]=manifest.LoaderVersion;
    using(var writer=new StreamWriter(output.CreateEntry("modrinth.index.json").Open()))writer.Write(JsonSerializer.Serialize(new{formatVersion=1,game="minecraft",versionId="curseforge-import",name=manifest.Name,dependencies,files=rows}));
    var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);long total=0;
    foreach(var entry in original.Entries.Where(x=>x.FullName.StartsWith(manifest.Overrides+"/",StringComparison.Ordinal)&&!x.FullName.EndsWith('/')))
    {
     token.ThrowIfCancellationRequested();var relative=entry.FullName[(manifest.Overrides.Length+1)..];_ = ModpackManifest.FilePath(parent,relative);
     if(!seen.Add(relative)||entry.Length>268435456||(total+=entry.Length)>2147483648)throw new InvalidDataException("覆盖文件重复或过大。");
     using var input=entry.Open();using var destination=output.CreateEntry("overrides/"+relative).Open();var buffer=new byte[81920];long written=0;int read;while((read=await input.ReadAsync(buffer,token))>0){if((written+=read)>entry.Length)throw new InvalidDataException("覆盖文件解压大小异常。");await destination.WriteAsync(buffer.AsMemory(0,read),token);}
    }
   }File.Move(pending,convertedPath,true);return convertedPath;
  }catch{File.Delete(pending);throw;}
 }
}
