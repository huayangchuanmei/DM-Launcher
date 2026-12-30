using System.Diagnostics.CodeAnalysis;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace DMLauncher;

public partial class MainWindow
{
 internal static bool IsMicrosoftDeviceAddress(string url,[NotNullWhen(true)] out Uri? address)
  => Uri.TryCreate(url,UriKind.Absolute,out address) && address.Scheme=="https"
    && address.IsDefaultPort && address.UserInfo.Length==0
    && (address.IdnHost is "microsoft.com" or "www.microsoft.com" or "login.microsoftonline.com" or "login.live.com"
      || address.IdnHost=="aka.ms" && address.AbsolutePath.TrimEnd('/').Equals("/devicelogin",StringComparison.OrdinalIgnoreCase));

 static bool CopyMicrosoftCode(string code)
 {
  try{Clipboard.SetText(code);return true;}
  catch(Exception ex)when(ex is System.Runtime.InteropServices.ExternalException or InvalidOperationException){return false;}
 }

 Window ShowMicrosoftCode(string code,Uri address,CancellationTokenSource operation,Func<string,bool>? copyCode=null,Action<Uri>? openPage=null)
 {
  var token=operation.Token;
  token.ThrowIfCancellationRequested();
  var ink=new SolidColorBrush(Color.FromRgb(22,41,65));
  var dialog=new Window{
   Owner=this,Title="DM Launcher · 微软账号登录",ShowInTaskbar=false,
   WindowStartupLocation=WindowStartupLocation.CenterOwner,ResizeMode=ResizeMode.NoResize,
   Width=488,SizeToContent=SizeToContent.Height,FontFamily=FontFamily,FontSize=14,
   Background=Brushes.White,Foreground=ink,UseLayoutRounding=true
  };
  dialog.Resources[typeof(Button)]=FindResource(typeof(Button));
  var body=new StackPanel{Margin=new Thickness(26,24,26,22)};
  dialog.Content=body;
  var heading=T("请将登录代码粘贴到微软登录页",21,true);
  var hint=T("",15);
  AutomationProperties.SetLiveSetting(heading,AutomationLiveSetting.Polite);
  body.Children.Add(heading);
  body.Children.Add(hint);

  var row=new DockPanel();
  var value=new TextBox{
   Text=code,IsReadOnly=true,BorderThickness=new Thickness(0),Background=Brushes.Transparent,
   Foreground=ink,FontFamily=new FontFamily("Consolas"),FontSize=27,FontWeight=FontWeights.Bold,
   VerticalAlignment=VerticalAlignment.Center,Padding=new Thickness(4,0,0,0)
  };
  AutomationProperties.SetName(value,"微软登录代码");
  void Copy()
  {
   var copied=(copyCode??CopyMicrosoftCode)(code);
   hint.Text=copied?"登录代码已复制，请在网页中按 Ctrl + V 粘贴。":"请复制下方代码，或在微软登录页手动输入。";
   if(!copied){value.Focus();value.SelectAll();}
  }
  var copy=B("复制登录代码",Copy,true);
  copy.Margin=new Thickness(0);
  copy.Background=blue;
  DockPanel.SetDock(copy,Dock.Right);
  row.Children.Add(copy);
  row.Children.Add(value);
  var accent=((SolidColorBrush)blue).Color;
  body.Children.Add(new Border{
   Child=row,Padding=new Thickness(12),CornerRadius=new CornerRadius(10),
   Background=new SolidColorBrush(accent){Opacity=.10},Margin=new Thickness(0,4,0,16)
  });
  var note=T("等待网页授权…  "+address.IdnHost+"\n请勿将登录代码发给他人。",13);
  note.Foreground=new SolidColorBrush(Color.FromRgb(66,82,99));
  body.Children.Add(note);
  var actions=new DockPanel{Margin=new Thickness(0,8,0,0)};
  var cancel=B("取消登录",()=>dialog.Close());
  cancel.Foreground=ink;dialog.PreviewKeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Escape)dialog.Close();};
  cancel.Margin=new Thickness(0,0,12,0);
  actions.Children.Add(cancel);
  void Open(){
   if(!token.IsCancellationRequested)(openPage??OpenResourceAddress)(address);
  }
  var proceed=B("重新打开微软登录页",Open);
  proceed.Margin=new Thickness(0);
  static double Linear(byte x)=>x<=10?x/3294.6:Math.Pow((x/255d+.055)/1.055,2.4);
  var light=.2126*Linear(accent.R)+.7152*Linear(accent.G)+.0722*Linear(accent.B);
  copy.Foreground=light>.183?Brushes.Black:Brushes.White;
  actions.Children.Add(proceed);
  body.Children.Add(actions);
  var close=token.Register(()=>dialog.Dispatcher.InvokeAsync(()=>{if(dialog.IsVisible)dialog.Close();}));
  dialog.Closed+=(_,_)=>{
   close.Dispose();
   if(dialog.Tag is not true&&!token.IsCancellationRequested)operation.Cancel();
  };
  dialog.Show();
  Copy();
  Open();
  return dialog;
 }
}
