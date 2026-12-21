using System.IO;
using System.Security.Cryptography;
namespace DMLauncher;
internal sealed record ComponentRepairResult(string Path,bool UsedRecoveryCopy,bool Written);
internal static class BundledComponentRepair
{
 internal static ComponentRepairResult EnsureRoomAdapter(string data,string? distribution=null)
 {
  using var resource=typeof(BundledComponentRepair).Assembly.GetManifestResourceStream("DMLauncher.Repair.RoomAdapter")??throw new IOException("内置联机组件恢复资源缺失，请重新安装完整启动器。");
  using var memory=new MemoryStream();resource.CopyTo(memory);var bytes=memory.ToArray();var hash=Convert.ToHexString(SHA256.HashData(bytes));
  bool Matches(string file){try{using var stream=File.OpenRead(file);return Convert.ToHexString(SHA256.HashData(stream))==hash;}catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}}
  var installed=Path.Combine(distribution??AppContext.BaseDirectory,"components","room-account","dm-room-account.jar");
  if(Matches(installed))return new(installed,false,false);
  var target=InstancePaths.Inside(Path.GetFullPath(data),"components/room-account/"+hash+"/dm-room-account.jar");
  if(Matches(target))return new(target,true,false);
  Directory.CreateDirectory(Path.GetDirectoryName(target)!);var temporary=target+"."+Guid.NewGuid().ToString("N")+".tmp";
  try{File.WriteAllBytes(temporary,bytes);if(!Matches(temporary))throw new IOException("内置联机组件恢复校验失败。");File.Move(temporary,target,true);}
  finally{if(File.Exists(temporary))File.Delete(temporary);}
  return new(target,true,true);
 }
}
