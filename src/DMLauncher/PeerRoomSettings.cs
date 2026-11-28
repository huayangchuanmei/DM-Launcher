using System.IO;
using System.Text.Json;

namespace DMLauncher;

internal static class PeerRoomSettings
{
 internal static readonly string[] DefaultPeers=["tcp://us01.225284.xyz:11010"];
 internal static string[] Load(string data)
 {
  var file=Path.Combine(data,"peer-nodes.json");if(!File.Exists(file))return DefaultPeers.ToArray();
  var peers=JsonSerializer.Deserialize<string[]>(File.ReadAllText(file));
  return Validate(peers??[]);
 }
 internal static string[] Validate(IEnumerable<string> values)
 {
  var peers=values.Select(x=>x.Trim()).Where(x=>x.Length>0).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
  if(peers.Length is 0 or >8||peers.Any(x=>!PeerRoomInvite.ValidPeer(x)))throw new InvalidDataException("请填写 1–8 个有效的共享节点地址，每行一个，支持 tcp://、udp://、ws://、wss://。");
  return peers;
 }
 internal static void Save(string data,IEnumerable<string> values)
 {
  var peers=Validate(values);Directory.CreateDirectory(data);var file=Path.Combine(data,"peer-nodes.json");var temp=file+".tmp";
  File.WriteAllText(temp,JsonSerializer.Serialize(peers));File.Move(temp,file,true);
 }
}
