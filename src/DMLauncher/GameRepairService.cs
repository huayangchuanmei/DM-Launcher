using System.IO;
using System.Text;
using System.Text.Json;
using CmlLib.Core.Auth;
using CmlLib.Core.ProcessBuilder;
using CmlLib.Core.Version;
using CmlLib.Core.Installer.Forge;
namespace DMLauncher;

internal sealed record RepairStageResult(string Id,string Title,string Outcome,int Changes,IReadOnlyList<string> Problems);
internal sealed record GameRepairResult(bool RuntimeReady,int Changes,string? ModBackup,IReadOnlyList<string> Remaining,string ReportFile)
{internal IReadOnlyList<RepairStageResult> Steps{get;init;}=[];}
internal static class GameRepairService
{
 internal static async Task<GameRepairResult> RunAsync(string data,GameInstance instance,IProgress<string> progress,CancellationToken token)
 {
  instance=instance with{SettingsDirectory=data};
  var root=InstancePaths.Game(instance);using var guard=GameRepairGuard.Acquire(root);
  var lines=new List<string>{"实例："+instance.Name,"检测时间："+DateTimeOffset.Now.ToString("u")};var remaining=new List<string>();
  void Log(string text){lines.Add(text);progress.Report(text);}
  var ready=false;var changes=0;string? backup=null;var major=0;string? executable=null;RoomEnvironment? profile=null;
  var steps=new List<RepairStageResult>();bool modsBlocked=false;bool componentReady=true;
  void Stage(string id,string title,int count,IEnumerable<string>? issues=null)
  {
   var problems=(issues??[]).Select(MainWindow.RedactDiagnostic).ToArray();var outcome=problems.Length>0?"未完成":count>0?"已自动修复":"复检通过";
   steps.Add(new(id,title,outcome,count,problems));Log("【"+title+"】"+outcome+(count>0?$" · {count} 项":""));
  }
  try
  {
   var resumed=0;
   while(ModRepairTransaction.Latest(root,true) is {} pending)
   {
    token.ThrowIfCancellationRequested();if(resumed>=20)throw new IOException("未完成的修复记录过多，请先检查备份目录。");
    Log("正在自动恢复上次中断的 Mod 修复，再继续检测…");ModRepairTransaction.Restore(root,pending);resumed++;
   }
   changes+=resumed;Stage("recovery","中断恢复",resumed);
  }
  catch(OperationCanceledException)when(token.IsCancellationRequested){throw;}
  catch(Exception ex){modsBlocked=true;var issue="上次修复恢复未完成："+ex.Message;remaining.Add(issue);Stage("recovery","中断恢复",0,[issue]);}
  try
  {
   token.ThrowIfCancellationRequested();var component=BundledComponentRepair.EnsureRoomAdapter(data);
   if(component.Written){Log("已从程序内置的校验副本恢复联机组件，无需重新下载软件。");changes++;}
   else if(component.UsedRecoveryCopy)Log("正在使用已恢复的联机组件校验副本，复检通过。");
   Stage("component","内置组件",component.Written?1:0);
  }
  catch(OperationCanceledException)when(token.IsCancellationRequested){throw;}
  catch(Exception ex){componentReady=false;var issue="内置组件未修复："+ex.Message;remaining.Add(issue);Stage("component","内置组件",0,[issue]);}
  long lastFileUpdate=0;
  void FileUpdate(string prefix,int completed,int total,string? name)
  {
   var now=Environment.TickCount64;var previous=Interlocked.Read(ref lastFileUpdate);
   if(now-previous<150 && completed!=total || Interlocked.CompareExchange(ref lastFileUpdate,now,previous)!=previous)return;
   progress.Report($"{prefix} {completed}/{total} · {name}");
  }
  try
  {
   profile=(await RoomEnvironment.ReadSnapshotAsync(instance,token,false).ConfigureAwait(false)).Profile;
   var launcher=ReliableGameLauncher.Create(instance.GameDirectory,data);var version=await RetryAsync(async()=>await ReliableGameLauncher.GetVersionAsync(launcher,instance.VersionId,token).ConfigureAwait(false),progress,token).ConfigureAwait(false);
   var declared=version.GetInheritedProperty(v=>v.JavaVersion)?.MajorVersion;major=int.TryParse(declared,out var parsed)?parsed:8;
   var options=LauncherSettings.Load(data,instance.Id);Log($"正在检测 Java {major}…");
   if(options.JavaPath.Length>0)
    try{if((await RoomJavaProbe.ReadAsync(options.JavaPath,token).ConfigureAwait(false)).Major==major)executable=options.JavaPath;}
    catch(Exception ex) when(ex is IOException or TimeoutException or System.ComponentModel.Win32Exception or InvalidDataException){ }
   if(executable is null)
    foreach(var installed in RoomJavaDiscovery.FindInstalled(major,token,RoomJavaDownload.CacheRoot(data)))
     try{if((await RoomJavaProbe.ReadAsync(installed.Executable,token).ConfigureAwait(false)).Major==major){executable=installed.Executable;break;}}
     catch(Exception ex) when(ex is IOException or TimeoutException or System.ComponentModel.Win32Exception or InvalidDataException){ }
   executable??=(await RoomJavaDownload.InstallAsync(data,major,progress,token).ConfigureAwait(false)).Executable;
   if(options.JavaPath!=executable){options=options with{JavaPath=executable};LauncherSettings.Save(data,options,instance.Id);changes++;Log($"已配置匹配的 Java {major}。");}else Log($"Java {major} 检查通过。");
   Log("正在自动验证 Java 自定义参数，识别当前 Java 不支持的选项…");
   var arguments=await JvmArgumentRepair.RunAsync(data,instance,executable,options,token).ConfigureAwait(false);options=arguments.Options;changes+=arguments.Changes;
   foreach(var action in arguments.Actions)Log(action);remaining.AddRange(arguments.Problems);Stage("jvm","启动参数",arguments.Changes,arguments.Problems);
   ReliableGameLauncher.UseExistingJava(launcher);
   launcher.FileProgressChanged+=(_,e)=>FileUpdate("正在校验运行文件",e.ProgressedTasks,e.TotalTasks,e.Name);
   using(var process=await RetryAsync(async()=>await ReliableGameLauncher.InstallAndBuildProcessAsync(launcher,version,new MLaunchOption{ArgumentDictionary=new Dictionary<string,string>{["game_directory"]=root},ExtraJvmArguments=BeforeLaunchRunner.Arguments(options.ExtraJvmArguments),ExtraGameArguments=BeforeLaunchRunner.Arguments(options.ExtraGameArguments),JavaPath=executable,MaximumRamMb=LauncherSettings.Memory(options),Session=MSession.CreateOfflineSession("RepairCheck")},token).ConfigureAwait(false),progress,token).ConfigureAwait(false)){var normalized=LaunchLibraryCompatibility.Normalize(process.StartInfo,ReliableGameLauncher.LibraryRoot(instance.GameDirectory,data));if(normalized>0){Log($"已排除 {normalized} 项与加载器模块路径冲突的旧运行库（保留原文件）。");changes+=normalized;}}
   var repairedFiles=ReliableGameLauncher.RepairedFiles(launcher);changes+=repairedFiles.Count;
   foreach(var file in repairedFiles.Take(20))Log("已自动补齐或重新获取运行文件："+Path.GetFileName(file));
   if(repairedFiles.Count>20)Log($"另有 {repairedFiles.Count-20} 个运行文件已自动恢复。");
   var library=ReliableGameLauncher.LibraryRoot(instance.GameDirectory,data);
   var rebuilt=await ForgeRuntimeRepair.EnsureAsync(instance,library,async()=>
   {
    if(profile.Loader is not ("Forge" or "NeoForge")||profile.LoaderVersion is null)throw new IOException("无法确定原加载器版本，已保留原文件。请重新安装此游戏版本。");
    Log("正在重建 "+profile.Loader+" "+profile.LoaderVersion+" 的运行文件…");
    var installOptions=new ForgeInstallOptions{JavaPath=executable,SkipIfAlreadyInstalled=false,CancellationToken=token,FileProgress=new Progress<CmlLib.Core.Installers.InstallerProgressChangedEventArgs>(e=>FileUpdate("加载器修复",e.ProgressedTasks,e.TotalTasks,e.Name))};
    if(profile.Loader=="NeoForge")await new CmlLib.Core.Installer.NeoForge.NeoForgeInstaller(launcher).Install(profile.GameVersion,profile.LoaderVersion,installOptions).ConfigureAwait(false);
    else await new ForgeInstaller(launcher).Install(profile.GameVersion,profile.LoaderVersion.StartsWith(profile.GameVersion+"-")?profile.LoaderVersion[(profile.GameVersion.Length+1)..]:profile.LoaderVersion,installOptions).ConfigureAwait(false);
   },token).ConfigureAwait(false);
   Log(rebuilt?"加载器运行文件已重建并复检通过。":"游戏运行文件及加载器检查通过。");if(rebuilt)changes++;Stage("runtime","Java 与运行文件",repairedFiles.Count+(rebuilt?1:0));ready=componentReady&&!modsBlocked&&arguments.Problems.Count==0;
  }
  catch(OperationCanceledException)when(token.IsCancellationRequested){throw;}
  catch(Exception ex){var message="运行环境未修复完成："+MainWindow.RedactDiagnostic(ex.Message);remaining.Add(message);Log(message);Stage("runtime","Java 与运行文件",0,[message]);}
  if(profile is not null && major>0 && !modsBlocked)
   try
   {
    var loaderVersion=profile.LoaderVersion;if(profile.Loader=="Forge" && loaderVersion?.StartsWith(profile.GameVersion+"-")==true)loaderVersion=loaderVersion[(profile.GameVersion.Length+1)..];
    var result=await ModRepairService.RunAsync(data,instance with{Version=profile.GameVersion,Loader=profile.Loader},loaderVersion,major,progress,token).ConfigureAwait(false);
    changes+=result.Changes;backup=result.Backup;remaining.AddRange(result.Problems);Log($"Mod 处理完成：已修复 {result.Changes} 个文件，剩余 {result.Problems.Count} 项问题。");
    Stage("mods","Mod 与前置",result.Changes,result.Problems);if(result.Actions is not null)foreach(var action in result.Actions)Log(action);
    if(backup is not null)Log("Mod 原文件备份及恢复记录："+backup);
   }
   catch(OperationCanceledException)when(token.IsCancellationRequested){throw;}
   catch(Exception ex){var issue="Mod 修复未完成："+MainWindow.RedactDiagnostic(ex.Message)+"。网络下载失败时可稍后重试；如提示回退未完成，请按备份记录恢复。";remaining.Add(issue);Stage("mods","Mod 与前置",0,[issue]);}
   if(!modsBlocked)try{var resources=ModResourceRepair.Run(instance,token);changes+=resources.Changes;backup=resources.Backup??backup;remaining.AddRange(resources.Problems);Stage("mod-resources","模组资源说明",resources.Changes,resources.Problems);foreach(var action in resources.Actions??[])Log(action);if(resources.Backup is not null)Log("资源说明修复备份："+resources.Backup);}
   catch(OperationCanceledException)when(token.IsCancellationRequested){throw;}
   catch(Exception ex){var issue="资源说明检查未完成："+MainWindow.RedactDiagnostic(ex.Message);remaining.Add(issue);Stage("mod-resources","模组资源说明",0,[issue]);}
  try{var graphics=GraphicsRepair.Run(root,token);changes+=graphics.Changes;remaining.AddRange(graphics.Problems);Stage("graphics","光影与材质",graphics.Changes,graphics.Problems);foreach(var action in graphics.Actions)Log(action);Log("资源包与光影启用配置检查完成。");}
  catch(OperationCanceledException)when(token.IsCancellationRequested){throw;}catch(Exception ex){var issue="光影/资源包检查未完成："+MainWindow.RedactDiagnostic(ex.Message);remaining.Add(issue);Stage("graphics","光影与材质",0,[issue]);}
  foreach(var expected in new[]{("jvm","启动参数"),("mods","Mod 与前置"),("mod-resources","模组资源说明"),("graphics","光影与材质")})
   if(!steps.Any(step=>step.Id==expected.Item1)){steps.Add(new(expected.Item1,expected.Item2,"未执行",0,["依赖的前置检查尚未完成；原因见未解决问题。"]));Log("【"+expected.Item2+"】尚未执行，等待前置问题解决。");}
  foreach(var issue in remaining)Log("仍需处理："+issue);
  try{ReadRecentFailure(root,Log);}catch(Exception ex)when(ex is IOException or UnauthorizedAccessException or InvalidDataException){Log("运行日志无法读取："+MainWindow.RedactDiagnostic(ex.Message));}
  Log(remaining.Count==0?"文件与依赖复检通过，尚未验证游戏启动。请点击「启动验证」。":"存在未解决问题，不能确认游戏可正常启动。请按上面的具体提示处理。");
  var report=InstancePaths.Inside(root,"logs/dm-repair-report.txt");Directory.CreateDirectory(Path.GetDirectoryName(report)!);
  File.WriteAllText(report,MainWindow.RedactDiagnostic(string.Join(Environment.NewLine,lines)),Encoding.UTF8);
  var summary=new {Schema=1,Instance=instance.Id,GameVersion=instance.Version,Created=DateTimeOffset.Now,RuntimeReady=ready,Outcome=remaining.Count==0?"AwaitingLaunchVerification":"Unresolved",StartupVerification="尚未验证游戏主菜单",Changes=changes,Steps=steps,Remaining=remaining.Select(MainWindow.RedactDiagnostic).ToArray()};
  File.WriteAllText(InstancePaths.Inside(root,"logs/dm-repair-report.json"),JsonSerializer.Serialize(summary,new JsonSerializerOptions{WriteIndented=true}),Encoding.UTF8);
  return new(ready,changes,backup,remaining,report){Steps=steps};
 }
 // Called only by the explicit main-menu confirmation control, never by file checks.
 internal static void RecordStartupVerified(GameInstance instance)
 {
  var root=InstancePaths.Game(instance);var text=InstancePaths.Inside(root,"logs/dm-repair-report.txt");var json=InstancePaths.Inside(root,"logs/dm-repair-report.json");
  if(File.Exists(json))
  {
   if(new FileInfo(json).Length>4*1024*1024)throw new IOException("修复报告过大，未修改验证状态。");
   var value=System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(json))?.AsObject()??throw new IOException("修复报告无法读取。");
   value["StartupVerification"]="用户确认游戏已进入主菜单";value["Outcome"]="UserConfirmedMainMenu";value["VerifiedAt"]=DateTimeOffset.UtcNow.ToString("O");
   File.WriteAllText(json+".tmp",value.ToJsonString(new JsonSerializerOptions{WriteIndented=true}),Encoding.UTF8);File.Move(json+".tmp",json,true);
  }
  Directory.CreateDirectory(Path.GetDirectoryName(text)!);File.AppendAllText(text,Environment.NewLine+DateTimeOffset.Now+" 用户确认：游戏已进入主菜单，启动验证通过。"+Environment.NewLine);
 }
 static async Task<T> RetryAsync<T>(Func<Task<T>> work,IProgress<string> progress,CancellationToken token)
 {
  for(var attempt=0;;attempt++)
   try{return await work().ConfigureAwait(false);}
   catch(Exception ex) when(attempt<2 && !token.IsCancellationRequested && ex is IOException or System.Net.Http.HttpRequestException or TaskCanceledException)
   {progress.Report("网络传输中断，正在重试 "+(attempt+1)+"/2…");await Task.Delay(TimeSpan.FromSeconds(attempt+1),token).ConfigureAwait(false);}
 }
 static void ReadRecentFailure(string root,Action<string> log)
 {
  var files=new List<string>();foreach(var folder in new[]{"logs","crash-reports"})
  {var directory=InstancePaths.Inside(root,folder);if(Directory.Exists(directory))files.AddRange(Directory.EnumerateFiles(directory).Where(p=>(File.GetAttributes(p)&FileAttributes.ReparsePoint)==0 && (Path.GetFileName(p) is "dm-launch.log" or "latest.log" || p.EndsWith(".txt")&&folder=="crash-reports")));}
  var latest=files.OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();if(latest is null)return;
  using var stream=new FileStream(latest,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);if(stream.Length>65536)stream.Seek(-65536,SeekOrigin.End);
  using var reader=new StreamReader(stream);var text=reader.ReadToEnd();
  log("上次运行记录："+Path.GetFileName(latest)+" · "+File.GetLastWriteTime(latest)+"（历史记录，不代表修复后仍有此错误）");
  var hints=new List<string>();
  if(text.Contains("OutOfMemoryError")||text.Contains("Could not reserve enough space"))hints.Add("日志提示内存不足：在版本设置中调整内存，关闭占用内存的程序；过高和过低都可能导致启动失败。");
  if(text.Contains("UnsupportedClassVersionError"))hints.Add("日志提示 Java 字节码版本不兼容：运行环境已重新匹配；若仍出现，请使用支持当前游戏 Java 版本的 Mod。");
  if(text.Contains("GLFW error")||text.Contains("OpenGL")&&text.Contains("not support"))hints.Add("日志提示显卡/OpenGL 问题：请从显卡厂商更新驱动，或使用硬件支持的游戏版本。");
  if(text.Contains("MixinApplyError")||text.Contains("InjectionError"))hints.Add("日志提示 Mod 注入冲突：优先使用同一游戏与加载器版本的 Mod；仍失败时按异常中的 Mod 名核对兼容性。");
  foreach(var hint in hints)log(hint);
  foreach(var line in text.Split('\n').Where(x=>x.Contains("Caused by:")||x.Contains("Exception in thread")||x.Contains("ERROR")).TakeLast(6))log(MainWindow.RedactDiagnostic(line.Trim()));
 }
}
