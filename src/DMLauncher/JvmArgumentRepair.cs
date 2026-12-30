using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
namespace DMLauncher;
internal sealed record JvmRepairResult(LauncherOptions Options,int Changes,IReadOnlyList<string> Actions,IReadOnlyList<string> Problems);
internal static class JvmArgumentRepair
{
 internal sealed record Backup(string Instance,string Before,string After);
 static string BackupFile(string root,string id)=>InstancePaths.Inside(root,".dm-launch-setting-backups/"+Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(id)))+".json");
 static readonly Regex BooleanOption=new(@"\A-XX:[+-](?<name>[A-Za-z][A-Za-z0-9_]*)\z",RegexOptions.CultureInvariant);
 static readonly Regex RejectedOption=new("(?:Unrecognized|Improperly specified) VM option ['\"](?<name>[^'\"\r\n]+)['\"]",RegexOptions.CultureInvariant);
 static readonly HashSet<string> GcOptions=new(StringComparer.Ordinal){"UseG1GC","UseParallelGC","UseParallelOldGC","UseSerialGC","UseZGC","UseShenandoahGC","UseConcMarkSweepGC","UseParNewGC"};
 internal static async Task<JvmRepairResult> RunAsync(string data,GameInstance instance,string executable,LauncherOptions options,CancellationToken token)
 {
  var lines=options.ExtraJvmArguments.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries).ToList();var actions=new List<string>();var problems=new List<string>();int changes=0;
  foreach(var line in lines.Select(x=>x.Trim()).Where(x=>x.StartsWith("-javaagent:",StringComparison.Ordinal)||x.StartsWith("-agentpath:",StringComparison.Ordinal)))
  {
   var path=line[(line.IndexOf(':')+1)..].Split('=',2)[0].Trim('"');
   try
   {
    if(path.StartsWith(@"\\",StringComparison.Ordinal))problems.Add("无法自动验证网络路径中的自定义 Java 代理，已保留参数。");
    else if(!File.Exists(Path.IsPathFullyQualified(path)?path:Path.GetFullPath(path,InstancePaths.Game(instance))))problems.Add("自定义 Java 代理文件不存在："+Path.GetFileName(path)+"。请在版本设置中重新选择该组件；未擅自删除此参数。");
   }
   catch(Exception ex)when(ex is ArgumentException or NotSupportedException or IOException){problems.Add("自定义 Java 代理路径无法验证，已保留参数。");}
  }
  // Probe only boolean VM switches. Never execute user agents, bootclasspath, native libraries,
  // heap pre-touch, command hooks, recordings or application code while diagnosing flags.
  for(int attempt=0;attempt<12;attempt++)
  {
   token.ThrowIfCancellationRequested();
   var candidates=lines.Where(line=>BooleanOption.IsMatch(line.Trim())&&!line.Trim().EndsWith("AlwaysPreTouch",StringComparison.Ordinal)).ToArray();
   if(candidates.Length==0)break;
   var probe=await Probe(executable,candidates,token).ConfigureAwait(false);if(probe.Code==0)break;
   var rejected=RejectedOption.Match(probe.Error);var name=rejected.Success?rejected.Groups["name"].Value.TrimStart('+','-').Split('=')[0]:null;
   var invalid=name is null?[]:candidates.Where(line=>BooleanOption.Match(line.Trim()).Groups["name"].Value==name).ToArray();
   if(invalid.Length==0&&probe.Error.Contains("Multiple garbage collectors selected",StringComparison.OrdinalIgnoreCase))
    invalid=candidates.Where(line=>line.Trim().StartsWith("-XX:+",StringComparison.Ordinal)&&GcOptions.Contains(BooleanOption.Match(line.Trim()).Groups["name"].Value)).ToArray();
   if(invalid.Length==0){problems.Add("Java 自定义参数验证未通过，未猜测删除其他参数："+probe.Error.Trim());break;}
   foreach(var line in invalid){lines.Remove(line);changes++;actions.Add("已停用当前 Java 明确拒绝或冲突的自定义 JVM 参数："+line.Trim());}
   if(attempt==11)problems.Add("自定义 JVM 参数问题过多，已达到本次自动处理上限，请重新检测。");
  }
  if(changes==0)return new(options,0,actions,problems);
  var after=string.Join(Environment.NewLine,lines);var updated=options with{ExtraJvmArguments=after};
  var file=BackupFile(InstancePaths.Game(instance),instance.Id);Directory.CreateDirectory(Path.GetDirectoryName(file)!);token.ThrowIfCancellationRequested();
  File.WriteAllText(file+".tmp",JsonSerializer.Serialize(new Backup(instance.Id,options.ExtraJvmArguments,after)));File.Move(file+".tmp",file,true);
  LauncherSettings.Save(data,updated,instance.Id);actions.Add("修复前的 JVM 参数已备份，可使用「恢复启动参数备份」。");
  return new(updated,changes,actions,problems);
 }
 internal static bool Restore(string data,GameInstance instance)
 {
  var file=BackupFile(InstancePaths.Game(instance),instance.Id);if(!File.Exists(file))return false;
  if(new FileInfo(file).Length>262144)throw new IOException("启动参数备份过大，未恢复。");
  var saved=JsonSerializer.Deserialize<Backup>(File.ReadAllText(file))??throw new IOException("启动参数备份损坏。");var current=LauncherSettings.Load(data,instance.Id);
  if(saved.Instance!=instance.Id||current.ExtraJvmArguments!=saved.After)throw new IOException("启动参数在修复后已更改，未覆盖您的新设置。");
  LauncherSettings.Save(data,current with{ExtraJvmArguments=saved.Before},instance.Id);return true;
 }
 static async Task<(int Code,string Error)> Probe(string executable,IEnumerable<string> options,CancellationToken token)
 {
  var start=new ProcessStartInfo(executable){UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true,RedirectStandardOutput=true};
  foreach(var name in new[]{"JAVA_TOOL_OPTIONS","_JAVA_OPTIONS","JDK_JAVA_OPTIONS"})start.Environment.Remove(name);
  foreach(var option in options)start.ArgumentList.Add(option.Trim());start.ArgumentList.Add("-version");
  using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);timeout.CancelAfter(TimeSpan.FromSeconds(8));using var process=Process.Start(start)??throw new IOException("无法验证 Java 自定义参数。");
  var error=process.StandardError.ReadToEndAsync(timeout.Token);var output=process.StandardOutput.ReadToEndAsync(timeout.Token);
  try{await Task.WhenAll(process.WaitForExitAsync(timeout.Token),error,output).ConfigureAwait(false);return(process.ExitCode,(await error)+Environment.NewLine+(await output));}
  catch(OperationCanceledException)when(!token.IsCancellationRequested){throw new TimeoutException("Java 自定义参数验证超时，已保留未确认的参数。");}
  finally{if(!process.HasExited){process.Kill(true);await process.WaitForExitAsync(CancellationToken.None).ConfigureAwait(false);}}
 }
}
