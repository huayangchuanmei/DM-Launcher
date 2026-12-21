using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace DMLauncher;

internal record DesktopGpu(string Name,long MemoryMb,long RamMb,int Width,int Height)
{
 internal string Tier => Pick(MemoryMb,RamMb,(long)Width*Height);
 internal static string Pick(long gpu,long ram,long pixels){
  if(gpu<4096 || ram<8192 || pixels>3840L*2160)return "Low";
  if(gpu>=8192 && ram>=15360 && pixels<=2560L*1440)return "Shadows";
  return pixels>2560L*1440 && gpu<8192?"Low":"Balanced";
 }

 [DllImport("dxgi.dll")] static extern int CreateDXGIFactory(ref Guid id,out IntPtr factory);
 [DllImport("user32.dll")] static extern int GetSystemMetrics(int index);
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
 struct Description {
  [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] public string Name;
  public uint Vendor,Device,SubSystem,Revision;
  public UIntPtr Video,System,Shared;
  public long Luid;
 }
 [UnmanagedFunctionPointer(CallingConvention.StdCall)]
 delegate int Enumerate(IntPtr factory,uint index,out IntPtr adapter);
 [UnmanagedFunctionPointer(CallingConvention.StdCall)]
 delegate int Describe(IntPtr adapter,out Description desc);
 static T Method<T>(IntPtr com,int slot) where T:Delegate =>
  Marshal.GetDelegateForFunctionPointer<T>(Marshal.ReadIntPtr(Marshal.ReadIntPtr(com),slot*IntPtr.Size));

 internal static DesktopGpu Detect(LauncherOptions options){
  long memory=0;string name="未识别显卡";
  var id=new Guid("7b7166ec-21c7-44ae-b21a-c9ae321ae369");
  try{
   if(CreateDXGIFactory(ref id,out var factory)>=0){
    try{
     // IDXGIFactory::EnumAdapters and IDXGIAdapter::GetDesc, after the inherited slots.
     var enumerate=Method<Enumerate>(factory,7);
     for(uint i=0;i<32 && enumerate(factory,i,out var adapter)>=0;i++){
      try{
       if(Method<Describe>(adapter,8)(adapter,out var desc)<0 || desc.Vendor==0x1414)continue;
       var mb=(long)(desc.Video.ToUInt64()>>20);
       if(mb>=memory){memory=mb;name=desc.Name;}
      }finally{Marshal.Release(adapter);}
     }
    }finally{Marshal.Release(factory);}
   }
  }catch(Exception){memory=0;name="显卡检测不可用";}
  return new(name,memory,GC.GetGCMemoryInfo().TotalAvailableMemoryBytes>>20,
   options.FullScreen?GetSystemMetrics(0):options.Width,options.FullScreen?GetSystemMetrics(1):options.Height);
 }
}

internal record DesktopShaderState(string Mode,string Pack,string Previous,string Status)
{
 static string PathFor(string root)=>InstancePaths.Inside(root,"config/dm-shader.json");
 internal static DesktopShaderState? Read(string root){
  try{return JsonSerializer.Deserialize<DesktopShaderState>(File.ReadAllText(PathFor(root)));}
  catch(Exception){return null;}
 }
 internal void Save(string root){
  var path=PathFor(root);
  Directory.CreateDirectory(Path.GetDirectoryName(path)!);
  var temp=path+"."+Guid.NewGuid()+".tmp";
  try{File.WriteAllText(temp,JsonSerializer.Serialize(this));File.Move(temp,path,true);}
  finally{File.Delete(temp);}
 }
 internal static string Current(string root){
  foreach(var file in new[]{"config/iris.properties","config/oculus.properties","optionsshaders.txt"}){
   var path=InstancePaths.Inside(root,file);
   if(!File.Exists(path))continue;
   var lines=File.ReadAllLines(path);
   if(lines.Any(l=>l.Trim()=="enableShaders=false"))return "";
   var line=lines.LastOrDefault(l=>l.StartsWith("shaderPack=",StringComparison.Ordinal));
   if(line!=null)return line[11..].Trim();
  }
  return "";
 }
 internal static void MatchAtLaunch(GameInstance game,string root,LauncherOptions preferences){
  var state=Read(root);
  if(state?.Mode!="Auto" || string.IsNullOrEmpty(state.Pack) || Current(root)!=state.Pack ||
      !LocalResourceOperations.HasShaderSupport(game) || GameRepairGuard.ActiveGames([root]).Count!=0)return;
  var tier=DesktopGpu.Detect(preferences).Tier;
  var pack=Install(root,tier);
  if(pack==state.Pack)return;
  LocalResourceOperations.SelectShader(game,pack);
  new DesktopShaderState("Auto",pack,state.Pack,"待启动验证").Save(root);
 }
 internal static string Install(string root,string tier){
  if(tier is not ("Low" or "Balanced" or "Shadows"))throw new InvalidDataException("未知光影档位");
  var file=$"MakeUp-9.6b-DM-{tier}.zip";
  using var source=typeof(DesktopShaderState).Assembly.GetManifestResourceStream("DM.Packs."+file)??throw new IOException("内置光影缺失");
  string target=InstancePaths.Inside(root,"shaderpacks/"+file);
  Directory.CreateDirectory(Path.GetDirectoryName(target)!);
  if(!File.Exists(target)){
   var tmp=target+"."+Guid.NewGuid()+".tmp";
   try{using(var output=File.Create(tmp))source.CopyTo(output);File.Move(tmp,target);}
   finally{File.Delete(tmp);}
  }
  return file;
 }
}

internal sealed class DesktopShaderRun(string root)
{
 int failed,loaded;
 internal void Observe(string line){
  if(line.Contains("Failed to load shaderpack",StringComparison.OrdinalIgnoreCase) ||
     line.Contains("Failed to create shader rendering pipeline",StringComparison.OrdinalIgnoreCase) ||
     line.Contains("Shader compilation failed",StringComparison.OrdinalIgnoreCase) ||
     line.Contains("Failed to load shader pack",StringComparison.OrdinalIgnoreCase))
   Interlocked.Exchange(ref failed,1);
  if(line.Contains("Using shaderpack:",StringComparison.OrdinalIgnoreCase)||
     line.Contains("Using shader pack:",StringComparison.OrdinalIgnoreCase))
   Interlocked.Exchange(ref loaded,1);
 }
 internal string? Finish(GameInstance game){
  try{
   var state=DesktopShaderState.Read(root);
   if(state==null||string.IsNullOrEmpty(state.Pack)||state.Status!="待启动验证"||
      root!=InstancePaths.Game(game)||DesktopShaderState.Current(root)!=state.Pack)return null;
   if(failed!=0){
    var old=LocalShaderCatalog.Read(root).Any(p=>p.Name==state.Previous && p.Name!=state.Pack)?state.Previous:"";
    LocalResourceOperations.SelectShader(game,old==""?null:old);
    var result=old==""?"光影加载失败，已关闭光影":"光影加载失败，已恢复之前的光影";
    new DesktopShaderState("Manual",old,"",result).Save(root);
    return result;
   }
   if(loaded!=0)(state with{Status="日志已检测到光影包"}).Save(root);
  }catch(Exception e){return "无法更新光影结果："+e.Message;}
  return null;
 }
}
