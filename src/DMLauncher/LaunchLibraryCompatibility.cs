using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
namespace DMLauncher;

// Imported merged manifests can retain vanilla libraries overridden by the loader.
// Keep the loader's explicit module-path version; never delete shared cache files.
internal static class LaunchLibraryCompatibility
{
 internal static void EnsureRoomEndpoint(ProcessStartInfo start,GameInstance game,System.Net.IPEndPoint endpoint)
 {
  var args=start.ArgumentList.Count>0?start.ArgumentList.ToList():Split(start.Arguments);
  if(args.Contains("--quickPlayMultiplayer"))return;
  bool quick=false;
  foreach(var id in new[]{game.VersionId,game.Version}.Distinct()){
   if(string.IsNullOrWhiteSpace(id)||id!=Path.GetFileName(id)||id is "." or "..")continue;
   var profile=Path.Combine(game.GameDirectory,"versions",id,id+".json");
   if(!File.Exists(profile))continue;
   try{
    using var doc=System.Text.Json.JsonDocument.Parse(File.ReadAllBytes(profile));
    if(doc.RootElement.TryGetProperty("arguments",out var options)&&options.TryGetProperty("game",out var flags)
       &&flags.GetRawText().Contains("\"--quickPlayMultiplayer\"",StringComparison.Ordinal)){quick=true;break;}
   }catch(Exception ex)when(ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException or InvalidOperationException){}
  }
  if(!quick&&args.Contains("--server"))return;
  if(quick){
   foreach(var name in new[]{"--server","--port"}){
    var i=args.IndexOf(name);
    if(i>=0&&i+1<args.Count)args.RemoveRange(i,2);
   }
   args.Add("--quickPlayMultiplayer");args.Add(endpoint.ToString());
  }else{
   args.Add("--server");args.Add(endpoint.Address.ToString());
   args.Add("--port");args.Add(endpoint.Port.ToString());
  }
  start.Arguments="";start.ArgumentList.Clear();
  foreach(var arg in args)start.ArgumentList.Add(arg);
 }
 internal static int Normalize(ProcessStartInfo start,string libraryRoot)
 {
  var arguments=start.ArgumentList.Count>0?start.ArgumentList.ToList():Split(start.Arguments);
  var modules=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
  string? Key(string path)
  {
   if(!Path.IsPathFullyQualified(path)||!path.EndsWith(".jar",StringComparison.OrdinalIgnoreCase))return null;
   var full=Path.GetFullPath(path);var root=Path.GetFullPath(libraryRoot).TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar;
   if(!full.StartsWith(root,StringComparison.OrdinalIgnoreCase))return null;
   return Path.GetDirectoryName(Path.GetDirectoryName(full));
  }
  for(int i=0;i<arguments.Count;i++)
  {
   string? value=arguments[i] is "-p" or "--module-path" && i+1<arguments.Count?arguments[++i]:arguments[i].StartsWith("--module-path=",StringComparison.Ordinal)?arguments[i][14..]:null;
   if(value is null)continue;
   foreach(var path in value.Split(Path.PathSeparator,StringSplitOptions.RemoveEmptyEntries))
   {
    var key=Key(path);if(key is null)continue;var full=Path.GetFullPath(path);
    if(modules.TryGetValue(key,out var previous)&&!string.Equals(previous,full,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("模块路径中存在同一运行库的多个版本："+Path.GetFileName(path));
    modules[key]=full;
   }
  }
  if(modules.Count==0)return 0;int removed=0;
  string Filter(string value)=>string.Join(Path.PathSeparator,value.Split(Path.PathSeparator).Where(path=>
  {
   var key=Key(path);if(key is null||!modules.TryGetValue(key,out var selected)||string.Equals(Path.GetFullPath(path),selected,StringComparison.OrdinalIgnoreCase))return true;
   if(!File.Exists(selected))throw new FileNotFoundException("加载器指定的模块运行库缺失，请先修复运行文件。",selected);
   removed++;return false;
  }));
  for(int i=0;i<arguments.Count;i++)
   if(arguments[i] is "-cp" or "-classpath" or "--class-path" && i+1<arguments.Count)arguments[++i]=Filter(arguments[i]);
   else if(arguments[i].StartsWith("--class-path=",StringComparison.Ordinal))arguments[i]="--class-path="+Filter(arguments[i][13..]);
   else if(arguments[i].StartsWith("-DlegacyClassPath=",StringComparison.Ordinal))arguments[i]="-DlegacyClassPath="+Filter(arguments[i][18..]);
  if(removed>0){start.Arguments="";start.ArgumentList.Clear();foreach(var argument in arguments)start.ArgumentList.Add(argument);}
  return removed;
 }
 internal static List<string> Split(string arguments)
 {
  var memory=CommandLineToArgvW("java.exe "+arguments,out var count);
  if(memory==IntPtr.Zero)throw new System.ComponentModel.Win32Exception();
  try{var result=new List<string>();for(int i=1;i<count;i++)result.Add(Marshal.PtrToStringUni(Marshal.ReadIntPtr(memory,i*IntPtr.Size))!);return result;}
  finally{LocalFree(memory);}
 }
 [DllImport("shell32.dll",CharSet=CharSet.Unicode,SetLastError=true)]static extern IntPtr CommandLineToArgvW(string commandLine,out int count);
 [DllImport("kernel32.dll")]static extern IntPtr LocalFree(IntPtr memory);
}
