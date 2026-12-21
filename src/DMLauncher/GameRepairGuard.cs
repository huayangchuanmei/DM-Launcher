using System.Diagnostics;
using System.IO;
using System.Text.Json;
namespace DMLauncher;

internal static class GameRepairGuard
{
 static readonly object Gate=new();
 static readonly Dictionary<int,string> Running=new();
 sealed record Marker(int Id,long Started);
 internal static IReadOnlyList<(int Id,long Started)> ActiveGames(IEnumerable<string> roots)
 {
  var result=new Dictionary<int,long>();
  foreach(var root in roots.Distinct(StringComparer.OrdinalIgnoreCase))
   try
   {
    if(!Directory.Exists(root))continue;
    foreach(var file in Directory.EnumerateFiles(root,".dm-game-*.json").Take(128))
    {
     _=InstancePaths.Inside(root,Path.GetFileName(file));if(new FileInfo(file).Length>1024)continue;
     var marker=JsonSerializer.Deserialize<Marker>(File.ReadAllText(file));if(marker is null)continue;
     using var process=Process.GetProcessById(marker.Id);if(!process.HasExited&&process.StartTime.ToUniversalTime().Ticks==marker.Started)result[marker.Id]=marker.Started;
    }
   }catch(Exception ex)when(ex is IOException or UnauthorizedAccessException or JsonException or ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception){ }
  return result.Select(x=>(x.Key,x.Value)).ToArray();
 }
 internal static void Track(Process process,string root)
 {
  var id=process.Id;lock(Gate)Running[id]=Path.GetFullPath(root);
  var marker=InstancePaths.Inside(root,".dm-game-"+id+".json");
  try{File.WriteAllText(marker,JsonSerializer.Serialize(new Marker(id,process.StartTime.ToUniversalTime().Ticks)));}catch(Exception ex)when(ex is IOException or UnauthorizedAccessException or InvalidOperationException){ }
  void Clean(){lock(Gate)Running.Remove(id);try{File.Delete(marker);}catch(Exception ex)when(ex is IOException or UnauthorizedAccessException){ }}
  process.EnableRaisingEvents=true;process.Exited+=(_,_)=>Clean();
  if(process.HasExited)Clean();
 }
 internal static IDisposable Acquire(string root)
 {
  var handle=OpenLock(root);try{EnsureIdle(root);return handle;}catch{handle.Dispose();throw;}
 }
 internal static IDisposable AcquireLaunch(string root)=>OpenLock(root);
 static FileStream OpenLock(string root)
 {
  if(!Directory.Exists(root))throw new DirectoryNotFoundException("游戏目录不存在，请重新选择正确的游戏目录。");
  try{return new FileStream(InstancePaths.Inside(root,".dm-repair.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);}
  catch(IOException){throw new IOException("此游戏正在修复，请等待修复结束再启动或重新检测。");}
 }
 internal static void EnsureIdle(string root)
 {
  root=Path.GetFullPath(root);
  lock(Gate)if(Running.Values.Contains(root,StringComparer.OrdinalIgnoreCase))throw new IOException("此游戏仍在运行，请先退出游戏再修复。");
  foreach(var path in Directory.EnumerateFiles(root,".dm-game-*.json").Take(128))
  {
   _=InstancePaths.Inside(root,Path.GetFileName(path));
   if(new FileInfo(path).Length>1024)throw new IOException("游戏运行状态记录无效，请先退出游戏后重新检测。");
   Marker? marker;try{marker=JsonSerializer.Deserialize<Marker>(File.ReadAllText(path));}catch(JsonException){throw new IOException("游戏运行状态记录无法读取，请先退出游戏后检查："+Path.GetFileName(path));}
   if(marker is null)continue;
   try{using var running=Process.GetProcessById(marker.Id);if(!running.HasExited&&running.StartTime.ToUniversalTime().Ticks==marker.Started)throw new IOException("此游戏仍在运行（可能由另一个启动器打开），请先退出游戏再修复。");}
   catch(ArgumentException){ }
   catch(System.ComponentModel.Win32Exception){throw new IOException("无法确认游戏进程状态，请先退出游戏后重新检测。");}
   File.Delete(path);
  }
  foreach(var mod in RoomEffectiveMods.Read(root))
   try{using var stream=new FileStream(mod.FullPath,FileMode.Open,FileAccess.Read,FileShare.None);}
   catch(IOException){throw new IOException("Mod 正被游戏或其他程序使用，请先退出游戏："+mod.FileName);}
 }
}
