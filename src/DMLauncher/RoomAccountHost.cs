using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
namespace DMLauncher;

internal static class RoomAccountHost
{
 static readonly HttpClient Client = new(new GameDownloadHandler()) { Timeout = TimeSpan.FromSeconds(30) };
 static readonly Dictionary<int, string> Readiness = new();
 static readonly HashSet<string> Roots = new() { Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DMLauncher", "room-account") };
 internal sealed record Preparation(string Argument, string Ready);
 internal static async Task<Preparation> PrepareAsync(string data, GameInstance instance, CancellationToken token)
 {
  var jar = BundledComponentRepair.EnsureRoomAdapter(data).Path;
  var root = Path.Combine(data, "room-account", Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(root);
  Roots.Add(Path.GetDirectoryName(root)!);
  var ready = Path.Combine(root, "ready");
  var methods = new HashSet<string> { "usesAuthentication", "isOnlineMode", "isServerInOnlineMode", "func_71266_T", "method_3828" };
  // 1.20.1 MCP merged mapping: MinecraftServer.U()Z -> m_129797_.
  if(instance.Version=="1.20.1" && instance.Loader=="Forge")methods.Add("m_129797_");
  var target = "net/minecraft/server/MinecraftServer";
  // Official mappings cover obfuscated vanilla/OptiFine; loader names remain as aliases.
  var id = instance.VersionId;
  var visited = new HashSet<string>();
  string? mappingUrl = null;
  while (visited.Add(id))
  {
   var file = Path.Combine(instance.GameDirectory, "versions", id, id + ".json");
   if (!File.Exists(file)) break;
   using var doc = JsonDocument.Parse(await File.ReadAllTextAsync(file, token));
   if (doc.RootElement.TryGetProperty("downloads", out var downloads) && downloads.TryGetProperty("client_mappings", out var mappings))
   { mappingUrl = mappings.GetProperty("url").GetString(); break; }
   if (!doc.RootElement.TryGetProperty("inheritsFrom", out var parent)) break;
   id = parent.GetString()!;
   if (!RoomGameClient.CanPrepare(id)) throw new InvalidDataException("继承版本标识无效。");
  }
  // Legacy aliases verified against bundled Forge SRG mappings.
  if (id == "1.12.2") methods.Add("ab");
  if (id == "1.7.10") methods.Add("Y");
  // Fabric/Quilt use intermediary aliases; Forge/NeoForge use loader names.
  // Official obfuscation mappings are only needed by vanilla/OptiFine.
  if (mappingUrl is not null && instance.Loader is not ("Fabric" or "Quilt" or "Forge" or "NeoForge"))
  {
   var address = new Uri(mappingUrl);
   if (address.Scheme != "https" || address.Host is not ("piston-data.mojang.com" or "launcher.mojang.com"))
    throw new InvalidDataException("官方映射下载地址无法验证。");
   var text = await Client.GetStringAsync(address, token);
   var inServer = false;
   foreach (var line in text.Split('\n'))
   {
    if(line.TrimStart().StartsWith("#",StringComparison.Ordinal))continue;
    if (!line.StartsWith(' '))
    {
     inServer = line.StartsWith("net.minecraft.server.MinecraftServer -> ", StringComparison.Ordinal);
     if (inServer) target = line.Split(" -> ")[1].Trim().TrimEnd(':').Replace('.', '/');
     continue;
    }
    if (!inServer) continue;
    var match = Regex.Match(line, @"boolean (usesAuthentication)\(\) -> (\S+)");
    if (match.Success) methods.Add(match.Groups[2].Value);
   }
  }
  var config = Path.Combine(root, "host.properties");
  static string Escape(string value) => string.Concat(value.Replace('\\', '/').Select(c => c > 127 ? "\\u" + ((int)c).ToString("x4") : c.ToString()));
  await File.WriteAllTextAsync(config, "class=" + target + "\nmethods=" + string.Join(',', methods) + "\nready=" + Escape(ready) + "\n", Encoding.ASCII, token);
  return new("-javaagent:" + jar + "=base64:" + Convert.ToBase64String(Encoding.UTF8.GetBytes(config)), ready);
 }
 internal static void Track(int process, Preparation preparation) => Readiness[process] = preparation.Ready;
 internal static bool IsReadyForPort(int port)
 {
  foreach (var process in System.Diagnostics.Process.GetProcesses())
   using (process)
    try { if (GameListenerOwner.Owns(process.Id, port) && IsReady(process.Id)) return true; }
    catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception) { }
  return false;
 }
 internal static bool IsReady(int? process)
 {
  if (process is not int pid) return false;
  if (Readiness.TryGetValue(pid, out var tracked) && File.Exists(tracked)) return true;
  try
  {
   using var running = System.Diagnostics.Process.GetProcessById(pid);
   var started = running.StartTime.ToUniversalTime();
   foreach (var root in Roots)
   {
    if (!Directory.Exists(root)) continue;
    foreach (var folder in Directory.EnumerateDirectories(root))
    {
     var marker = Path.Combine(folder, "ready");
     if (!File.Exists(marker) || new FileInfo(marker).Length > 16 || File.GetLastWriteTimeUtc(marker) < started) continue;
     if (File.ReadAllText(marker).Trim() == pid.ToString()) { Readiness[pid] = marker; return true; }
    }
   }
  }
  catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception) { }
  return false;
 }
}







