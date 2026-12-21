using System.Windows;
using System.Windows.Controls;
using CmlLib.Core.Auth;

namespace DMLauncher;

public partial class MainWindow
{
 bool accountRestoreAttempted;
 MicrosoftAccountService? microsoftAccounts;
 MSession? microsoftSession;
 MicrosoftAccountService Accounts=>microsoftAccounts??=new MicrosoftAccountService(data);
 void PopulateMicrosoftAccount(StackPanel body,bool forceLogin=false)
 {
  body.Children.Clear();
  body.Children.Add(T("我的角色",28,true));
  if(!(accountPanelOffline??LauncherSettings.Active.UseOfflineAccount) && microsoftSession is null && !accountRestoreAttempted)
  {
   accountRestoreAttempted=true;
   try{if(Accounts.HasAccount){body.Children.Add(T("正在恢复已登录账号…",16));RestoreAccountCard(body);return;}}catch(Exception){ /* Keep the login form available when the local cache cannot be read. */ }
  }
  AddOfflineAccountControls(body);
  if(accountPanelOffline??LauncherSettings.Active.UseOfflineAccount)return;
  if(microsoftSession is not null && !forceLogin){PopulateIdentityCard(body,false);return;}
  var status=T(microsoftSession is null?"登录后使用真实游戏身份启动和联机。":"已登录："+microsoftSession.Username,16);
  status.TextWrapping=TextWrapping.Wrap;
  try{if(microsoftSession is null && Accounts.HasAccount)status.Text="已保存账号，启动游戏时会验证并刷新会话。";}catch(Exception){status.Text="已保存的账号无法读取，可清除本机登录缓存后重新登录。";}
  body.Children.Add(status);
  var actions=new WrapPanel();body.Children.Add(actions);
  var login=B("登录或切换微软账号",()=>{},true);actions.Children.Add(login);
  var refresh=B("刷新登录状态",()=>{});actions.Children.Add(refresh);
  var logout=B("退出账号",()=>{try{Accounts.Logout();microsoftSession=null;UpdateAccountHeader();PopulateMicrosoftAccount(body);}catch(Exception){status.Text="清除账号失败，请检查数据目录权限。";}});actions.Children.Add(logout);

  CancellationTokenSource? active=null;
  RoutedEventHandler unload=(_,_)=>active?.Cancel();status.Unloaded+=unload;
  var cancel=B("取消登录",()=>active?.Cancel());cancel.Visibility=Visibility.Collapsed;actions.Children.Add(cancel);
  async void Authenticate(bool interactive)
  {
   if(active is not null)return;
   using var operation=new CancellationTokenSource(TimeSpan.FromMinutes(15));active=operation;
   login.IsEnabled=refresh.IsEnabled=logout.IsEnabled=false;cancel.Visibility=Visibility.Visible;
   status.Text=interactive?"正在生成微软设备登录代码…":"正在刷新游戏会话…";
   Window? prompt=null;
   using var trace=new LoginHttpTrace();
   try{var session=interactive?await Accounts.LoginDeviceCode(operation.Token,(code,url)=>Dispatcher.Invoke(()=>
   {
    if(operation.IsCancellationRequested||!status.IsLoaded)return;
    if(!IsMicrosoftDeviceAddress(url,out var address)||string.IsNullOrWhiteSpace(code))
     throw new InvalidOperationException("微软登录地址或代码无效，请重新登录。");
    status.Text="等待微软授权，请在浏览器中粘贴登录代码。";
    prompt=ShowMicrosoftCode(code,address,operation);
   })):await Accounts.Refresh(operation.Token);operation.Token.ThrowIfCancellationRequested();microsoftSession=session;accountPanelOffline=false;LauncherSettings.Save(data,LauncherSettings.Active with{UseOfflineAccount=false});if(status.IsLoaded){status.Text="已登录："+session.Username;StyleHeader("设置");}}
   catch(OperationCanceledException){status.Text="登录已取消或超时。";}
   catch(Exception)when(operation.IsCancellationRequested){status.Text="登录已取消或超时。";}
   catch(Exception ex){status.Text="登录未完成："+ExplainLoginFailure(ex,trace);}
   finally{if(prompt is not null){prompt.Tag=true;prompt.Close();}active=null;login.IsEnabled=refresh.IsEnabled=logout.IsEnabled=true;cancel.Visibility=Visibility.Collapsed;UpdateAccountHeader();if(microsoftSession is not null && status.IsLoaded)PopulateMicrosoftAccount(body);}
  }
  login.Click+=(_,_)=>Authenticate(true);refresh.Click+=(_,_)=>Authenticate(false);
  body.Children.Add(new Separator{Margin=new Thickness(0,20,0,16)});
  var secondary=new WrapPanel();
  body.Children.Add(T("会话加密保存在当前 Windows 用户的数据目录中。",12));
  body.Children.Add(secondary);secondary.Children.Add(B("清除本机登录缓存",()=>{if(active is not null)return;try{microsoftAccounts?.ClearLocalCache();var path=System.IO.Path.Combine(data,"microsoft-account.bin");System.IO.File.Delete(path);System.IO.File.Delete(path+".session");microsoftAccounts=null;microsoftSession=null;UpdateAccountHeader();PopulateMicrosoftAccount(body);}catch(Exception){status.Text="清除失败，请等待账号操作结束后重试。";}}));
  secondary.Children.Add(B("返回首页",()=>Show("启动")));
 }
 async void RestoreAccountCard(StackPanel body)
 {
  try{using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(30));microsoftSession=await Accounts.Refresh(timeout.Token,reuse:true);UpdateAccountHeader();}
  catch(Exception){Status.Text="正版会话未能恢复，请重新登录。";}
  if(body.IsLoaded)PopulateMicrosoftAccount(body);
 }
 internal static string ExplainLoginFailure(Exception ex,LoginHttpTrace trace)
 {
  if(ex is InvalidOperationException && ex.Message.Contains("Client ID",StringComparison.Ordinal))return ex.Message;
  var detail=trace.Failure();
  for(Exception? current=ex;current!=null;current=current.InnerException){
   if(current is XboxAuthNet.XboxLive.XboxAuthException xbox && xbox.Error is {} code &&
      System.Text.RegularExpressions.Regex.IsMatch(code,@"\A(?:[0-9]{1,10}|0[xX][0-9A-Fa-f]{1,8})\z"))
    return (detail??$"Xbox 验证失败（HTTP {xbox.StatusCode}）。")+" XErr "+code;
  }
  if(detail!=null)return detail+(detail.Contains("后续处理")?" "+ex.GetBaseException().GetType().Name:"");
  var reason=ex.GetBaseException();
  if(reason is Microsoft.Identity.Client.MsalException msal)
   return "微软授权失败，请检查应用 ID 和授权设置。错误码 "+msal.ErrorCode;
  if(reason is System.Net.Http.HttpRequestException http)
   return "登录服务请求失败，请检查网络。"+(http.StatusCode is {} status?" HTTP "+(int)status:http.HttpRequestError.ToString());
  return (trace.LastStage??"账号登录")+"未完成。错误类型 "+reason.GetType().Name+"。请重试或反馈此提示。";
 }

}




