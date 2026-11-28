using System.IO;
using System.Net.Http;
using System.Windows;
using System.Windows.Controls;

namespace DMLauncher;

public partial class MainWindow
{
 void ShowPeerRoomLookup(string code)
 {
  ShowWorkspace("联机","环境准备",body=>
  {
   body.Children.Add(T("正在查找房间 "+code[..4]+" "+code[4..],25,true));
   var feedback=T("正在连接房间并读取游戏环境…",14);body.Children.Add(feedback);
   var password=new PasswordBox{MaxLength=128,Height=36,Padding=new Thickness(10,4,10,4),Visibility=Visibility.Collapsed};
   body.Children.Add(password);
   var busy=false;
   async void Resolve()
   {
    if(busy)return;
    busy=true;password.IsEnabled=false;
    try
    {
     var invitation=await PeerDirectoryClient.Resolve(code,password.Password,CancellationToken.None);
     if(!feedback.IsLoaded)return;
     ShowPeerRoom();
     RunPeerRoom(null,"",0,invitation);
    }
    catch(Exception ex) when(ex is IOException or HttpRequestException or OperationCanceledException)
    {
     if(!feedback.IsLoaded)return;
     feedback.Text=ex.Message;
     if(ex is IOException && ex.Message=="需要正确的房间密码。"){
      password.Visibility=Visibility.Visible;feedback.Text="此房间需要密码。验证通过后开始匹配游戏环境。";password.IsEnabled=true;password.Focus();
     }
    }
    finally{busy=false;password.IsEnabled=true;}
   }
   body.Children.Add(B("验证并匹配环境",Resolve,true));
   password.KeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Enter){e.Handled=true;Resolve();}};
   body.Children.Add(B("返回首页",()=>Show("启动")));
   feedback.Loaded+=(_,_)=>Resolve();
  });
 }
}
