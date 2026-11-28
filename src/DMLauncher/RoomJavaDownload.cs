using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;

namespace DMLauncher;

internal sealed record InstalledRoomJava(string Executable, RoomJavaVersion Version);

internal static class RoomJavaDownload
{
 const long MaxArchiveBytes = 256L * 1024 * 1024;
 const long MaxExpandedBytes = 1024L * 1024 * 1024;
 static readonly HttpClient Client = new() { Timeout = TimeSpan.FromSeconds(30) };

 static string? ArchitectureName => RuntimeInformation.OSArchitecture switch
 {
  Architecture.X64 => "x64", Architecture.Arm64 => "aarch64", Architecture.X86 => "x86", _ => null
 };
 internal static bool CanInstall(int major) => major is >= 8 and <= 100 && ArchitectureName is not null;
 internal static string CacheRoot(string data) => Path.Combine(Path.GetFullPath(data), "room-java");

 internal static async Task<InstalledRoomJava> InstallAsync(string data, int major, IProgress<string>? progress, CancellationToken token)
 {
  token.ThrowIfCancellationRequested();
  if (!CanInstall(major)) throw new InvalidDataException("当前 Java 版本或系统架构不支持下载。");
  var architecture = ArchitectureName!;
  var version = major.ToString(CultureInfo.InvariantCulture);
  var root = CacheRoot(data);
  var target = Path.Combine(root, $"temurin-{version}-{architecture}");
  if (Directory.Exists(target))
  {
   RequireOrdinaryDirectory(root);
   progress?.Report("正在验证已下载的 Java…");
   return await VerifyAsync(target, major, token).ConfigureAwait(false);
  }

  using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
  deadline.CancelAfter(TimeSpan.FromMinutes(8));
  var work = deadline.Token;
  string? pending = null;
  try
  {
   progress?.Report("正在查询 Eclipse Temurin 官方版本…");
   var metadata = $"https://api.adoptium.net/v3/assets/latest/{version}/hotspot?architecture={architecture}&image_type=jre&os=windows&vendor=eclipse";
   var (address, checksum, size) = await ReadPackageAsync(metadata, major, architecture, work).ConfigureAwait(false);
   Directory.CreateDirectory(root);
   RequireOrdinaryDirectory(root);
   pending = Path.Combine(root, ".pending-" + Guid.NewGuid().ToString("N"));
   var runtime = Path.Combine(pending, "runtime");
   Directory.CreateDirectory(runtime);
   var archive = Path.Combine(pending, "java.zip");
   progress?.Report($"正在下载 Java {major}（约 {size / (1024 * 1024d):F0} MB）…");
   using (var response = await Client.GetAsync(address, HttpCompletionOption.ResponseHeadersRead, work).ConfigureAwait(false))
   {
    response.EnsureSuccessStatusCode();
    if (response.RequestMessage?.RequestUri is not { Scheme: "https" } final
     || final.Host is not ("github.com" or "release-assets.githubusercontent.com" or "objects.githubusercontent.com"))
     throw new InvalidDataException("Java 下载地址无法验证。");
    using var input = await response.Content.ReadAsStreamAsync(work).ConfigureAwait(false);
    using var output = new FileStream(archive, FileMode.CreateNew, FileAccess.Write, FileShare.None, 65536, FileOptions.Asynchronous);
    await CopyExactlyAsync(input, output, size, work, progress).ConfigureAwait(false);
   }
   progress?.Report("正在校验 Java 下载文件…");
   using (var downloaded = File.OpenRead(archive))
   {
    var actual = Convert.ToHexString(await SHA256.HashDataAsync(downloaded, work).ConfigureAwait(false));
    if (!string.Equals(actual, checksum, StringComparison.OrdinalIgnoreCase))
     throw new InvalidDataException("Java 下载文件的 SHA-256 校验失败。");
    downloaded.Position = 0;
    progress?.Report("正在解压到启动器目录…");
    await ExtractAsync(downloaded, runtime, work).ConfigureAwait(false);
   }
   progress?.Report("正在实测 Java 版本…");
   var verified = await VerifyAsync(runtime, major, work).ConfigureAwait(false);
   work.ThrowIfCancellationRequested();
   for (var attempt = 0; ; attempt++)
   {
    try { Directory.Move(runtime, target); break; }
    catch (IOException) when (Directory.Exists(target))
    { return await VerifyAsync(target, major, work).ConfigureAwait(false); }
    catch (IOException ex) when (attempt < 4 && (ex.HResult & 0xffff) is 5 or 32 or 33)
    { await Task.Delay(TimeSpan.FromMilliseconds(150 * (attempt + 1)), work).ConfigureAwait(false); }
   }
   return verified with { Executable = Path.Combine(target, "bin", "java.exe") };
  }
  catch (OperationCanceledException) when (!token.IsCancellationRequested)
  { throw new TimeoutException("Java 下载或安装超时。"); }
  finally
  {
   if (pending is not null && Directory.Exists(pending)
    && Path.GetDirectoryName(Path.GetFullPath(pending)) == root && Path.GetFileName(pending).StartsWith(".pending-", StringComparison.Ordinal))
    Directory.Delete(pending, recursive: true);
  }
 }

