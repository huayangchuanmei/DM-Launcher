using System.Diagnostics;
using System.IO;
namespace DMLauncher;

// Drain both pipes from process start, including failures before Minecraft's logger starts.
internal sealed class GameProcessLog : IDisposable
{
 readonly object gate = new();
 readonly StreamWriter writer;
 readonly Func<string,string> redact;
 long written;
 internal Action<string>? Observed {get;set;}
 internal GameProcessLog(Process process, string directory, Func<string,string> redact)
 {
  this.redact = redact;
  var path=InstancePaths.Inside(directory,"logs/dm-launch.log");Directory.CreateDirectory(Path.GetDirectoryName(path)!);
  writer = new StreamWriter(new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.ReadWrite)) { AutoFlush = true };
  process.StartInfo.RedirectStandardOutput = true;
  process.StartInfo.RedirectStandardError = true;
  process.OutputDataReceived += (_, e) => Write(e.Data);
  process.ErrorDataReceived += (_, e) => Write(e.Data);
 }
 internal void Begin(Process process) { process.BeginOutputReadLine(); process.BeginErrorReadLine(); }
 internal void Write(string? line)
 {
  if (line is null) return;
  if(line.Contains("Server thread/INFO")&&!line.Contains("[CHAT]")){
   if(line.EndsWith(" joined the game",StringComparison.Ordinal))AvatarEvents.Signal("greet");
   else if(line.EndsWith(" left the game",StringComparison.Ordinal))AvatarEvents.Signal("bye");
  }
  var safe=redact(line);
  try{Observed?.Invoke(safe);}catch(InvalidOperationException){ }
  lock(gate)
  {
   if(written > 4 * 1024 * 1024) return;
   try { writer.WriteLine(safe); written+=safe.Length; }
   catch (Exception ex) when(ex is IOException or ObjectDisposedException) { }
  }
 }
 public void Dispose() { lock(gate) writer.Dispose(); }
}
