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
  body.Children.Add(T("账号与游戏身份",28,true));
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
  string? deviceCode=null;string? verificationUrl=null;
  var devicePanel=S();devicePanel.Visibility=Visibility.Collapsed;
  var codeText=T("",24,true);devicePanel.Children.Add(codeText);
  devicePanel.Children.Add(B("复制代码",()=>{if(deviceCode is null)return;try{Clipboard.SetText(deviceCode);}catch(System.Runtime.InteropServices.COMException){status.Text="复制失败，请手动输入上面的代码。";}}));
  devicePanel.Children.Add(B("重新打开登录网页",()=>{if(verificationUrl is not null)OpenResourceAddress(new Uri(verificationUrl));}));body.Children.Add(devicePanel);
  var login=B("登录或切换微软账号",()=>{},true);body.Children.Add(login);
  var refresh=B("刷新登录状态",()=>{});body.Children.Add(refresh);
  var detected=T("",13);detected.Visibility=Visibility.Collapsed;body.Children.Add(detected);
  var detect=B("检测其他启动器的正版会话",()=>{
   try
   {
    var accounts=OtherLauncherAccountDiscovery.Scan();
    if(accounts.Count==0){detected.Text="未找到官方启动器、PCL2 或 HMCL 的本地账号文件。";}
    else
    {
     var lines=accounts.Select(a=>$"{a.Launcher}：{a.Email??a.Name??"已检测到账号"}（{(a.HasToken?"检测到会话":"需要重新授权")}）");
     detected.Text="已检测到："+string.Join("；",lines)+"。为保护账号，不直接复制第三方令牌；点击上方登录会复用微软授权窗口。";
    }
   }
   catch(Exception ex){detected.Text="检测失败："+ex.Message;}
   detected.Visibility=Visibility.Visible;
  });body.Children.Add(detect);
  var logout=B("退出账号",()=>{try{Accounts.Logout();microsoftSession=null;UpdateAccountHeader();PopulateMicrosoftAccount(body);}catch(Exception){status.Text="清除账号失败，请检查数据目录权限。";}});body.Children.Add(logout);

  CancellationTokenSource? active=null;
  RoutedEventHandler unload=(_,_)=>active?.Cancel();status.Unloaded+=unload;
  var cancel=B("取消登录",()=>active?.Cancel());cancel.IsEnabled=false;body.Children.Add(cancel);
  async void Authenticate(bool interactive)
  {
   if(active is not null)return;
   using var operation=new CancellationTokenSource(TimeSpan.FromMinutes(15));active=operation;
   login.IsEnabled=refresh.IsEnabled=logout.IsEnabled=false;cancel.IsEnabled=true;
   status.Text=interactive?"正在生成微软设备登录代码…":"正在刷新游戏会话…";
   devicePanel.Visibility=Visibility.Collapsed;deviceCode=null;verificationUrl=null;
   var browserOpened=false;
   try{var session=interactive?await Accounts.LoginDeviceCode(operation.Token,(code,url)=>Dispatcher.Invoke(()=>
   {
    deviceCode=code;verificationUrl=url;codeText.Text="登录代码："+code;devicePanel.Visibility=Visibility.Visible;
    status.Text="请在 "+url+" 输入上面的代码，等待授权完成。";
    if(!browserOpened)
    {
     browserOpened=true;
     try{Clipboard.SetText(code);}catch(System.Runtime.InteropServices.COMException){};
     OpenResourceAddress(new Uri(url));
    }
   })):await Accounts.Refresh(operation.Token);operation.Token.ThrowIfCancellationRequested();microsoftSession=session;accountPanelOffline=false;LauncherSettings.Save(data,LauncherSettings.Active with{UseOfflineAccount=false});if(status.IsLoaded){status.Text="已登录："+session.Username;StyleHeader("设置");}}
   catch(OperationCanceledException){status.Text="登录已取消或超时。";}
   catch(Exception ex){status.Text="登录未完成："+ExplainLoginFailure(ex);}
   finally{active=null;login.IsEnabled=refresh.IsEnabled=logout.IsEnabled=true;cancel.IsEnabled=false;UpdateAccountHeader();if(microsoftSession is not null && status.IsLoaded)PopulateMicrosoftAccount(body);}
  }
  login.Click+=(_,_)=>Authenticate(true);refresh.Click+=(_,_)=>Authenticate(false);
  body.Children.Add(T("会话加密保存在当前 Windows 用户的数据目录中。",12));
  body.Children.Add(B("清除本机登录缓存",()=>{if(active is not null)return;try{microsoftAccounts?.ClearLocalCache();var path=System.IO.Path.Combine(data,"microsoft-account.bin");System.IO.File.Delete(path);microsoftAccounts=null;microsoftSession=null;UpdateAccountHeader();PopulateMicrosoftAccount(body);}catch(Exception){status.Text="清除失败，请等待账号操作结束后重试。";}}));
  body.Children.Add(B("返回首页",()=>Show("启动")));
 }
 async void RestoreAccountCard(StackPanel body)
 {
  try{using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(30));microsoftSession=await Accounts.Refresh(timeout.Token);UpdateAccountHeader();}
  catch(Exception){Status.Text="正版会话未能恢复，请重新登录。";}
  if(body.IsLoaded)PopulateMicrosoftAccount(body);
 }
 static string ExplainLoginFailure(Exception ex)
 {
  if(ex is InvalidOperationException && ex.Message.Contains("Client ID",StringComparison.Ordinal))return ex.Message;
  var messages=new List<string>();for(Exception? current=ex;current is not null;current=current.InnerException)messages.Add(current.Message);var text=string.Join(" ",messages);
  if(text.Contains("WebView2",StringComparison.OrdinalIgnoreCase)||text.Contains("CoreWebView2",StringComparison.OrdinalIgnoreCase))return "未检测到 WebView2 运行环境，请安装 Microsoft Edge WebView2 Runtime 后重试。";
  if(text.Contains("Xbox",StringComparison.OrdinalIgnoreCase)||text.Contains("Minecraft",StringComparison.OrdinalIgnoreCase)||text.Contains("entitlement",StringComparison.OrdinalIgnoreCase)||text.Contains("profile",StringComparison.OrdinalIgnoreCase))return "微软账号授权成功，但没有返回 Java 版游戏档案。请确认账号拥有 Minecraft Java 版，并在官方启动器登录后重试。";
  if(text.Contains("cancel",StringComparison.OrdinalIgnoreCase)||text.Contains("取消",StringComparison.OrdinalIgnoreCase))return "授权窗口已取消。";
  if(text.Contains("network",StringComparison.OrdinalIgnoreCase)||text.Contains("http",StringComparison.OrdinalIgnoreCase)||text.Contains("timeout",StringComparison.OrdinalIgnoreCase))return "网络请求失败，请检查代理、防火墙和系统时间后重试。";
  return RedactDiagnostic(ex.GetType().Name+": "+text);
 }
}




