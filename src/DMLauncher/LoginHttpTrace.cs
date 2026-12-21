using System.Diagnostics;
using System.Net.Http;

namespace DMLauncher;

// The authentication library wraps HTTP errors. Retain only the last known
// authentication step and status, never headers, query strings or bodies.
internal sealed class LoginHttpTrace : IDisposable, IObserver<DiagnosticListener>, IObserver<KeyValuePair<string,object?>>
{
 readonly List<IDisposable> subscriptions=new();
 bool disposed;
 volatile Result? last;
 sealed record Result(string Stage,int Status);
 internal string? LastStage=>last?.Stage;
 internal LoginHttpTrace(){subscriptions.Add(DiagnosticListener.AllListeners.Subscribe(this));}
 public void OnNext(DiagnosticListener listener)
 {
  if(listener.Name!="HttpHandlerDiagnosticListener")return;
  lock(subscriptions)if(!disposed)subscriptions.Add(listener.Subscribe(this,
   name=>name.StartsWith("System.Net.Http.HttpRequestOut",StringComparison.Ordinal)));
 }
 public void OnNext(KeyValuePair<string,object?> ev)
 {
  if(ev.Key!="System.Net.Http.HttpRequestOut.Stop"||ev.Value is not {} payload)return;
  var type=payload.GetType();
  if(type.GetProperty("Request")?.GetValue(payload) is not HttpRequestMessage request||request.RequestUri is not {} uri)return;
  var response=type.GetProperty("Response")?.GetValue(payload) as HttpResponseMessage;
  Record(uri,response==null?0:(int)response.StatusCode);
 }
 internal void Record(Uri uri,int status)
 {
  string? stage=(uri.Host,uri.AbsolutePath) switch{
   ("user.auth.xboxlive.com","/user/authenticate")=>"Xbox 登录",
   ("xsts.auth.xboxlive.com","/xsts/authorize")=>"Xbox 安全验证",
   ("api.minecraftservices.com","/authentication/login_with_xbox")=>"Minecraft 登录",
   ("api.minecraftservices.com","/entitlements/mcstore")=>"Java 版所有权验证",
   ("api.minecraftservices.com","/minecraft/profile")=>"Java 版档案查询",
   _=>null
  };
  if(stage!=null)last=new(stage,status);
 }
 internal string? Failure()
 {
  var r=last;
  if(r==null)return null;
  if(r.Status is >=200 and <300)return r.Stage+"已响应（HTTP "+r.Status+"），后续处理未完成。";
  if(r.Status==0)return r.Stage+"未收到服务响应，请检查网络或代理。";
  var hint=r.Status switch{
   403 when r.Stage=="Minecraft 登录"=>"请核对 Mojang 审核的应用 ID 与当前 Client ID 是否一致。仅凭 403 无法确定审核结果。",
   404 when r.Stage=="Java 版档案查询"=>"未找到档案。请用同一账号在官方启动器确认 Java 版资格并创建游戏档案。",
   401 when r.Stage.StartsWith("Xbox")=>"请确认该账号已创建 Xbox 档案，并检查家庭账号限制。",
   401=>"凭据未被接受，请重新授权。",
   403=>"服务拒绝访问，请核对应用权限和账号限制。",
   429=>"请求过于频繁，请稍后重试。",
   _=>"请稍后重试。"
  };
  return $"{r.Stage}失败（HTTP {r.Status}）。{hint}";
 }
 public void OnError(Exception error){}
 public void OnCompleted(){}
 public void Dispose(){
  IDisposable[] items;
  lock(subscriptions){disposed=true;items=subscriptions.ToArray();subscriptions.Clear();}
  foreach(var item in items)item.Dispose();
 }
}
