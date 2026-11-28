using System.Diagnostics;
using System.IO;

namespace DMLauncher;

internal static class BeforeLaunchRunner
{
 internal static IEnumerable<CmlLib.Core.ProcessBuilder.MArgument> Arguments(string value)
  =>value.Split(new[]{(char)13,(char)10},StringSplitOptions.RemoveEmptyEntries).Where(line=>!string.IsNullOrWhiteSpace(line))
    .Select(line=>new CmlLib.Core.ProcessBuilder.MArgument(line.Trim()));

 internal static async Task Run(LauncherOptions options,CancellationToken token)
 {
  if(!options.BeforeLaunchEnabled)return;
  LauncherSettings.Validate(options);
  var start=new ProcessStartInfo(options.BeforeLaunchExecutable){UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=Path.GetDirectoryName(options.BeforeLaunchExecutable)!};
  foreach(var argument in options.BeforeLaunchArguments.Split(new[]{(char)13,(char)10},StringSplitOptions.RemoveEmptyEntries))start.ArgumentList.Add(argument);
  using var job=new OwnedProcessJob();
  using var process=new Process{StartInfo=start};
  using var deadline=CancellationTokenSource.CreateLinkedTokenSource(token);
  deadline.CancelAfter(TimeSpan.FromSeconds(options.BeforeLaunchTimeout));
  var started=false;
  try
  {
   token.ThrowIfCancellationRequested();
   if(!process.Start())throw new IOException("启动前任务无法启动。");
   started=true;
   job.Attach(process);
   await process.WaitForExitAsync(deadline.Token);
   if(process.ExitCode!=0)throw new IOException("启动前任务失败，退出码 "+process.ExitCode+"。");
  }
  catch(OperationCanceledException) when(!token.IsCancellationRequested){throw new TimeoutException("启动前任务超过等待上限。");}
  finally{if(started){try{if(!process.HasExited){process.Kill(entireProcessTree:true);await process.WaitForExitAsync();}}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}}}
 }
}
