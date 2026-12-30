using System.IO;
using System.Net.Http;
using System.Windows;
using System.Windows.Controls;

namespace DMLauncher;

public partial class MainWindow
{
 void ShowPeerRoomLookup(string code)=>ShowWorkspace("联机","加入并启动",panel=>PopulatePeerRoomLookup(panel,code));
 void ShowPeerJoin(string invitation)
 {
  if(Uri.TryCreate(invitation.Trim(),UriKind.Absolute,out var link)&&link.Scheme.Equals("dmjoin",StringComparison.OrdinalIgnoreCase)&&link.Host.Equals("invite",StringComparison.OrdinalIgnoreCase))
  {
   var values=System.Web.HttpUtility.ParseQueryString(link.Query);
   invitation=values["invite"]??values["code"]??"";
  }
  ShowWorkspace("\u8054\u673a","\u52a0\u5165\u5e76\u542f\u52a8",panel=>PopulatePeerJoin(panel,invitation));
 }
 void PopulatePeerJoin(StackPanel panel,string invitation)
  =>PopulatePeerJoinWithRoute(panel,invitation,false);
 void PopulatePeerJoinWithRoute(StackPanel panel,string invitation,bool preferHost)
 {
  panel.Children.Clear();
  try{RunPeerRoomWithRoute(null,"",0,PeerRoomInvite.Parse(invitation),"",panel,preferHost);}
  catch(Exception ex) when(ex is IOException or InvalidDataException or ArgumentException){panel.Children.Add(T("邀请无法读取："+ex.Message,16));panel.Children.Add(B("返回首页",()=>Show("启动")));}
 }
 void PopulatePeerRoomLookup(StackPanel panel,string code)
 {
  panel.Children.Clear();
  panel.Children.Add(T("加入并启动 · "+code,25,true));
  if(!PeerDirectoryClient.IsConfigured)
  {
   panel.Children.Add(T("同一局域网没有发现这个房间。异地联机请粘贴房主复制的完整邀请。",16));
   var input=new TextBox{MaxLength=16384,MinHeight=44,ToolTip="完整 DMJOIN1 邀请"};panel.Children.Add(input);
   panel.Children.Add(B("粘贴邀请",()=>{try{if(Clipboard.ContainsText())input.Text=Clipboard.GetText();}catch(System.Runtime.InteropServices.ExternalException){Status.Text="剪贴板暂不可用，请手动粘贴。";}}));
   panel.Children.Add(B("加入并启动",()=>PopulatePeerJoin(panel,input.Text.Trim()),true));
   panel.Children.Add(B("返回首页",()=>Show("启动")));return;
  }
  var feedback=T("局域网未发现房间，正在查询跨网络房间…",14);panel.Children.Add(feedback);
  var password=new PasswordBox{MaxLength=128,Height=36,Padding=new Thickness(10,4,10,4),Visibility=Visibility.Collapsed};panel.Children.Add(password);
  var operation=new CancellationTokenSource();
  RoutedEventHandler unload=(_,_)=>operation.Cancel();panel.Unloaded+=unload;
  var busy=false;
  async void Resolve()
  {
   if(busy||operation.IsCancellationRequested)return;
   busy=true;password.IsEnabled=false;
   try
   {
    var invitation=await PeerDirectoryClient.Resolve(code,password.Password,operation.Token);
    operation.Token.ThrowIfCancellationRequested();
    panel.Unloaded-=unload;
    operation.Dispose();
    RunPeerRoom(null,"",0,invitation,guestPanel:panel);
   }
   catch(Exception ex) when(ex is IOException or InvalidDataException or HttpRequestException or OperationCanceledException)
   {
    if(operation.IsCancellationRequested){feedback.Text="已取消查找。";return;}
    feedback.Text=ex.Message;
    if(ex is IOException && ex.Message=="需要正确的房间密码。"){
     password.Visibility=Visibility.Visible;feedback.Text="此房间需要密码。验证通过后准备游戏并启动。";password.IsEnabled=true;password.Focus();
    }
   }
   finally{busy=false;password.IsEnabled=true;}
  }
  panel.Children.Add(B("验证并加入",Resolve,true));
  password.KeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Enter){e.Handled=true;Resolve();}};
  panel.Children.Add(B("取消",()=>operation.Cancel()));
  panel.Children.Add(B("返回首页",()=>Show("启动")));
  Resolve();
 }
}
