using System.IO;
using System.IO.Compression;
using System.Text.Json;
namespace DMLauncher;
internal sealed record GraphicsRepairResult(int Changes,IReadOnlyList<string> Actions,IReadOnlyList<string> Problems);
internal static class GraphicsRepair {
 internal static GraphicsRepairResult Run(string root,CancellationToken token){
  token.ThrowIfCancellationRequested();var actions=new List<string>();var problems=new List<string>();int changes=0;
  bool Valid(string folder,string name,bool texture){
   try{
    var path=InstancePaths.Inside(root,folder+"/"+name);if(!File.Exists(path)&&!Directory.Exists(path))return false;
    if(Directory.Exists(path)){if(texture){var metadata=InstancePaths.Inside(path,"pack.mcmeta");if(!File.Exists(metadata))return false;using var json=JsonDocument.Parse(File.ReadAllText(metadata));return json.RootElement.TryGetProperty("pack",out _);}return Directory.Exists(InstancePaths.Inside(path,"shaders"));}
    using var zip=ZipFile.OpenRead(path);if(zip.Entries.Count>20000)throw new NotSupportedException("文件条目过多，未自动停用");long expanded=0;var buffer=new byte[81920];
    foreach(var entry in zip.Entries){token.ThrowIfCancellationRequested();expanded+=entry.Length;if(expanded>512L*1024*1024)throw new NotSupportedException("解压内容超出512 MiB检查范围，未自动停用");using var stream=entry.Open();while(stream.Read(buffer)>0)token.ThrowIfCancellationRequested();}
    if(texture){var entry=zip.GetEntry("pack.mcmeta");if(entry is null||entry.Length>1048576)return false;using var stream=entry.Open();using var json=JsonDocument.Parse(stream);return json.RootElement.TryGetProperty("pack",out _);}
    return zip.Entries.Any(e=>e.FullName.StartsWith("shaders/",StringComparison.OrdinalIgnoreCase)||e.FullName.Contains("/shaders/",StringComparison.OrdinalIgnoreCase));
   }catch(OperationCanceledException){throw;}catch(Exception ex) when(ex is InvalidDataException or JsonException){actions.Add("已确认资源结构损坏："+name+"（"+ex.Message+"）");return false;}catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or NotSupportedException){problems.Add("无法确认资源文件有效："+name+"（"+ex.Message+"）");return true;}
  }
  void Save(string file,string[] lines){token.ThrowIfCancellationRequested();var backup=file+".dm-repair-backup";if(!File.Exists(backup))File.Copy(file,backup,false);File.WriteAllLines(file+".dm-repair-tmp",lines);File.Move(file+".dm-repair-tmp",file,true);changes++;actions.Add("已备份并修复："+Path.GetFileName(file)+"；可恢复图形设置。");}
  var options=InstancePaths.Inside(root,"options.txt");if(File.Exists(options)){
   var lines=File.ReadAllLines(options);bool modified=false;
   for(int i=0;i<lines.Length;i++)if(lines[i].StartsWith("resourcePacks:")){
    try{var selected=JsonSerializer.Deserialize<string[]>(lines[i][14..])??[];var kept=new List<string>();
     foreach(var pack in selected){token.ThrowIfCancellationRequested();if(!pack.StartsWith("file/")){kept.Add(pack);continue;}var name=pack[5..];if(Valid("resourcepacks",name,true))kept.Add(pack);else{modified=true;actions.Add("已取消启用不存在或缺少有效pack.mcmeta的资源包："+name+"（原文件保留）");}}
     if(modified)lines[i]="resourcePacks:"+JsonSerializer.Serialize(kept);
    }catch(JsonException){problems.Add("资源包启用列表格式损坏，未覆盖原设置：options.txt；可在游戏资源包页面重新选择。");}
   }if(modified)Save(options,lines);
  }
  foreach(var name in new[]{"optionsshaders.txt","config/iris.properties","config/oculus.properties"}){
   var path=InstancePaths.Inside(root,name);if(!File.Exists(path))continue;var lines=File.ReadAllLines(path);bool modified=false;
   for(int i=0;i<lines.Length;i++)if(lines[i].StartsWith("shaderPack=")){var pack=lines[i][11..].Trim();if(pack.Length==0||pack is "OFF" or "(internal)")continue;if(!Valid("shaderpacks",pack,false)){lines[i]="shaderPack=";modified=true;actions.Add("已停用不存在或结构无效的光影："+pack+"（原文件保留）");}}
   if(modified)Save(path,lines);
  }
  return new(changes,actions,problems);
 }
 internal static int Restore(string root){int count=0;foreach(var name in new[]{"options.txt","optionsshaders.txt","config/iris.properties","config/oculus.properties"}){var path=InstancePaths.Inside(root,name);var backup=path+".dm-repair-backup";if(File.Exists(backup)){File.Copy(backup,path,true);count++;}}return count;}
}
