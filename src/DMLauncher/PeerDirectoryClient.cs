using System.IO;
using System.Net.Http;
using System.Net.Http.Json;
using System.Net.Http.Headers;

namespace DMLauncher;
internal static class PeerDirectoryClient
{
 internal sealed record Lease(string Code,string Owner);
 static readonly HttpClient Client=new(new HttpClientHandler{AllowAutoRedirect=false}){Timeout=TimeSpan.FromSeconds(10)};
 internal static bool IsConfigured => !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("DM_ROOM_DIRECTORY_URL") ?? LauncherSettings.Active.RoomDirectoryUrl);
 static Uri Endpoint(string suffix)
 {
  var address=Environment.GetEnvironmentVariable("DM_ROOM_DIRECTORY_URL") ?? LauncherSettings.Active.RoomDirectoryUrl;
  if(!Uri.TryCreate(address,UriKind.Absolute,out var uri) || (uri.Scheme!="https" && !(uri.IsLoopback && uri.Scheme=="http")))
   throw new IOException("请在共享节点设置中填写房间号服务地址。");
  return new Uri(uri,"/peer-rooms"+suffix);
 }
 internal static async Task<Lease> Publish(PeerRoomInvite room,string password,CancellationToken token)
 {
  using var response=await Client.PostAsJsonAsync(Endpoint(""),new {Invitation=room.Encode(),Password=password},token);
  response.EnsureSuccessStatusCode();
  return await response.Content.ReadFromJsonAsync<Lease>(token) ?? throw new IOException("房间号服务响应为空。");
 }
 internal static async Task<PeerRoomInvite> Resolve(string code,string password,CancellationToken token)
 {
  using var response=await Client.PostAsJsonAsync(Endpoint("/"+code+"/resolve"),new {Password=password},token);
  if(response.StatusCode==System.Net.HttpStatusCode.Unauthorized) throw new IOException("需要正确的房间密码。");
  if(response.StatusCode==System.Net.HttpStatusCode.NotFound) throw new IOException("未找到房间，请确认房主仍在线。");
  response.EnsureSuccessStatusCode();
  return PeerRoomInvite.Parse(await response.Content.ReadFromJsonAsync<string>(token) ?? "");
 }
 internal static async Task Update(Lease lease,HttpMethod method,CancellationToken token)
 {
  using var request=new HttpRequestMessage(method,Endpoint("/"+lease.Code));
  request.Headers.Authorization=new AuthenticationHeaderValue("Bearer",lease.Owner);
  using var response=await Client.SendAsync(request,token);
  response.EnsureSuccessStatusCode();
 }
}
