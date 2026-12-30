using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace DMLauncher;

public partial class MainWindow
{
 void ShowGameWelcome()
 {
  var overlay=new Grid{Background=new SolidColorBrush(Color.FromArgb(100,10,30,60))};
  Panel.SetZIndex(overlay,20);
  AutomationProperties.SetAutomationId(overlay,"GameWelcome");
  KeyboardNavigation.SetTabNavigation(overlay,KeyboardNavigationMode.Cycle);
  var body=S();
  body.Children.Add(T("准备好你的第一个世界",28,true));
  body.Children.Add(T("已有游戏可以扫描添加，也可以下载一个新版本。",15));
  var feedback=T("",13);
  void Continue(Action next)
  {
   try{LauncherSettings.Save(data,LauncherSettings.Active with {GameWelcomeSeen=true});}
   catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){feedback.Text="无法保存引导状态："+ex.Message;return;}
   Surface.Children.Remove(overlay);
   next();
  }
  Button Choice(string title,string detail,string glyph,Action next)
  {
   var content=new StackPanel();
   var heading=new StackPanel{Orientation=Orientation.Horizontal};
   heading.Children.Add(Glyph(glyph,22));
   var label=T(title,18,true);label.Margin=new Thickness(12,0,0,6);heading.Children.Add(label);
   content.Children.Add(heading);content.Children.Add(T(detail,13));
   var button=B(title,()=>Continue(next));
   button.Content=content;button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
   button.Margin=new Thickness(0,6,0,6);button.Padding=new Thickness(18,12,18,8);
   AutomationProperties.SetName(button,title);
   return button;
  }
  body.Children.Add(Choice("扫描已有游戏","查找电脑中的 Minecraft 游戏和整合包。","\uE721",()=>ShowLocalGameScan(null,true)));
  body.Children.Add(Choice("下载游戏","选择游戏版本，自动准备所需运行环境。","\uE896",ShowInstallWizard));
  body.Children.Add(Choice("加入朋友的房间","输入联机码，自动匹配房主的游戏环境。","\uE716",ShowWelcomeRoomEntry));
  body.Children.Add(feedback);
  var skip=B("暂时跳过",()=>Continue(()=>Show("启动")));body.Children.Add(skip);
  var scroll=new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,MaxHeight=560};
  var card=new Border{Child=scroll,MaxWidth=560,Padding=new Thickness(28),Margin=new Thickness(24),
   Background=new SolidColorBrush(Color.FromArgb(248,229,241,255)),CornerRadius=new CornerRadius(18),
   BorderBrush=Brushes.White,BorderThickness=new Thickness(1),VerticalAlignment=VerticalAlignment.Center};
  overlay.Children.Add(card);Surface.Children.Add(overlay);
  overlay.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Escape){e.Handled=true;Continue(()=>Show("启动"));}};
  skip.Focus();
 }

 void ShowWelcomeRoomEntry()
 {
  ShowWorkspace("联机","联机大厅",body=>
  {
   body.Children.Add(T("加入朋友的世界",28,true));
   body.Children.Add(T("输入房主分享的 联机码，自动准备游戏环境。",15));
   var code=new TextBox{MaxLength=32,Height=38};body.Children.Add(code);
   var feedback=T("",13);body.Children.Add(feedback);
   void Join()
   {
    if(IsTerraCode(code.Text)){ShowTerra(code.Text);return;}
    if(LanRoomDirectory.NormalizeCode(code.Text) is not {} normalized){feedback.Text="请检查联机码是否完整。";return;}
    ShowLanRoomLookup(normalized);
   }
   body.Children.Add(B("加入房间",Join,true));
   code.KeyDown+=(_,e)=>{if(e.Key==Key.Enter){e.Handled=true;Join();}};
   body.Children.Add(B("返回",ShowGameWelcome));
  });
 }
}
