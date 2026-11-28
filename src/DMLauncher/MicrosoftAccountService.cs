using System.Net.Http;
using XboxAuthNet.Game.Msal.OAuth;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using CmlLib.Core.Auth;
using CmlLib.Core.Auth.Microsoft;
using CmlLib.Core.Auth.Microsoft.Sessions;
using XboxAuthNet.Game.Accounts;
using XboxAuthNet.Game.Accounts.JsonStorage;
using XboxAuthNet.Game.Msal;

namespace DMLauncher;

internal sealed class MicrosoftAccountService
{
 readonly JELoginHandler handler;
 readonly string accountPath;
 readonly SemaphoreSlim gate=new(1,1);
 internal MicrosoftAccountService(string data)
 {
  accountPath=Path.Combine(data,"microsoft-account.bin");
  handler=new JELoginHandlerBuilder().WithAccountManager(new JsonXboxGameAccountManager(
   new EncryptedStorage(Path.Combine(data,"microsoft-account.bin")),JEGameAccount.FromSessionStorage,null)).Build();
 }
 internal bool HasAccount{get{if(!gate.Wait(0))return true;try{return handler.AccountManager.GetAccounts().Any();}finally{gate.Release();}}}
 internal void ClearLocalCache(){if(!gate.Wait(0))throw new InvalidOperationException("账号正在使用。");try{File.Delete(accountPath);}finally{gate.Release();}}
 internal Task<MSession> Login(CancellationToken token)=>Authenticate(true,token);
 internal async Task<MSession> LoginDeviceCode(CancellationToken token,Action<string,string> message)
 {
  await gate.WaitAsync(token);
  try
  {
   var clientId=Environment.GetEnvironmentVariable("DM_MICROSOFT_CLIENT_ID");
   if(string.IsNullOrWhiteSpace(clientId))clientId="0447776a-ff9e-45ae-833f-ac3fce5a0d9b";
   if(!Guid.TryParse(clientId,out _))throw new InvalidOperationException("设备代码登录缺少 DM 启动器自己的 Azure 应用 Client ID。请配置 DM_MICROSOFT_CLIENT_ID；旧的内置登录标识不适用于 MSAL 设备代码登录。");
   var app=await MsalClientHelper.BuildApplicationWithCache(clientId);
   var authenticator=handler.CreateAuthenticatorWithNewAccount(token);
   authenticator.AddMsalOAuth(app,msal=>msal.DeviceCode(result=>{message(result.UserCode,result.VerificationUrl);return Task.CompletedTask;}));
   authenticator.AddXboxAuthForJE(xbox=>xbox.Basic());
   authenticator.AddJEAuthenticator();
   return await authenticator.ExecuteForLauncherAsync();
  }
  finally{gate.Release();}
 }
 internal async Task<MSession> Refresh(CancellationToken token)
 {
  await gate.WaitAsync(token);
  try
  {
   var clientId=Environment.GetEnvironmentVariable("DM_MICROSOFT_CLIENT_ID");
   if(string.IsNullOrWhiteSpace(clientId))clientId="0447776a-ff9e-45ae-833f-ac3fce5a0d9b";
   var app=await MsalClientHelper.BuildApplicationWithCache(clientId);
   var recovery=new JELoginHandlerBuilder().WithAccountManager(handler.AccountManager)
    .WithOAuthProvider(new MsalCodeFlowProvider(app)).Build();
   for(var attempt=0;;attempt++)
   {
    try{return await recovery.AuthenticateSilently(token);}
    catch(HttpRequestException) when(attempt<2){await Task.Delay(TimeSpan.FromSeconds(attempt+1),token);}
   }
  }
  finally{gate.Release();}
 }
 async Task<MSession> Authenticate(bool interactive,CancellationToken token){await gate.WaitAsync(token);try{return await(interactive?handler.AuthenticateInteractively(token):handler.AuthenticateSilently(token));}finally{gate.Release();}}
 internal void Logout(){if(!gate.Wait(0))throw new InvalidOperationException("账号正在使用，请稍后退出。");try{handler.AccountManager.ClearAccounts();handler.AccountManager.SaveAccounts();}finally{gate.Release();}}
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
