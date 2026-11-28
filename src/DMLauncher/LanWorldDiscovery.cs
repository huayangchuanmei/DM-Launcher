using System.Globalization;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;

namespace DMLauncher;

internal sealed record LanWorld(string Name, IPEndPoint Endpoint);

internal enum LanPortStatus { Reachable, Refused, TimedOut, Unreachable }

internal static class LanWorldDiscovery
{
 static readonly IPAddress Group = IPAddress.Parse("224.0.2.60");
 static readonly UTF8Encoding Utf8 = new(false, true);
 const int Port = 4445;
 const int MaxResults = 64;

 internal static LanWorld? Parse(ReadOnlySpan<byte> payload, IPAddress source)
 {
  if (payload.Length is 0 or > 1024 || source.AddressFamily != AddressFamily.InterNetwork) return null;
  var firstOctet = source.GetAddressBytes()[0];
  if (firstOctet is 0 or >= 224) return null;
  string announcement;
  try { announcement = Utf8.GetString(payload); }
  catch (DecoderFallbackException) { return null; }
  const string start = "[MOTD]";
  const string separator = "[/MOTD][AD]";
  const string end = "[/AD]";
  var split = announcement.LastIndexOf(separator, StringComparison.Ordinal);
  if (!announcement.StartsWith(start, StringComparison.Ordinal) || !announcement.EndsWith(end, StringComparison.Ordinal)
   || split < start.Length || split + separator.Length >= announcement.Length - end.Length) return null;
  var port = announcement.AsSpan(split + separator.Length, announcement.Length - end.Length - split - separator.Length);
  if (port.IndexOfAnyExceptInRange('0', '9') >= 0
   || !ushort.TryParse(port, NumberStyles.None, CultureInfo.InvariantCulture, out var gamePort) || gamePort == 0) return null;
  var name = string.Concat(announcement[start.Length..split].EnumerateRunes()
   .Where(rune => Rune.GetUnicodeCategory(rune) is not (UnicodeCategory.Control or UnicodeCategory.Format or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator))
   .Take(96)).Trim();
  return new(name.Length == 0 ? "未命名世界" : name, new IPEndPoint(source, gamePort));
 }

 internal static async Task<IReadOnlyList<LanWorld>> ScanAsync(TimeSpan duration, CancellationToken cancellationToken)
 {
  cancellationToken.ThrowIfCancellationRequested();
  using var socket = OpenMulticastReceiver(Group, Port);
  using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
  timeout.CancelAfter(duration);
  var worlds = new Dictionary<IPEndPoint, LanWorld>();
  var buffer = new byte[65536];
  var any = new IPEndPoint(IPAddress.Any, 0);
  try
  {
   while (worlds.Count < MaxResults)
   {
    var packet = await socket.ReceiveMessageFromAsync(buffer.AsMemory(), SocketFlags.None, any, timeout.Token).ConfigureAwait(false);
    if (!Group.Equals(packet.PacketInformation.Address) || packet.RemoteEndPoint is not IPEndPoint sender) continue;
    var world = Parse(buffer.AsSpan(0, packet.ReceivedBytes), sender.Address);
    if (world is not null) worlds[world.Endpoint] = world;
   }
  }
  catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested) { }
  cancellationToken.ThrowIfCancellationRequested();
  return worlds.Values.OrderBy(world => world.Name, StringComparer.CurrentCulture).ToArray();
 }

 internal static IEnumerable<IPAddress> MulticastInterfaces() => NetworkInterface.GetAllNetworkInterfaces()
  .Where(nic => nic.OperationalStatus == OperationalStatus.Up && nic.SupportsMulticast && nic.NetworkInterfaceType != NetworkInterfaceType.Loopback)
  .SelectMany(nic => nic.GetIPProperties().UnicastAddresses)
  .Select(entry => entry.Address)
  .Where(address => address.AddressFamily == AddressFamily.InterNetwork)
  .Distinct();

 internal static Socket OpenMulticastReceiver(IPAddress group, int port)
 {
  var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
  try
  {
   socket.ExclusiveAddressUse = false;
   socket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
   socket.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.PacketInformation, true);
   socket.Bind(new IPEndPoint(IPAddress.Any, port));
   var joined = false;
   foreach (var address in MulticastInterfaces())
   {
    try
    {
     socket.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.AddMembership, new MulticastOption(group, address));
     joined = true;
    }
    catch (SocketException) { /* Other active interfaces may still accept the group. */ }
   }
   if (!joined) throw new InvalidOperationException("没有可用于局域网扫描的 IPv4 网络连接。");
   return socket;
  }
  catch
  {
   socket.Dispose();
   throw;
  }
 }

 internal static async Task<LanPortStatus> ProbeAsync(IPEndPoint endpoint, CancellationToken cancellationToken)
 {
  cancellationToken.ThrowIfCancellationRequested();
  using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
  timeout.CancelAfter(TimeSpan.FromSeconds(2));
  using var socket = new Socket(endpoint.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
  try
  {
   await socket.ConnectAsync(endpoint, timeout.Token).ConfigureAwait(false);
   cancellationToken.ThrowIfCancellationRequested();
   return LanPortStatus.Reachable;
  }
  catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested) { return LanPortStatus.TimedOut; }
  catch (SocketException ex)
  {
   cancellationToken.ThrowIfCancellationRequested();
   return ex.SocketErrorCode switch
   {
    SocketError.ConnectionRefused => LanPortStatus.Refused,
    SocketError.TimedOut => LanPortStatus.TimedOut,
    _ => LanPortStatus.Unreachable
   };
  }
 }
}