 static async Task<(Uri Address, string Checksum, long Size)> ReadPackageAsync(
  string metadata, int major, string architecture, CancellationToken token)
 {
  using var response = await Client.GetAsync(metadata, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false);
  response.EnsureSuccessStatusCode();
  using var stream = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
  var buffer = new byte[256 * 1024 + 1];
  var read = await stream.ReadAtLeastAsync(buffer, buffer.Length, false, token).ConfigureAwait(false);
  if (read == buffer.Length) throw new InvalidDataException("Java 版本信息过大。");
  using var document = JsonDocument.Parse(buffer.AsMemory(0, read));
  if (document.RootElement.ValueKind == JsonValueKind.Array)
   foreach (var asset in document.RootElement.EnumerateArray())
   {
    var releaseMajor = Property(Property(asset, "version"), "major");
    var binary = Property(asset, "binary");
    var package = Property(binary, "package");
    var length = Property(package, "size");
    var checksum = Text(package, "checksum");
    if (releaseMajor.ValueKind == JsonValueKind.Number && releaseMajor.TryGetInt32(out var found) && found == major
     && Text(asset, "vendor") == "eclipse" && Text(binary, "os") == "windows" && Text(binary, "architecture") == architecture
     && Text(binary, "image_type") == "jre" && Text(binary, "jvm_impl") == "hotspot"
     && Uri.TryCreate(Text(package, "link"), UriKind.Absolute, out var address)
     && address.Scheme == "https" && address.Host == "github.com"
     && address.AbsolutePath.StartsWith($"/adoptium/temurin{major}-binaries/releases/download/", StringComparison.Ordinal)
     && address.AbsolutePath.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)
     && checksum is { Length: 64 } && checksum.All(char.IsAsciiHexDigit)
     && length.ValueKind == JsonValueKind.Number && length.TryGetInt64(out var size) && size is > 0 and <= MaxArchiveBytes)
     return (address, checksum, size);
   }
  throw new InvalidDataException("官方没有返回适用于本机的 Java 安装包。");
 }

 internal static async Task ExtractAsync(Stream archive, string destination, CancellationToken token)
 {
  using var zip = new ZipArchive(archive, ZipArchiveMode.Read, leaveOpen: true);
  if (zip.Entries.Count > 12000) throw new InvalidDataException("Java 安装包包含过多条目。");
  string? packageRoot = null;
  long expanded = 0;
  foreach (var entry in zip.Entries)
  {
   token.ThrowIfCancellationRequested();
   var name = entry.FullName.Replace('\\', '/');
   var isDirectory = name.EndsWith('/');
   var parts = (isDirectory ? name[..^1] : name).Split('/');
   if (parts.Any(part => part.Length == 0 || part.EndsWith('.') || part.EndsWith(' ')
    || part.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || part.Contains(':'))
    || ((entry.ExternalAttributes >> 16) & 0xf000) == 0xa000)
    throw new InvalidDataException("Java 安装包含有不安全的路径。");
   packageRoot ??= parts[0];
   if (parts[0] != packageRoot || (parts.Length == 1 && !isDirectory))
    throw new InvalidDataException("Java 安装包结构无效。");
   if (parts.Length == 1) continue;
   var target = Path.Combine(destination, Path.Combine(parts[1..]));
   if (isDirectory) { Directory.CreateDirectory(target); continue; }
   if (entry.Length < 0 || entry.Length > MaxExpandedBytes - expanded)
    throw new InvalidDataException("Java 安装包解压后过大。");
   expanded += entry.Length;
   Directory.CreateDirectory(Path.GetDirectoryName(target)!);
   using var source = entry.Open();
   using var output = new FileStream(target, FileMode.CreateNew, FileAccess.Write, FileShare.None, 65536, FileOptions.Asynchronous);
   await CopyExactlyAsync(source, output, entry.Length, token).ConfigureAwait(false);
  }
 }

 static async Task CopyExactlyAsync(Stream input, Stream output, long size, CancellationToken token,IProgress<string>? progress=null)
 {
  var buffer = new byte[65536];
  var total=size;var clock=System.Diagnostics.Stopwatch.StartNew();double lastReport=-1;
  while (true)
  {
   using var idle=CancellationTokenSource.CreateLinkedTokenSource(token);
   if(progress is not null)idle.CancelAfter(TimeSpan.FromSeconds(30));
   int count;
   try{count=await input.ReadAsync(buffer.AsMemory(),idle.Token).ConfigureAwait(false);}
   catch(OperationCanceledException) when(!token.IsCancellationRequested){throw new TimeoutException("Java 下载连续 30 秒没有收到数据，请检查网络后重试。");}
   if (count == 0) break;
   if (count > size) throw new InvalidDataException("Java 文件长度与记录不符。");
   await output.WriteAsync(buffer.AsMemory(0, count), token).ConfigureAwait(false);
   size -= count;
   if(progress is not null && (clock.Elapsed.TotalSeconds-lastReport>=0.5 || size==0)){lastReport=clock.Elapsed.TotalSeconds;var received=total-size;progress.Report($"Java 下载 {received/1048576d:F1} / {total/1048576d:F1} MB · {received/Math.Max(clock.Elapsed.TotalSeconds,0.1)/1024:F0} KB/s · {(total==0?100:100d*received/total):F0}%");}
  }
  if (size != 0) throw new InvalidDataException("Java 文件未完整下载或解压。");
 }

 static async Task<InstalledRoomJava> VerifyAsync(string directory, int major, CancellationToken token)
 {
  RequireOrdinaryDirectory(directory);
  var bin = Path.Combine(directory, "bin");
  RequireOrdinaryDirectory(bin);
  var executable = Path.Combine(bin, "java.exe");
  if ((File.GetAttributes(executable) & FileAttributes.ReparsePoint) != 0)
   throw new InvalidDataException("Java 可执行文件位置无法验证。");
  var version = await RoomJavaProbe.ReadAsync(executable, token).ConfigureAwait(false);
  if (version.Major != major) throw new InvalidDataException("下载的 Java 主版本与房间要求不符。");
  return new(executable, version);
 }

 static void RequireOrdinaryDirectory(string path)
 {
  if (!Directory.Exists(path) || (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
   throw new InvalidDataException("Java 存放目录无法验证。");
 }

 static JsonElement Property(JsonElement value, string name) =>
  value.ValueKind == JsonValueKind.Object && value.TryGetProperty(name, out var property) ? property : default;
 static string? Text(JsonElement value, string name) =>
  Property(value, name) is { ValueKind: JsonValueKind.String } property ? property.GetString() : null;
}
