using System.IO;
using System.IO.Compression;
using System.Text.Json;
namespace DMLauncher;
public record PackInspectionResult(string Source,bool ManifestFound,string Stage,string Message,string? ManifestName=null);
public static class PackInspection
{
 public static PackInspectionResult Read(string file)
 {
  try{
   using var input=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read);using var zip=new ZipArchive(input,ZipArchiveMode.Read);
   if(zip.Entries.Count>20000)return new(file,false,"读取清单","归档条目过多，停止识别；未解压文件。");
   var manifests=zip.Entries.Where(x=>string.Equals(x.FullName,"manifest.json",StringComparison.OrdinalIgnoreCase)||string.Equals(x.FullName,"modrinth.index.json",StringComparison.OrdinalIgnoreCase)).ToArray();
   if(manifests.Length==0)return new(file,false,"读取清单","未找到根目录 manifest.json 或 modrinth.index.json；仅凭扩展名不能确认包类型。");
   if(manifests.Length!=1)return new(file,false,"读取清单","发现重复或多种清单，无法确定应使用哪一份。");
   var entry=manifests[0];if(entry.Length>1048576)return new(file,false,"读取清单","清单超过1 MiB读取上限，已停止识别。");
   using var stream=entry.Open();using var memory=new MemoryStream();var buffer=new byte[8192];int count;while((count=stream.Read(buffer,0,buffer.Length))>0){if(memory.Length+count>1048576)return new(file,false,"读取清单","清单超过读取上限。");memory.Write(buffer,0,count);}memory.Position=0;using var document=JsonDocument.Parse(memory,new JsonDocumentOptions{MaxDepth=32});
   if(document.RootElement.ValueKind!=JsonValueKind.Object)return new(file,false,"读取清单","清单不是JSON对象，无法继续识别。");
   return new(file,true,"读取清单","找到可读取的JSON清单；包协议、依赖与文件来源尚未验证，安装未接入。",entry.FullName);
  }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or InvalidDataException or JsonException or ArgumentException or NotSupportedException){return new(file,false,"读取归档或清单","无法读取归档或清单："+ex.Message);}
 }
}
public record ImportTargetResult(string Path,string Kind,string Message,string? Suggestion);
public static class ImportTargetInspection
{
 public static ImportTargetResult Read(string source,string target)
 {
  try{
   if(string.IsNullOrWhiteSpace(target))return new(target,"未选择","请先选择目标目录。",null);var full=System.IO.Path.GetFullPath(target);
   if(File.Exists(full))return new(full,"已有文件","目标是已有文件，不能作为导入目录。",null);
   if(Directory.Exists(source)){var origin=System.IO.Path.TrimEndingDirectorySeparator(System.IO.Path.GetFullPath(source));var dest=System.IO.Path.TrimEndingDirectorySeparator(full);if(dest.Equals(origin,StringComparison.OrdinalIgnoreCase)||dest.StartsWith(System.IO.Path.EndsInDirectorySeparator(origin)?origin:origin+System.IO.Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)||origin.StartsWith(System.IO.Path.EndsInDirectorySeparator(dest)?dest:dest+System.IO.Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))return new(full,"路径重叠","源与目标目录存在包含关系，不能用于复制导入。",null);}
   if(!Directory.Exists(full))return new(full,"尚不存在","目标尚不存在；未创建目录，写权限和空间尚未检查。",null);
   if(!Directory.EnumerateFileSystemEntries(full).Any())return new(full,"空目录","目录当前为空；写权限和空间尚未检查，不能据此开始导入。",null);
   string? suggestion=null;for(var i=2;i<=100;i++){var candidate=full+"-"+i;if(!Directory.Exists(candidate)&&!File.Exists(candidate)){suggestion=candidate;break;}}
   return new(full,"非空目录","该目录不是空目录，不合并、不覆盖已有内容。",suggestion);
  }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException){return new(target,"无法检查","无法检查目标目录："+ex.Message,null);}
 }
}
