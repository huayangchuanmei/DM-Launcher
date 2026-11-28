using System.IO;
using System.Security.Cryptography;
using System.Text.Json;

namespace DMLauncher;

internal sealed record PeerRoomInvite(int Format,Guid Session,string Name,string Secret,int GamePort,int ManifestPort,
 RoomEnvironment Environment,string[] Peers,DateTimeOffset Expires)
{
 internal static PeerRoomInvite Create(string name,int port,int manifestPort,RoomEnvironment environment,IEnumerable<string> peers)
 =>new(1,Guid.NewGuid(),name.Trim(),Convert.ToHexString(RandomNumberGenerator.GetBytes(32)),port,manifestPort,environment,peers.ToArray(),DateTimeOffset.UtcNow.AddHours(12));
 internal string NetworkName=>"dm-"+Session.ToString("N");
 internal string Encode()=>"DMJOIN1."+Convert.ToBase64String(JsonSerializer.SerializeToUtf8Bytes(this)).TrimEnd('=').Replace('+','-').Replace('/','_');
 internal static PeerRoomInvite Parse(string text)
 {
  try
  {
   text=text.Trim();if(text.Length>16384||!text.StartsWith("DMJOIN1.",StringComparison.Ordinal))throw new InvalidDataException("请粘贴房主复制的完整 DM 联机邀请。");
   var payload=text[8..].Replace('-','+').Replace('_','/');payload=payload.PadRight((payload.Length+3)/4*4,'=');
   var invite=JsonSerializer.Deserialize<PeerRoomInvite>(Convert.FromBase64String(payload));
   if(invite is null||invite.Format!=1||invite.Session==Guid.Empty||invite.Name is not {Length:>0 and <=40}||invite.Name.Any(char.IsControl)
    ||invite.Secret is not {Length:64}||!invite.Secret.All(char.IsAsciiHexDigit)||invite.GamePort is <=0 or >65535||invite.ManifestPort is <=0 or >65535
    ||invite.GamePort==invite.ManifestPort||invite.Environment is null||!invite.Environment.IsValid()||invite.Environment.ModCount>2048
    ||invite.Expires<=DateTimeOffset.UtcNow||invite.Expires>DateTimeOffset.UtcNow.AddHours(13)||invite.Peers is not {Length:>0 and <=8}||invite.Peers.Any(x=>!ValidPeer(x)))
    throw new InvalidDataException("邀请内容无效或已过期，请让房主重新创建房间。");
   return invite;
  }catch(Exception ex) when(ex is FormatException or JsonException or ArgumentException){throw new InvalidDataException("联机邀请格式不正确，请重新复制完整邀请。",ex);}
 }
 internal static bool ValidPeer(string? value)=>value is {Length:>0 and <=256}&&!value.Any(char.IsControl)
  &&Uri.TryCreate(value,UriKind.Absolute,out var uri)&&uri.Scheme is "tcp" or "udp" or "ws" or "wss"
  &&uri.Host.Length>0&&uri.Port is >0 and <=65535&&uri.UserInfo.Length==0&&uri.Query.Length==0&&uri.Fragment.Length==0&&uri.AbsolutePath is "" or "/";
 public override string ToString()=>$"DM 联机房间：{Name} · {Environment.GameVersion} · 邀请密钥已隐藏";
}
