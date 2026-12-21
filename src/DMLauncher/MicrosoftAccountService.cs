using XboxAuthNet.Game;
using System.Net.Http;
using XboxAuthNet.Game.Msal.OAuth;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;
using CmlLib.Core.Auth.Microsoft.Serialization;
using XboxAuthNet.Game.Serialization;
using CmlLib.Core.Auth;
using CmlLib.Core.Auth.Microsoft;
using CmlLib.Core.Auth.Microsoft.Sessions;
using XboxAuthNet.Game.Accounts;
using XboxAuthNet.Game.Accounts.JsonStorage;
using XboxAuthNet.Game.Msal;
using XboxAuthNet.Game.XboxAuth;

namespace DMLauncher;

internal sealed class MicrosoftAccountService
{
 // The default provider requests a second Xbox Live ticket for optional
 // gamertag claims. Only the Minecraft XSTS ticket is needed for Java login.
 internal static BasicXboxProvider MinecraftXbox()=>new(new XboxAuthBuilder()
  .WithRelyingParty(JELoginHandler.RelyingParty).WithXuiClaimsAuth(false));
 internal static MSession CompleteSession(MSession session)
 {
  if(string.IsNullOrEmpty(session.Xuid)&&!string.IsNullOrEmpty(session.AccessToken)){
   // Use only the optional launch metadata from the existing game token.
   try{session.Xuid=new JEToken{AccessToken=session.AccessToken}.DecodeAccesTokenPayload()?.Xuid;}
   catch(Exception e) when(e is FormatException or JsonException or ArgumentException or InvalidOperationException or IndexOutOfRangeException){}
  }
  return session;
 }
 static readonly HttpClient LoginClient=new(new SocketsHttpHandler{
  PooledConnectionLifetime=TimeSpan.FromMinutes(5),
  AutomaticDecompression=System.Net.DecompressionMethods.All,
  UseCookies=false
 }){DefaultRequestVersion=System.Net.HttpVersion.Version20,DefaultVersionPolicy=HttpVersionPolicy.RequestVersionOrLower};
 readonly JELoginHandler handler;
 readonly string accountPath;
 readonly SemaphoreSlim gate=new(1,1);
 internal MicrosoftAccountService(string data)
 {
  accountPath=Path.Combine(data,"microsoft-account.bin");
  handler=CreateHandler(accountPath,LoginClient);
 }
 internal static JELoginHandler CreateHandler(string path,HttpClient? client=null)
 {
  // Match the Java Edition account manager's metadata when using DPAPI storage.
  var options=new JsonSerializerOptions(JsonXboxGameAccountManager.DefaultSerializerOption){
   TypeInfoResolver=JsonTypeInfoResolver.Combine(MicrosoftAuthJsonContext.Default,XboxGameJsonContext.Default)
  };
  var builder=new JELoginHandlerBuilder().WithXboxAuthProvider(MinecraftXbox()).WithAccountManager(
   new JsonXboxGameAccountManager(new EncryptedStorage(path),JEGameAccount.FromSessionStorage,options));
  if(client!=null)builder.WithHttpClient(client);
  return builder.Build();
 }
 string SessionPath=>accountPath+".session";
 static string ClientBinding=>Environment.GetEnvironmentVariable("DM_MICROSOFT_CLIENT_ID")??"";
 string AccountBinding()=>Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(accountPath)));

 // Only inspect expiry for a session obtained from the login handler and protected by DPAPI.
 internal static bool Fresh(MSession session,long now)
 {
  try{
   if(string.IsNullOrWhiteSpace(session.Username)||string.IsNullOrWhiteSpace(session.UUID))return false;
   var parts=session.AccessToken?.Split('.');
   if(parts?.Length!=3)return false;
   var payload=parts[1].Replace('-','+').Replace('_','/');
   using var doc=JsonDocument.Parse(Convert.FromBase64String(payload.PadRight((payload.Length+3)/4*4,'=')));
   return doc.RootElement.TryGetProperty("exp",out var exp)&&exp.TryGetInt64(out var seconds)&&seconds>now+120;
  }catch(Exception e) when(e is JsonException or FormatException or InvalidOperationException){return false;}
 }
 internal MSession Remember(MSession session)
 {
  try{
   File.Delete(SessionPath);
   var now=DateTimeOffset.UtcNow.ToUnixTimeSeconds();
   if(Fresh(session,now)&&File.Exists(accountPath))
    new EncryptedStorage(SessionPath).Write(new JsonObject{
     ["account"]=AccountBinding(),["client"]=ClientBinding,["saved"]=now,
     ["game"]=JsonSerializer.SerializeToNode(session)},null);
  }catch(Exception e) when(CacheError(e)){}
  return session;
 }
 static bool CacheError(Exception e)=>e is IOException or UnauthorizedAccessException or CryptographicException or JsonException or InvalidOperationException or NotSupportedException or FormatException;
 internal MSession? Restore()
 {
  try{
   var node=new EncryptedStorage(SessionPath).ReadAsJsonNode();
   var now=DateTimeOffset.UtcNow.ToUnixTimeSeconds();
   if(node==null||node["client"]?.GetValue<string>()!=ClientBinding||node["account"]?.GetValue<string>()!=AccountBinding()
     ||node["saved"]?.GetValue<long>() is not long saved||saved>now||now-saved>=86400)return null;
   var game=node["game"]?.Deserialize<MSession>();
   return game!=null&&Fresh(game,now)?game:null;
  }catch(Exception e) when(CacheError(e)){return null;}
 }
 internal bool HasAccount{get{if(!gate.Wait(0))return true;try{return handler.AccountManager.GetAccounts().Any();}finally{gate.Release();}}}
 internal void ClearLocalCache(){if(!gate.Wait(0))throw new InvalidOperationException("账号正在使用。");try{File.Delete(accountPath);File.Delete(SessionPath);}finally{gate.Release();}}
 internal Task<MSession> Login(CancellationToken token)=>Authenticate(true,token);
 internal async Task<MSession> LoginDeviceCode(CancellationToken token,Action<string,string> message)
 {
  await gate.WaitAsync(token);
  try
  {
   var clientId=Environment.GetEnvironmentVariable("DM_MICROSOFT_CLIENT_ID");
   if(string.IsNullOrWhiteSpace(clientId))clientId="0447776a-ff9e-45ae-833f-ac3fce5a0d9b";
   if(!Guid.TryParse(clientId,out _))throw new InvalidOperationException("设备代码登录缺少 DM 启动器自己的 Azure 应用 Client ID。请配置 DM_MICROSOFT_CLIENT_ID；旧的内置登录标识不适用于 MSAL 设备代码登录。");
   var app=await MsalClientHelper.BuildApplicationWithCache(clientId).ConfigureAwait(false);
   _=handler.AccountManager.GetAccounts();
   var authenticator=handler.CreateAuthenticatorWithNewAccount(token);
   authenticator.AddMsalOAuth(app,msal=>msal.DeviceCode(result=>{message(result.UserCode,result.VerificationUrl);return Task.CompletedTask;}));
   authenticator.AddAuthenticatorWithoutValidator(MinecraftXbox().AuthenticateInteractively());
   authenticator.AddJEAuthenticator();
   return Remember(CompleteSession(await authenticator.ExecuteForLauncherAsync().ConfigureAwait(false)));
  }
  finally{gate.Release();}
 }
 internal async Task<MSession> Refresh(CancellationToken token,bool reuse=false)
 {
  await gate.WaitAsync(token);
  try
  {
   if(reuse&&Restore() is {} cached)return cached;
   var clientId=Environment.GetEnvironmentVariable("DM_MICROSOFT_CLIENT_ID");
   if(string.IsNullOrWhiteSpace(clientId))clientId="0447776a-ff9e-45ae-833f-ac3fce5a0d9b";
   var app=await MsalClientHelper.BuildApplicationWithCache(clientId).ConfigureAwait(false);
   var recovery=new JELoginHandlerBuilder().WithXboxAuthProvider(MinecraftXbox()).WithAccountManager(handler.AccountManager)
    .WithOAuthProvider(new MsalCodeFlowProvider(app)).Build();
   for(var attempt=0;;attempt++)
   {
    try{return Remember(CompleteSession(await recovery.AuthenticateSilently(token)));}
    catch(HttpRequestException) when(attempt<2){await Task.Delay(TimeSpan.FromSeconds(attempt+1),token);}
   }
  }
  finally{gate.Release();}
 }
 async Task<MSession> Authenticate(bool interactive,CancellationToken token){await gate.WaitAsync(token);try{return Remember(CompleteSession(await(interactive?handler.AuthenticateInteractively(token):handler.AuthenticateSilently(token))));}finally{gate.Release();}}
 internal void Logout(){if(!gate.Wait(0))throw new InvalidOperationException("账号正在使用，请稍后退出。");try{handler.AccountManager.ClearAccounts();handler.AccountManager.SaveAccounts();File.Delete(SessionPath);}finally{gate.Release();}}
 sealed class EncryptedStorage(string path):IJsonStorage
 {
  public JsonNode ReadAsJsonNode()
  {
   if(!File.Exists(path))return null!;
   return JsonNode.Parse(ProtectedData.Unprotect(File.ReadAllBytes(path),null,DataProtectionScope.CurrentUser))!;
  }
  public void Write(JsonNode node,JsonSerializerOptions? options)
  {
   Directory.CreateDirectory(Path.GetDirectoryName(path)!);
   var bytes=Encoding.UTF8.GetBytes(node.ToJsonString(options));
   try
   {
    var encrypted=ProtectedData.Protect(bytes,null,DataProtectionScope.CurrentUser);
    var temporary=path+"."+Guid.NewGuid().ToString("N")+".tmp";
    try{File.WriteAllBytes(temporary,encrypted);File.Move(temporary,path,true);}
    finally{File.Delete(temporary);}
   }
   finally{CryptographicOperations.ZeroMemory(bytes);}
  }
 }
}
