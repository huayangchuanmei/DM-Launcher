using System.IO;
using System.Net;
using System.Net.NetworkInformation;

namespace DMLauncher;

internal static class ProtectedRoomAccess
{
 internal static void Validate(int port)
 {
  var listeners=IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners()
   .Where(endpoint=>endpoint.Port==port).ToArray();
  if(listeners.Length==0 || listeners.Any(endpoint=>!IPAddress.IsLoopback(endpoint.Address)))
   throw new IOException("当前世界的游戏端口允许局域网直连，无法启用有效密码保护。请先将游戏服务绑定到 127.0.0.1 后创建加密房间。");
 }
}
