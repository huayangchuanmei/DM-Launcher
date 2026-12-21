using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace DMLauncher;
public partial class MainWindow
{
 bool? accountPanelOffline;
 static bool ValidOfflineName(string value)=>value.Length is >=3 and <=16 && value.All(c=>char.IsAsciiLetterOrDigit(c)||c=='_');
 string CurrentIdentity => LauncherSettings.Active.UseOfflineAccount ? (ValidOfflineName(LauncherSettings.Active.PlayerName)?LauncherSettings.Active.PlayerName:"未设置名字") : microsoftSession?.Username??"尚未登录";
 void UpdateAccountHeader()
 {
  var mode=LauncherSettings.Active.UseOfflineAccount?"离线":"正版";
  Account.Content=CurrentIdentity+(microsoftSession is not null||LauncherSettings.Active.UseOfflineAccount?" · "+mode:"")+"⌄";
  if(LauncherSettings.Active.UseOfflineAccount||microsoftSession!=null){
   var panel=new StackPanel{Orientation=Orientation.Horizontal};
   panel.Children.Add(Face(Appearance(CurrentIdentity,LauncherSettings.Active.UseOfflineAccount).Skin,22));
   panel.Children.Add(new TextBlock{Text=CurrentIdentity+" · "+mode+" ⌄",VerticalAlignment=VerticalAlignment.Center});
   Account.Content=panel;
  }
  Account.ToolTip="当前使用："+mode+" · "+CurrentIdentity;
  System.Windows.Automation.AutomationProperties.SetName(Account,CurrentIdentity);
 }
 void OpenAccountMode(bool offline,bool activateSaved=false)
 {
  accountPanelOffline=offline;
  if(activateSaved && !offline && microsoftSession is not null)LauncherSettings.Save(data,LauncherSettings.Active with{UseOfflineAccount=false});
  if(activateSaved && offline && ValidOfflineName(LauncherSettings.Active.PlayerName))LauncherSettings.Save(data,LauncherSettings.Active with{UseOfflineAccount=true});
  Show("设置","账号");
 }
 void AddOfflineAccountControls(StackPanel body)
 {
  var offline=accountPanelOffline??LauncherSettings.Active.UseOfflineAccount;
  var identity=T("当前使用："+(LauncherSettings.Active.UseOfflineAccount?"离线 · ":microsoftSession is null?"":"正版 · ")+CurrentIdentity,16,true);if(offline&&!ValidOfflineName(LauncherSettings.Active.PlayerName))body.Children.Add(identity);
  var modes=new WrapPanel();
  modes.Children.Add(B("正版模式",()=>OpenAccountMode(false,true),!offline));
  modes.Children.Add(B("离线模式",()=>OpenAccountMode(true,true),offline));body.Children.Add(modes);
  foreach(var button in modes.Children.OfType<Button>())if(!Equals(button.Background,blue) && button.Foreground!=Brushes.White){button.Background=new SolidColorBrush(Color.FromRgb(225,229,235));button.Foreground=Brushes.Gray;}
  if(offline && LauncherSettings.Active.UseOfflineAccount && ValidOfflineName(LauncherSettings.Active.PlayerName)){PopulateIdentityCard(body,true);return;}
  if(!offline)
  {
   if(microsoftSession is not null && LauncherSettings.Active.UseOfflineAccount)
    body.Children.Add(B("使用已登录的正版账号",()=>{LauncherSettings.Save(data,LauncherSettings.Active with{UseOfflineAccount=false});UpdateAccountHeader();PopulateMicrosoftAccount(body);},true));
   return;
  }
  var card=S();card.MaxWidth=560;card.HorizontalAlignment=HorizontalAlignment.Left;
  card.Children.Add(T("离线玩家",22,true));card.Children.Add(T("无需微软账号，设置名字即可使用。",14));card.Children.Add(T("玩家名称",15,true));
  var name=new TextBox{Text=LauncherSettings.Active.PlayerName,MaxLength=16,MinWidth=280,HorizontalAlignment=HorizontalAlignment.Stretch,Margin=new Thickness(0,8,0,8),ToolTip="3–16 位英文字母、数字或下划线"};
  System.Windows.Automation.AutomationProperties.SetAutomationId(name,"OfflinePlayerName");card.Children.Add(name);
  var feedback=T("3–16 位英文字母、数字或下划线；合法名字自动保存。",12);card.Children.Add(feedback);
  var use=B("使用离线模式",()=>
  {
   if(!ValidOfflineName(name.Text)){feedback.Text="请输入 3–16 位英文字母、数字或下划线。";return;}
   try{LauncherSettings.Save(data,LauncherSettings.Active with{PlayerName=name.Text,UseOfflineAccount=true});UpdateAccountHeader();PopulateMicrosoftAccount(body);}
   catch(System.Exception ex){feedback.Text="保存失败："+ex.Message;}
  },true);use.IsEnabled=ValidOfflineName(name.Text);card.Children.Add(use);
  name.TextChanged+=(_,_)=>
  {
   var value=name.Text;use.IsEnabled=ValidOfflineName(value);
   if(!use.IsEnabled){feedback.Text="请输入 3–16 位英文字母、数字或下划线；保留上次有效名字。";return;}
   try{LauncherSettings.Save(data,LauncherSettings.Active with{PlayerName=value});UpdateAccountHeader();feedback.Text="已保存："+value;identity.Text="当前使用："+(LauncherSettings.Active.UseOfflineAccount?"离线 · "+value:CurrentIdentity);}
   catch(System.Exception ex){feedback.Text="保存失败："+ex.Message;}
  };
  body.Children.Add(new Border{Child=card,Padding=new Thickness(20),Margin=new Thickness(0,12,0,12),CornerRadius=new CornerRadius(12),BorderThickness=new Thickness(1),BorderBrush=new SolidColorBrush(Color.FromRgb(150,185,225)),HorizontalAlignment=HorizontalAlignment.Left});
  body.Children.Add(T("皮肤外观",18,true));body.Children.Add(B("皮肤与披风",()=>Show("外观","皮肤广场")));
  body.Children.Add(T("游戏内皮肤需要对应模组支持；本地预览不会自动应用到游戏。",12));
  body.Children.Add(T("离线身份用于单人游戏及允许离线身份的联机。切换身份在下次启动游戏时生效。",12));body.Children.Add(B("返回首页",()=>Show("启动")));
 }
}


