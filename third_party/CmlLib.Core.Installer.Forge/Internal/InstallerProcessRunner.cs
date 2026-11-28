using System.Diagnostics;

namespace CmlLib.Core.Installer.Forge.Internal;

internal static class InstallerProcessRunner
{
 public static async Task<int> Run(Process process, IProgress<string>? output, CancellationToken cancellationToken)
 {
  cancellationToken.ThrowIfCancellationRequested();
  process.StartInfo.UseShellExecute = false;
  process.StartInfo.CreateNoWindow = true;
  process.StartInfo.WindowStyle = ProcessWindowStyle.Hidden;
  process.StartInfo.RedirectStandardOutput = true;
  process.StartInfo.RedirectStandardError = true;
  process.StartInfo.StandardOutputEncoding = System.Text.Encoding.UTF8;
  process.StartInfo.StandardErrorEncoding = System.Text.Encoding.UTF8;
  process.Start();
  using var stop = cancellationToken.Register(() =>
  {
   try { if (!process.HasExited) process.Kill(entireProcessTree: true); }
   catch (InvalidOperationException) { }
   catch (System.ComponentModel.Win32Exception) { }
  });
  var stdout = Drain(process.StandardOutput, output, cancellationToken);
  var stderr = Drain(process.StandardError, output, cancellationToken);
  try
  {
   await Task.WhenAll(process.WaitForExitAsync(cancellationToken), stdout, stderr).ConfigureAwait(false);
   cancellationToken.ThrowIfCancellationRequested();
   return process.ExitCode;
  }
  catch
  {
   if (!process.HasExited)
   {
    try { process.Kill(entireProcessTree: true); }
    catch (InvalidOperationException) when (process.HasExited) { }
    using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(5));
    try { await process.WaitForExitAsync(deadline.Token).ConfigureAwait(false); }
    catch (OperationCanceledException) { }
   }
   try { await Task.WhenAll(stdout, stderr).WaitAsync(TimeSpan.FromSeconds(5)).ConfigureAwait(false); }
   catch (Exception) { }
   throw;
  }
 }

 static async Task Drain(StreamReader reader, IProgress<string>? output, CancellationToken token)
 {
  while (await reader.ReadLineAsync(token).ConfigureAwait(false) is { } line) output?.Report(line);
 }
}
