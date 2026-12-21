using System.Diagnostics;
using System.IO;
using System.Net;
using System.Text.RegularExpressions;
namespace DMLauncher;
internal static class HostedWorldLog
{
 internal static LanWorld? ReadTracked(GameInstance instance)
 {
  foreach(var marker in Directory.EnumerateFiles(InstancePaths.Game(instance),".dm-game-*.json").Take(64))
   try{using var json=System.Text.Json.JsonDocument.Parse(File.ReadAllText(marker));using var process=Process.GetProcessById(json.RootElement.GetProperty("Id").GetInt32());if(process.StartTime.ToUniversalTime().Ticks!=json.RootElement.GetProperty("Started").GetInt64())continue;if(Read(instance,process) is {} world)return world;}
   catch(Exception ex)when(ex is IOException or ArgumentException or InvalidOperationException or System.Text.Json.JsonException or System.ComponentModel.Win32Exception){ }
  return null;
 }
 internal static LanWorld? Read(GameInstance instance,Process process)
 {
  if(process.HasExited)return null;
  var file=InstancePaths.Inside(InstancePaths.Game(instance),"logs/latest.log");
  if(!File.Exists(file)||File.GetLastWriteTimeUtc(file)<process.StartTime.ToUniversalTime().AddSeconds(-2))return null;
  using var stream=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);if(stream.Length>65536)stream.Seek(-65536,SeekOrigin.End);
  using var reader=new StreamReader(stream);var matches=Regex.Matches(reader.ReadToEnd(),@"(?:Published LAN server on port|Local game hosted on port|DM LAN opened on port|Started serving on(?:\s+port)?)\s+\[?(\d{1,5})\]?\b",RegexOptions.IgnoreCase);
  foreach(Match match in matches.Reverse())if(int.TryParse(match.Groups[1].Value,out var port)&&port is >0 and <=65535&&GameListenerOwner.Owns(process.Id,port))return new("本机已开放的世界",new IPEndPoint(IPAddress.Loopback,port));
  return null;
 }
}
