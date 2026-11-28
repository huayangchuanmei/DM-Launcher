using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace DMLauncher;
public partial class MainWindow
{
 void AccountProfile(StackPanel body,bool preview)
 {
  var profile=new Grid();profile.ColumnDefinitions.Add(new(){Width=new GridLength(70)});profile.ColumnDefinitions.Add(new());var icon=Glyph("\uE77B",38);icon.Foreground=blue;icon.VerticalAlignment=VerticalAlignment.Center;profile.Children.Add(icon);var info=new StackPanel();info.Children.Add(JavaText(preview?"账号资料未读取 · 测试状态":"尚未登录",23,true));info.Children.Add(JavaText("微软账号 · 真实登录与资料读取尚未接入",13));Grid.SetColumn(info,1);profile.Children.Add(info);body.Children.Add(JavaPreviewPanel(profile,14));
 }
 void AccountStateRow(StackPanel body,string label,string value,bool warning=false)
 {
  var state=JavaText(value,15,true);state.Margin=new Thickness(10,5,10,5);if(warning)state.Foreground=new SolidColorBrush(Color.FromRgb(163,91,10));body.Children.Add(GlobalGameField(label,new Border{Child=state,CornerRadius=new CornerRadius(7),Background=new SolidColorBrush(Color.FromArgb(100,192,214,246))},null,48));
 }
 void PopulateAccountStatus(StackPanel body,bool expiredPreview=false)
 {
  if(!expiredPreview){PopulateMicrosoftAccount(body);return;}
  body.Children.Clear();body.Children.Add(JavaText("设置 / 账号",12));body.Children.Add(JavaText(expiredPreview?"登录会话已过期":"账号与游戏身份",28,true));body.Children.Add(JavaText(expiredPreview?"过期状态布局预览 · 未读取实际账号会话。":"管理用于启动与联机的账号。",13));AccountProfile(body,expiredPreview);
  AccountStateRow(body,"登录会话",expiredPreview?"已过期（测试状态）":"未登录",expiredPreview);AccountStateRow(body,"Java版游戏资格","未检查");AccountStateRow(body,"多人游戏权限","未检查");var info=JavaText(expiredPreview?"需要有效会话的加入流程不能继续；历史检查结果不能替代当前验证。":"尚无有效登录会话；游戏资格与多人权限需要分别验证。",13);body.Children.Add(JavaPreviewPanel(info,12,true));
  var actions=new WrapPanel{Margin=new Thickness(0,14,0,0)};var login=B(expiredPreview?"重新登录":"微软账号登录",()=>{},true);login.IsEnabled=false;login.ToolTip="微软浏览器授权、会话保存与刷新尚未接入";actions.Children.Add(login);var change=B("切换账号",()=>{});change.IsEnabled=false;change.ToolTip="账号管理尚未接入";actions.Children.Add(change);actions.Children.Add(B("查看多人权限",()=>PopulateMultiplayerPermissions(body,false,expiredPreview)));actions.Children.Add(B("返回启动页",()=>Show("启动")));body.Children.Add(actions);
  if (!expiredPreview)
  {
   body.Children.Add(JavaText("本地身份",18,true));
   body.Children.Add(JavaText(LauncherSettings.Load(data).PlayerName is {Length:>0} name ? name : GetLocalPlayerName(),15));
   body.Children.Add(B("修改玩家名与启动设置",()=>Show("设置","游戏")));
   body.Children.Add(JavaText("当前可使用本地身份启动游戏。微软正版登录尚需注册并配置启动器应用及完成授权接入；当前不会显示虚假的登录或资格验证结果。",13));
   body.Children.Add(B("返回首页",()=>Show("启动")));
  }
 }
 void PopulateMultiplayerPermissions(StackPanel body,bool restrictedPreview=false,bool expiredReturnPreview=false)
 {
  body.Children.Clear();body.Children.Add(JavaText("设置 / 账号 / 多人权限",12));body.Children.Add(JavaText(restrictedPreview?"多人游戏权限受限":"多人游戏权限",28,true));body.Children.Add(JavaText(restrictedPreview?"权限受限布局预览 · 未查询真实账号权限。":"权限尚未查询，需要有效登录会话后检查。",13));AccountProfile(body,restrictedPreview);
  AccountStateRow(body,"登录会话","未验证");AccountStateRow(body,"Java版游戏资格","未检查");AccountStateRow(body,"多人游戏权限",restrictedPreview?"不允许（测试状态）":"未检查",restrictedPreview);var note=JavaText(restrictedPreview?"此测试状态不能继续需要多人权限的加入流程；实际原因须以账号服务返回结果为准。":"尚无权限检测结果，不能判断是否允许加入多人游戏。",13);body.Children.Add(JavaPreviewPanel(note,12,true));
  var actions=new WrapPanel{Margin=new Thickness(0,22,0,0)};var settings=B("打开账号设置",()=>{});settings.IsEnabled=false;settings.ToolTip="官方账号设置链接尚未核实配置";actions.Children.Add(settings);var retry=B("重新检查权限",()=>{},true);retry.IsEnabled=false;retry.ToolTip="真实会话与多人权限查询尚未接入";actions.Children.Add(retry);actions.Children.Add(B("返回启动页",()=>Show("启动")));actions.Children.Add(B("返回账号页",()=>PopulateAccountStatus(body,expiredReturnPreview)));body.Children.Add(actions);var explanation=JavaText("本页不直接更改账号权限，不收集密码，不通过离线身份跳过权限校验。",12);explanation.Margin=new Thickness(0,20,0,0);body.Children.Add(explanation);
 }
}
