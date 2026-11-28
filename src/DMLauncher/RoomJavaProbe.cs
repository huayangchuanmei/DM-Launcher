using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace DMLauncher;

internal sealed record RoomJavaVersion(int Major, string Version);

internal static partial class RoomJavaProbe
{
 const string VersionPattern = "[0-9]+(?:\\.[0-9]+)*(?:_[0-9]+)?(?:[-+][0-9A-Za-z.+-]+)?";
 [GeneratedRegex("^(?:openjdk|java) version \"(?<version>" + VersionPattern + ")\"", RegexOptions.Multiline | RegexOptions.CultureInvariant)]
 private static partial Regex VersionLine();
 [GeneratedRegex("\\A" + VersionPattern + "\\z", RegexOptions.CultureInvariant)]
 private static partial Regex VersionToken();

 internal static RoomJavaVersion? Parse(string output) => ParseVersion(VersionLine().Match(output).Groups["version"].Value);

 internal static RoomJavaVersion? ParseVersion(string version)
 {
  if (version.Length is 0 or > 80 || !VersionToken().IsMatch(version)) return null;
  var start = version.StartsWith("1.", StringComparison.Ordinal) ? 2 : 0;
  var end = start;
  while (end < version.Length && char.IsAsciiDigit(version[end])) end++;
  return int.TryParse(version.AsSpan(start, end - start), NumberStyles.None, CultureInfo.InvariantCulture, out var major)
   && major > 0 ? new(major, version) : null;
 }

 internal static async Task<RoomJavaVersion> ReadAsync(string executable, CancellationToken token)
 {
  token.ThrowIfCancellationRequested();
  if (!Path.IsPathFullyQualified(executable) || !string.Equals(Path.GetFileName(executable), "java.exe", StringComparison.OrdinalIgnoreCase))
   throw new ArgumentException("请选择已安装 Java 的 java.exe。", nameof(executable));
  if (!File.Exists(executable)) throw new FileNotFoundException("未找到选定的 Java 文件。");

  var start = new ProcessStartInfo(executable)
  {
   UseShellExecute = false,
   CreateNoWindow = true,
   RedirectStandardOutput = true,
   RedirectStandardError = true
  };
  start.ArgumentList.Add("-version");
  start.Environment.Remove("JAVA_TOOL_OPTIONS");
  start.Environment.Remove("_JAVA_OPTIONS");
  start.Environment.Remove("JDK_JAVA_OPTIONS");
  using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
  timeout.CancelAfter(TimeSpan.FromSeconds(5));
  using var process = Process.Start(start) ?? throw new InvalidOperationException("无法检测 Java。");
  var stdout = ReadOutputAsync(process.StandardOutput, timeout.Token);
  var stderr = ReadOutputAsync(process.StandardError, timeout.Token);
  try
  {
   await Task.WhenAll(process.WaitForExitAsync(timeout.Token), stdout, stderr).ConfigureAwait(false);
   if (process.ExitCode == 0 && (Parse(await stderr) ?? Parse(await stdout)) is { } version) return version;
   throw new InvalidDataException("未能读取 Java 版本。");
  }
  catch (OperationCanceledException) when (!token.IsCancellationRequested)
  {
   throw new TimeoutException("Java 检测超时。");
  }
  finally
  {
   try { if (!process.HasExited) process.Kill(entireProcessTree: true); }
   catch (InvalidOperationException) { }
   catch (Win32Exception) { }
  }
 }

 static async Task<string> ReadOutputAsync(StreamReader reader, CancellationToken token)
 {
  const int limit = 8192;
  var result = new StringBuilder();
  var buffer = new char[512];
  while (true)
  {
   var count = await reader.ReadAsync(buffer.AsMemory(), token).ConfigureAwait(false);
   if (count == 0) return result.ToString();
   if (result.Length + count > limit) throw new InvalidDataException("Java 版本输出过长。");
   result.Append(buffer, 0, count);
  }
 }
}
