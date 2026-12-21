using System.IO;
using System.Text.Json;

namespace DMLauncher;

internal static class PeerRoomSettings
{
 internal static readonly string[] DefaultPeers=["tcp://225284.xyz:11010","tcp://easytier.weiai.org.cn:11010","tcp://et.sumnight.top:11010","tcp://et-cn-02.kivotos.online:11010","tcp://183.230.36.171:11010","wss://et.chinokou.cn","tcp://et1.fuis.top:11010","tcp://et.basd1.de:11010"];
 internal static Task<string[]> SelectForHostAsync(string data,IProgress<string>? progress,CancellationToken token)
 {
  token.ThrowIfCancellationRequested();
  var peers=Load(data);
  var legacy=peers.Length==1&&peers[0].Equals("tcp://us01.225284.xyz:11010",StringComparison.OrdinalIgnoreCase);
  if(File.Exists(Path.Combine(data,"peer-nodes.json"))&&!legacy)
  {progress?.Report($"使用自定义的 {peers.Length} 个共享节点；保持地址列表不变。");return Task.FromResult(peers);}
  return PeerNodeSelector.SelectAsync(PeerNodeCatalog.Candidates,DefaultPeers,progress,token);
 }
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
