using System.IO;
namespace DMLauncher;
public record FirstRunDirectoryResult(string Directory,bool Readable,long? AvailableBytes,string DirectoryMessage,string PermissionMessage);
public static class FirstRunDirectoryProbe
{
 public static FirstRunDirectoryResult Read(string directory)
 {
  if(string.IsNullOrWhiteSpace(directory))return new(directory,false,null,"尚未选择目录","写入权限未验证");
  try{var full=Path.GetFullPath(directory);var readable=false;var message="目录不存在或无法访问；未创建目录。";if(System.IO.Directory.Exists(full)){using var entries=System.IO.Directory.EnumerateFileSystemEntries(full).GetEnumerator();entries.MoveNext();readable=true;message="目录可读取；尚未应用此位置。";}long? free=null;var root=Path.GetPathRoot(full);if(root is {Length:3}&&root[1]==':')try{var drive=new DriveInfo(root);if(drive.IsReady)free=drive.AvailableFreeSpace;}catch(IOException){}catch(UnauthorizedAccessException){}return new(full,readable,free,message,"写入权限未验证（未写入测试文件）");}
  catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException){return new(directory,false,null,"目录检查失败："+ex.Message,"写入权限未验证");}
 }
}
