using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace DMLauncher;
public partial class MainWindow
{
 void PopulateIdentityCard(StackPanel body,bool offline)
 {
  var card=new StackPanel{Width=320,HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(0,24,0,0)};
  var avatar=new Grid{Width=76,Height=76,Background=new SolidColorBrush(Color.FromRgb(29,98,122)),Margin=new Thickness(0,12,0,18),ToolTip="默认玩家头像"};
  avatar.Children.Add(new Border{Margin=new Thickness(9),Background=new SolidColorBrush(Color.FromRgb(76,192,206))});
  foreach(var left in new[]{22d,46d})avatar.Children.Add(new Border{Width=8,Height=13,Background=Brushes.White,HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(left,30,0,0)});
  card.Children.Add(avatar);
  var label=T(offline?LauncherSettings.Active.PlayerName:microsoftSession!.Username??"玩家",23,true);label.TextAlignment=TextAlignment.Center;card.Children.Add(label);
  var actions=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center};
  void Icon(string glyph,string tooltip,params (string Label,Action Action)[] entries)
  {
   var button=B(tooltip,()=>{});button.Content=tooltip=="皮肤与披风"
    ?new System.Windows.Shapes.Path{Data=Geometry.Parse("M8,2 L12,5 L16,5 L20,2 L28,8 L24,14 L20,12 L20,28 L8,28 L8,12 L4,14 L0,8 Z"),Stroke=blue,StrokeThickness=2,StrokeLineJoin=PenLineJoin.Round,Stretch=Stretch.Uniform,Width=21,Height=21}
    :Glyph(glyph,21);button.ToolTip=tooltip;button.Width=44;button.Height=36;button.Padding=new Thickness(6);button.Margin=new Thickness(2);button.Background=Brushes.Transparent;button.BorderBrush=Brushes.Transparent;
   System.Windows.Automation.AutomationProperties.SetName(button,tooltip);
   var menu=new ContextMenu();foreach(var entry in entries){var item=new MenuItem{Header=entry.Label};item.Click+=(_,_)=>entry.Action();menu.Items.Add(item);}
   button.ContextMenu=menu;button.Click+=(_,_)=>{menu.PlacementTarget=button;menu.IsOpen=true;};actions.Children.Add(button);
  }
  void EditName()
  {
   var content=S();content.Children.Add(T("修改离线名字",22,true));var input=new TextBox{Text=LauncherSettings.Active.PlayerName,MaxLength=16,MinWidth=260};content.Children.Add(input);var feedback=T("3–16 位英文字母、数字或下划线",12);content.Children.Add(feedback);
   input.TextChanged+=(_,_)=>{if(!ValidOfflineName(input.Text)){feedback.Text="名字无效，已保留原名字。";return;}try{LauncherSettings.Save(data,LauncherSettings.Active with{PlayerName=input.Text});label.Text=input.Text;UpdateAccountHeader();feedback.Text="已保存";}catch(System.Exception ex){feedback.Text=ex.Message;}};Dialog("修改名字",content);
  }
  if(offline)Icon("\uE7E6","皮肤与披风",("本地皮肤预览",()=>ShowWorkspace("设置","账号",p=>PopulateLocalSkin(p,new LaunchSettingsPreview(),true))));
  else Icon("\uE7E6","皮肤与披风",("修改正版皮肤",()=>OpenResourceAddress(new System.Uri("https://www.minecraft.net/msaprofile/mygames/editskin"))));
  if(offline)Icon("\uE70F","修改信息",("修改名字",EditName));
  else Icon("\uE70F","修改信息",("修改玩家名",()=>OpenResourceAddress(new System.Uri("https://www.minecraft.net/msaprofile"))),("修改密码",()=>OpenResourceAddress(new System.Uri("https://account.microsoft.com/security"))));
  if(!offline)Icon("\uE8AB","切换账号",("正版模式",()=>OpenAccountMode(false,true)),("离线模式",()=>OpenAccountMode(true,true)),("切换微软账号",()=>{accountPanelOffline=false;ShowWorkspace("设置","账号",p=>PopulateMicrosoftAccount(p,true));}));
  card.Children.Add(new Border{Child=actions,Background=new SolidColorBrush(Color.FromRgb(228,239,252)),CornerRadius=new CornerRadius(8),HorizontalAlignment=HorizontalAlignment.Center,Padding=new Thickness(6)});
  var feedbackText=T("",12);card.Children.Add(feedbackText);
  var logout=B("退出登录",()=>{try{if(offline)LauncherSettings.Save(data,LauncherSettings.Active with{UseOfflineAccount=false});else{Accounts.Logout();microsoftSession=null;}accountPanelOffline=offline;UpdateAccountHeader();PopulateMicrosoftAccount(body);}catch(System.Exception ex){feedbackText.Text="退出失败："+ex.Message;}});logout.HorizontalAlignment=HorizontalAlignment.Center;logout.Margin=new Thickness(0,22,0,0);card.Children.Add(logout);body.Children.Add(card);
 }
}


