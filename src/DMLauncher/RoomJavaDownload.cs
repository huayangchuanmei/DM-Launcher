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
 static readonly HttpClient Client = new(new SocketsHttpHandler{ConnectTimeout=TimeSpan.FromSeconds(15)}) { Timeout = Timeout.InfiniteTimeSpan };
 static readonly System.Collections.Concurrent.ConcurrentDictionary<string,SemaphoreSlim> Installs=new(StringComparer.OrdinalIgnoreCase);

 static string? ArchitectureName => RuntimeInformation.OSArchitecture switch
 {
  Architecture.X64 => "x64", Architecture.Arm64 => "aarch64", Architecture.X86 => "x86", _ => null
 };
 internal static bool CanInstall(int major) => major is >= 8 and <= 100 && ArchitectureName is not null;
 internal static string CacheRoot(string data) => Path.Combine(Path.GetFullPath(data), "room-java");

 internal static async Task<InstalledRoomJava> InstallAsync(string data, int major, IProgress<string>? progress, CancellationToken token,RoomResourceRoute? route=null)
 {
  token.ThrowIfCancellationRequested();
  var key=Path.Combine(CacheRoot(data),$"temurin-{major}-{ArchitectureName}");var gate=Installs.GetOrAdd(key,_=>new(1,1));
  await gate.WaitAsync(token).ConfigureAwait(false);
  try{return await InstallCoreAsync(data,major,progress,token,route).ConfigureAwait(false);}
  finally{gate.Release();}
 }
 static async Task<InstalledRoomJava> InstallCoreAsync(string data, int major, IProgress<string>? progress, CancellationToken token,RoomResourceRoute? route)
 {
  token.ThrowIfCancellationRequested();
  if (!CanInstall(major)) throw new InvalidDataException("当前 Java 版本或系统架构不支持下载。");
  var architecture = ArchitectureName!;
  var version = major.ToString(CultureInfo.InvariantCulture);
  var root = CacheRoot(data);
  var target = Path.Combine(root, $"temurin-{version}-{architecture}");
  var repairing=false;
  if (Directory.Exists(target))
  {
   RequireOrdinaryDirectory(root);
   RequireOrdinaryDirectory(target);
   progress?.Report("正在验证已下载的 Java…");
   try{return await VerifyAsync(target, major, token).ConfigureAwait(false);}
   catch(Exception ex)when(ex is IOException or InvalidDataException or TimeoutException or System.ComponentModel.Win32Exception){repairing=true;}
  }

  using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
  progress=new RoomDownloadLog(data,progress);
  if(repairing)progress.Report($"检测到 Java {major} 文件缺失或损坏，正在自动补齐；原目录会保留到替换版本验证通过。");
  // Transfer inactivity is bounded per read; a progressing slow download must not
  // be discarded by a fixed wall-clock deadline.
  var work = deadline.Token;
  string? pending = null;
  var stage="查询官方 Java 版本信息";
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
   progress?.Report($"正在下载 Java {major}（约 {size / (1024 * 1024d):F0} MB）…");
   stage="下载 Java 安装包";var archive=await RoomJavaArchiveSources.FetchAsync(address,root,checksum,size,progress,work,route).ConfigureAwait(false);
   stage="校验 Java 安装包";progress?.Report("正在校验 Java 下载文件…");
   using (var downloaded = File.OpenRead(archive))
   {
    var actual = Convert.ToHexString(await SHA256.HashDataAsync(downloaded, work).ConfigureAwait(false));
    if (!string.Equals(actual, checksum, StringComparison.OrdinalIgnoreCase))
     throw new InvalidDataException("Java 下载文件的 SHA-256 校验失败。");
    downloaded.Position = 0;
    progress?.Report("正在解压到启动器目录…");
    stage="解压 Java 安装包";await ExtractAsync(downloaded, runtime, work).ConfigureAwait(false);
   }
   stage="运行 Java 版本验证";progress?.Report("正在实测 Java 版本…");
   var verified = await VerifyAsync(runtime, major, work).ConfigureAwait(false);
   work.ThrowIfCancellationRequested();
   for (var attempt = 0; ; attempt++)
   {
    try
    {
     string? backup=null;
     if(Directory.Exists(target))
     {
      RequireOrdinaryDirectory(target);
      try{return await VerifyAsync(target,major,work).ConfigureAwait(false);}
      catch(Exception ex)when(ex is IOException or InvalidDataException or TimeoutException or System.ComponentModel.Win32Exception){}
      backup=InstancePaths.Inside(root,".replaced-"+Guid.NewGuid().ToString("N"));
      Directory.Move(target,backup);
     }
     try{Directory.Move(runtime,target);}
     catch
     {
      if(backup is not null&&Directory.Exists(backup)&&!Directory.Exists(target))Directory.Move(backup,target);
      throw;
     }
     break;
    }
    catch (IOException ex) when (attempt < 4 && (ex.HResult & 0xffff) is 5 or 32 or 33)
    { await Task.Delay(TimeSpan.FromMilliseconds(150 * (attempt + 1)), work).ConfigureAwait(false); }
   }
   return verified with { Executable = Path.Combine(target, "bin", "java.exe") };
  }
  catch (OperationCanceledException) when (!token.IsCancellationRequested)
  { throw new TimeoutException(stage+"超时；已完成的数据会保留，联网后重新检测即可续用。"); }
  catch(HttpRequestException ex) when(!token.IsCancellationRequested)
  { throw new IOException(stage+"失败："+ex.Message+"；已下载的断点文件会保留，可联网后重新检测。",ex); }
  catch(IOException ex) when(!token.IsCancellationRequested && ex.Message.StartsWith("Java 国内镜像与官方源均暂不可用",StringComparison.Ordinal))
  { throw new IOException("下载 Java 安装包失败："+ex.Message+"；可在诊断日志查看实际来源，已下载的断点文件会保留。",ex); }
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
  using var metadataDeadline=CancellationTokenSource.CreateLinkedTokenSource(token);
  metadataDeadline.CancelAfter(TimeSpan.FromSeconds(90));token=metadataDeadline.Token;
  using var response = await Client.GetAsync(metadata, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false);
  response.EnsureSuccessStatusCode();
  using var stream = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
  var buffer = new byte[256 * 1024 + 1];
  var read = await ReadMetadataAsync(stream,buffer,token).ConfigureAwait(false);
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

 static async Task<int> ReadMetadataAsync(Stream stream,byte[] buffer,CancellationToken token)
 {
  var offset=0;
  while(offset<buffer.Length)
  {
   using var idle=CancellationTokenSource.CreateLinkedTokenSource(token);idle.CancelAfter(TimeSpan.FromSeconds(12));
   int read;try{read=await stream.ReadAsync(buffer.AsMemory(offset),idle.Token).ConfigureAwait(false);}
   catch(OperationCanceledException) when(!token.IsCancellationRequested){throw new TimeoutException("连续 12 秒没有收到官方 Java 版本信息。");}
   if(read==0)break;offset+=read;
  }
  return offset;
 } internal static async Task ExtractAsync(Stream archive, string destination, CancellationToken token)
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
