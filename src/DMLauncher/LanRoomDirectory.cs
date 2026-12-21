using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DMLauncher;

internal sealed record LanRoomOffer(string Code, Guid Session, string Name, int GamePort, RoomEnvironment? Environment = null)
{
 [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
 public int? ManifestPort { get; init; }
 [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
 public string? PreviousCode { get; init; }
 [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
 public string? FallbackInvitation { get; init; }
}
internal enum LanRoomLookupState { Missing, Ambiguous, Unreachable, Found, Changed }
internal sealed record LanRoomLookup(LanRoomLookupState State, LanRoomOffer? Offer = null, IPEndPoint? Endpoint = null,string? Failure=null);

internal static class LanRoomDirectory
{
 static readonly IPEndPoint Destination = new(IPAddress.Parse("239.255.68.77"), 4446);
 const byte LegacyVersion = 1;
 const byte EnvironmentVersion = 2;
 const int MaxCandidates = 8;

 internal static string? NormalizeCode(string input)
 {
  var digits = string.Concat(input.Where(c => !char.IsWhiteSpace(c)));
  return digits.Length == 8 && digits.All(c => c is >= '0' and <= '9') ? digits : null;
 }

 internal static LanRoomOffer Create(string name, int port, RoomEnvironment? environment = null)
 {
  var offer = new LanRoomOffer(RandomNumberGenerator.GetInt32(10_000_000, 100_000_000).ToString(CultureInfo.InvariantCulture),
   Guid.NewGuid(), name.Trim(), port, environment);
  if (!IsValid(offer)) throw new ArgumentException("房间名需为 1–40 个可见字符，端口需在 1–65535 之间。");
  return offer;
 }

 internal static async Task PublishAsync(LanRoomOffer offer, CancellationToken cancellationToken, Action? firstAnnouncement = null,Func<string?>? currentCode=null)
 =>await PublishAsync(offer,cancellationToken,firstAnnouncement,currentCode,null).ConfigureAwait(false);

 internal static async Task PublishAsync(LanRoomOffer offer, CancellationToken cancellationToken, Action? firstAnnouncement,Func<string?>? currentCode,Func<string?>? fallbackInvitation)
 {
  if (!IsValid(offer)) throw new ArgumentException("局域网房间信息无效。", nameof(offer));
  using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
  socket.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.MulticastTimeToLive, 1);
  socket.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.MulticastLoopback, true);
  var addresses = LanWorldDiscovery.MulticastInterfaces().ToArray();
  long nextProbe = 0;
  try
  {
   while (!cancellationToken.IsCancellationRequested)
   {
    var code=currentCode?.Invoke()??offer.Code;
    if(NormalizeCode(code)!=code)throw new ArgumentException("共享房间号无效。");
    var announcement=offer with{Code=code,PreviousCode=code==offer.Code?null:offer.Code,FallbackInvitation=fallbackInvitation?.Invoke()??offer.FallbackInvitation};
    byte[] Packet(LanRoomOffer item)
    {
     var payload=JsonSerializer.SerializeToUtf8Bytes(item);
     if(payload.Length>24000)throw new ArgumentException("局域网房间信息过大。");
     var result=new byte[payload.Length+3];result[0]=(byte)'D';result[1]=(byte)'M';
     result[2]=offer.Environment is null?LegacyVersion:EnvironmentVersion;payload.CopyTo(result,3);return result;
    }
    var packet=Packet(announcement with{FallbackInvitation=null});
    var extended=announcement.FallbackInvitation is null?null:Packet(announcement);
    if (Environment.TickCount64 >= nextProbe)
    {
     if (await LanWorldDiscovery.ProbeAsync(new IPEndPoint(IPAddress.Loopback, offer.GamePort), cancellationToken).ConfigureAwait(false)
      != LanPortStatus.Reachable) throw new InvalidOperationException("本机游戏端口不可达。请确认游戏已开放局域网并核对端口。");
     nextProbe = Environment.TickCount64 + 5000;
    }
    var sent = false;
    foreach (var address in addresses)
    {
     try
     {
      socket.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.MulticastInterface, address.GetAddressBytes());
      await socket.SendToAsync(packet.AsMemory(), SocketFlags.None, Destination, cancellationToken).ConfigureAwait(false);
      sent = true;
      if(extended is not null)await socket.SendToAsync(extended.AsMemory(),SocketFlags.None,Destination,cancellationToken).ConfigureAwait(false);
     }
     catch (SocketException) { /* Continue on other connected interfaces. */ }
    }
    if (!sent) throw new InvalidOperationException("没有可用于分享房间的 IPv4 网络连接。");
    firstAnnouncement?.Invoke();
    firstAnnouncement = null;
    await Task.Delay(TimeSpan.FromSeconds(1), cancellationToken).ConfigureAwait(false);
   }
  }
  catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { }
 }

