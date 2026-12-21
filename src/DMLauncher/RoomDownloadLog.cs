using System.IO;
namespace DMLauncher;
internal sealed class RoomDownloadLog : IProgress<string>
{
 readonly IProgress<string>? target;
 readonly string? path;
 readonly System.Diagnostics.Stopwatch clock=System.Diagnostics.Stopwatch.StartNew();
 readonly object gate=new();
 internal RoomDownloadLog(string data,IProgress<string>? target)
 {
  this.target=target;
  try
  {
   var folder=InstancePaths.Inside(data,"logs");Directory.CreateDirectory(folder);
   if((File.GetAttributes(folder)&FileAttributes.ReparsePoint)!=0)return;
   path=Path.Combine(folder,"room-download-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N")+".log");
   File.WriteAllText(path,"DM Launcher R37 · room download · "+DateTimeOffset.Now+Environment.NewLine);
  }
  catch(Exception ex)when(ex is IOException or UnauthorizedAccessException){ }
 }
 public void Report(string message)
 {
  lock(gate)
  {
   try{if(path is not null&&new FileInfo(path).Length<524288)File.AppendAllText(path,$"{clock.Elapsed.TotalSeconds:0.000}s "+MainWindow.RedactDiagnostic(message)+Environment.NewLine);}
   catch(Exception ex)when(ex is IOException or UnauthorizedAccessException){ }
  }
  target?.Report(message);
 }
}
