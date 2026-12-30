using System.IO;
using System.IO.Compression;
using System.Text.Json;
namespace DMLauncher;
internal static class GameExport {
 internal static async Task WriteAsync(string root,RoomEnvironment environment,string name,string version,string destination,IReadOnlyCollection<string> selected,IProgress<string>? progress,CancellationToken token){
  if(string.IsNullOrWhiteSpace(name)||name.Length>100||string.IsNullOrWhiteSpace(version))throw new InvalidDataException("请填写有效的整合包名称和版本。");
  var dependencies=new Dictionary<string,string>{{"minecraft",environment.GameVersion}};
  if(environment.Loader!="Vanilla"){
   var key=environment.Loader switch{"Fabric"=>"fabric-loader","Forge"=>"forge","NeoForge"=>"neoforge",_=>throw new InvalidDataException("当前加载器尚不支持可还原导出。")};
   if(string.IsNullOrWhiteSpace(environment.LoaderVersion))throw new InvalidDataException("无法识别加载器版本，不能创建可还原清单。");dependencies[key]=environment.LoaderVersion;
  }
  var allowed=new[]{"mods","config","defaultconfigs","resourcepacks","shaderpacks","saves","screenshots","options.txt","optionsof.txt","optionsshaders.txt","servers.dat"};
  var files=new List<(string Source,string Relative)>();long total=0;
  foreach(var entry in selected.Distinct()){
   if(!allowed.Contains(entry))throw new InvalidDataException("不允许导出此目录。");var path=InstancePaths.Inside(root,entry);
   void Add(string file){var relative=Path.GetRelativePath(root,file).Replace('\\','/');var safe=InstancePaths.Inside(root,relative);if(Path.GetFullPath(safe).Equals(Path.GetFullPath(destination),StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("请将导出包保存到所选内容目录之外。");if(Path.GetFileName(file)=="session.lock")return;total+=new FileInfo(safe).Length;if(files.Count>=19000||total>2L*1024*1024*1024)throw new InvalidDataException("导出内容超过19000个文件或2 GiB，请减少勾选内容。");files.Add((safe,relative));}
   void Walk(string directory){foreach(var f in Directory.EnumerateFiles(directory))Add(f);foreach(var d in Directory.EnumerateDirectories(directory)){token.ThrowIfCancellationRequested();if((File.GetAttributes(d)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException("不支持导出链接目录。");Walk(d);}}
   if(File.Exists(path))Add(path);else if(Directory.Exists(path))Walk(path);
  }
  var pending=destination+"."+Guid.NewGuid().ToString("N")+".tmp";
  try{
   using(var output=new FileStream(pending,FileMode.CreateNew,FileAccess.Write,FileShare.None))using(var zip=new ZipArchive(output,ZipArchiveMode.Create)){
    using(var writer=new StreamWriter(zip.CreateEntry("modrinth.index.json").Open()))await writer.WriteAsync(JsonSerializer.Serialize(new{formatVersion=1,game="minecraft",versionId=version,name,dependencies,files=Array.Empty<object>()}));
    int count=0;foreach(var item in files){token.ThrowIfCancellationRequested();progress?.Report($"正在导出 {++count}/{files.Count}：{item.Relative}");using var input=new FileStream(item.Source,FileMode.Open,FileAccess.Read,FileShare.Read);using var target=zip.CreateEntry("overrides/"+item.Relative,CompressionLevel.Optimal).Open();await input.CopyToAsync(target,token);}
   }
   _=ModpackManifest.Read(pending);File.Move(pending,destination,true);
  }finally{if(File.Exists(pending))File.Delete(pending);}
 }
}