 internal static async Task<LanRoomLookup> FindAsync(string code, TimeSpan duration, CancellationToken cancellationToken, Guid? expectedSession = null)
 {
  LanRoomOffer? matched = null;
  var candidates = new HashSet<IPEndPoint>();
  var ambiguous = false;
  await ReceiveAsync(duration, (offer, address) =>
  {
   if (offer.Code != code && offer.PreviousCode!=code && offer.Session!=expectedSession) return true;
   if (matched is not null && matched with{Code=offer.Code,PreviousCode=offer.PreviousCode,FallbackInvitation=offer.FallbackInvitation} != offer) { ambiguous = true; return false; }
   matched = offer.FallbackInvitation is null&&matched?.FallbackInvitation is{} known?offer with{FallbackInvitation=known}:offer;
   if (candidates.Count < MaxCandidates) candidates.Add(new IPEndPoint(address, offer.GamePort));
   return true;
  }, cancellationToken).ConfigureAwait(false);
  if (ambiguous) return new(LanRoomLookupState.Ambiguous);
  if (matched is null) return new(LanRoomLookupState.Missing);
  if (expectedSession is Guid session && matched.Session != session) return new(LanRoomLookupState.Changed);
  var probes = await Task.WhenAll(candidates.Select(async endpoint =>
   (Endpoint: endpoint, Status: await LanWorldDiscovery.ProbeAsync(endpoint, cancellationToken).ConfigureAwait(false)))).ConfigureAwait(false);
  var reachable = probes.FirstOrDefault(probe => probe.Status == LanPortStatus.Reachable).Endpoint;
  return reachable is null ? new(LanRoomLookupState.Unreachable, matched,Failure:string.Join("；",probes.Select(p=>$"{p.Endpoint} · {p.Status}"))) : new(LanRoomLookupState.Found, matched, reachable);
 }

 internal static async Task<IReadOnlyList<LanRoomOffer>> ListAsync(TimeSpan duration, CancellationToken cancellationToken)
 {
  var rooms = new Dictionary<string, LanRoomOffer?>(StringComparer.Ordinal);
  await ReceiveAsync(duration, (offer, _) =>
  {
   if (rooms.TryGetValue(offer.Code, out var previous))
   {
    if (previous is null || previous with{FallbackInvitation=offer.FallbackInvitation} != offer) rooms[offer.Code] = null;
    else if(offer.FallbackInvitation is not null)rooms[offer.Code]=offer;
   }
   else if (rooms.Count < 64) rooms.Add(offer.Code, offer);
   return true;
  }, cancellationToken).ConfigureAwait(false);
  return rooms.Values.OfType<LanRoomOffer>().GroupBy(offer=>offer.Session).Select(group=>group.Last()).OrderBy(offer => offer.Name, StringComparer.CurrentCulture).ToArray();
 }

 static async Task ReceiveAsync(TimeSpan duration, Func<LanRoomOffer, IPAddress, bool> receive, CancellationToken cancellationToken)
 {
  cancellationToken.ThrowIfCancellationRequested();
  using var socket = LanWorldDiscovery.OpenMulticastReceiver(Destination.Address, Destination.Port);
  using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
  timeout.CancelAfter(duration);
  var buffer = new byte[65536];
  var any = new IPEndPoint(IPAddress.Any, 0);
  try
  {
   while (true)
   {
    var packet = await socket.ReceiveMessageFromAsync(buffer.AsMemory(), SocketFlags.None, any, timeout.Token).ConfigureAwait(false);
    if (!Destination.Address.Equals(packet.PacketInformation.Address) || packet.RemoteEndPoint is not IPEndPoint sender) continue;
    var offer = Parse(buffer.AsSpan(0, packet.ReceivedBytes));
    if (offer is not null && !receive(offer, sender.Address)) break;
   }
  }
  catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested) { }
  cancellationToken.ThrowIfCancellationRequested();
 }

 static LanRoomOffer? Parse(ReadOnlySpan<byte> bytes)
 {
  if (bytes.Length is < 4 or > 24003 || bytes[0] != (byte)'D' || bytes[1] != (byte)'M'
   || bytes[2] is not (LegacyVersion or EnvironmentVersion)) return null;
  try
  {
   var offer = JsonSerializer.Deserialize<LanRoomOffer>(bytes[3..]);
   return offer is not null && (bytes[2] == EnvironmentVersion) == (offer.Environment is not null) && IsValid(offer) ? offer : null;
  }
  catch (JsonException) { return null; }
 }

 static bool IsValid(LanRoomOffer offer) =>
  offer.Code is not null && NormalizeCode(offer.Code) == offer.Code && offer.Session != Guid.Empty
  && (offer.PreviousCode is null || NormalizeCode(offer.PreviousCode)==offer.PreviousCode)
  && (offer.FallbackInvitation is null || offer.FallbackInvitation.Length<=16384)
  && offer.Name is { Length: > 0 and <= 40 } && !string.IsNullOrWhiteSpace(offer.Name)
  && !offer.Name.Any(c => char.GetUnicodeCategory(c) is UnicodeCategory.Control or UnicodeCategory.Format or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator)
  && offer.GamePort is > 0 and <= 65535 && (offer.Environment is null || offer.Environment.IsValid())
  && (offer.ManifestPort is null || (offer.Environment is not null && offer.ManifestPort is > 0 and <= 65535));

 internal static PeerRoomInvite? Fallback(LanRoomOffer offer)
 {
  if(offer.FallbackInvitation is null)return null;
  try
  {
   var invite=PeerRoomInvite.Parse(offer.FallbackInvitation);
   return invite.GamePort==offer.GamePort&&invite.Environment==offer.Environment?invite:null;
  }
  catch(System.IO.InvalidDataException){return null;}
 }
}
