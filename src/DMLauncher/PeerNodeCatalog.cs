namespace DMLauncher;

internal sealed record PeerNodeCandidate(string Address, bool RelayHint);

internal static class PeerNodeCatalog
{
 // Curated 2026-12-03 from https://ruixuan.online/uptime/easytierv2/ operator monitor.
 // Only online, ASCII, monitor_type=easytier transport endpoints. Console, HTTP,
 // TXT, offline and incorrectly decoded Unicode records are deliberately excluded.
 // RelayHint is the operator's allow_relay declaration, never a measured guarantee.
 internal static IReadOnlyList<PeerNodeCandidate> Candidates { get; } = Array.AsReadOnly(new PeerNodeCandidate[]
 {
  new("tcp://225284.xyz:11010",true),
  new("tcp://easytier.weiai.org.cn:11010",true),
  new("tcp://us01.225284.xyz:11010",false),
  new("tcp://et.sumnight.top:11010",true),
  new("tcp://et-cn-02.kivotos.online:11010",true),
  new("tcp://183.230.36.171:11010",true),
  new("tcp://et1.fuis.top:11010",true),
  new("wss://et.chinokou.cn",true),
  new("wss://et-pub.lctn.top",false),
  new("wss://bja-etpbc.teleseon.cn",false),
  new("tcp://et.basd1.de:11010",true),
  new("tcp://net.vpspersonxu.xyz:11010",false),
  new("wss://et.w0m.top",false),
  new("wss://eo.w0m.top",true),
  // Official public seeds: https://doc.easytier.cn/guide/network/fast-networking.html
  // Relay policy unknown; reachability alone cannot establish relay capability.
  new("tcp://public.easytier.cn:11010",false),
  new("tcp://public.easytier.top:11010",false),
  // Previously published public endpoints; historical fallbacks, not monitor-verified.
  new("tcp://boi.de5.net:11010",false),
  new("tcp://et-hk.clickor.click:11010",false)
 });
}
