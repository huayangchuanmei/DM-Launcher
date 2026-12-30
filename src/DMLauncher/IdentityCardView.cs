using System.Windows;
using System.IO;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using System.Windows.Media;
namespace DMLauncher;
public partial class MainWindow
{
 string OutfitFolder(GameInstance game,string player,bool offline){
  var key=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(InstancePaths.Game(game)+"|"+offline+"|"+player)));
  return Path.Combine(data,"wardrobe","profiles",key);
 }
 internal string RoleFolder(string player,bool offline){
  var key=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(player.ToUpperInvariant())));
  return Path.Combine(data,"wardrobe","characters",offline?"offline":"msa",key);
 }
 internal void Wear(string player,bool offline,string source,string title,bool cape){
  var image=OutfitView.Read(source);
  var folder=RoleFolder(player,offline);
  Directory.CreateDirectory(folder);
  var dest=Path.Combine(folder,cape?"cape.png":"skin.png");
  var temp=Path.Combine(folder,Guid.NewGuid().ToString("N")+".tmp");
  try{
   var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(image));
   using(var output=File.Create(temp))encoder.Save(output);
   File.Move(temp,dest,true);
   if(!cape)File.WriteAllText(dest+".name",title);
  }finally{if(File.Exists(temp))File.Delete(temp);}
  if(CurrentIdentity==player&&LauncherSettings.Active.UseOfflineAccount==offline){
   nextPetAction=cape?"cape":"skin";
   UpdateAccountHeader();
  }
 }
 internal (BitmapSource Skin,BitmapSource? Cape,string Name) Appearance(string player,bool offline){
  var folder=RoleFolder(player,offline);
  var file=Path.Combine(folder,"skin.png");
  var cloak=Path.Combine(folder,"cape.png");
  BitmapSource? cape=null;
  try{if(File.Exists(cloak))cape=OutfitView.Read(cloak);}
  catch(Exception e)when(e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or FileFormatException){}
  try{
   if(File.Exists(file)){
    var skin=OutfitView.Read(file);
    return (skin,cape,File.Exists(file+".name")?File.ReadAllText(file+".name"):"本机皮肤");
   }
  }catch(Exception e)when(e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or FileFormatException){}
  var fallback=InstanceAppearance(player,offline);
  return (fallback.Skin,cape??fallback.Cape,fallback.Name);
 }
 (BitmapSource Skin,BitmapSource? Cape,string Name) InstanceAppearance(string player,bool offline){
  if(library?.Selected is {} game&&ValidOfflineName(player)){
   try{
    var folder=OutfitFolder(game,player,offline);
    var file=Path.Combine(folder,"local-skin.png");
    var cape=Path.Combine(folder,"local-cape.png");
    var name=file+".name";
    if(File.Exists(file))return (OutfitView.Read(file),File.Exists(cape)?OutfitView.Read(cape):null,File.Exists(name)?File.ReadAllText(name):"本地皮肤");
    var old=Path.Combine(InstancePaths.Game(game),"CustomSkinLoader","LocalSkin","skins",player+".png");
    if(File.Exists(old))return (OutfitView.Read(old),null,"本地皮肤");
   }catch(Exception){ /* Optional preview may be unavailable. */ }
  }
  if(!offline&&ValidOfflineName(player)){
   var cached=Path.Combine(data,"wardrobe","msa-"+player+".png");
   try{if(File.Exists(cached))return (OutfitView.Read(cached),null,"正版皮肤");}
   catch(Exception ex)when(ex is IOException or ArgumentException or NotSupportedException){}
  }
  return (OutfitView.Read(Path.Combine(OutfitView.Assets,"dami.png")),null,"尚未配置本机皮肤");
 }
 static Grid Face(BitmapSource skin,int size){
  var face=new Grid{Width=size,Height=size,Margin=new Thickness(0,0,10,0)};
  foreach(int x in new[]{8,40}){
   var layer=new Image{Source=new CroppedBitmap(skin,new Int32Rect(x,8,8,8)),Stretch=Stretch.Fill};
   RenderOptions.SetBitmapScalingMode(layer,BitmapScalingMode.NearestNeighbor);face.Children.Add(layer);
  }
  return face;
 }
 void PopulateIdentityCard(StackPanel body,bool offline)
 {
  var player=offline?LauncherSettings.Active.PlayerName:microsoftSession!.Username??"玩家";
  var look=Appearance(player,offline);
  var layout=new Grid{MaxWidth=930,Margin=new Thickness(0,22,0,0)};
  layout.ColumnDefinitions.Add(new(){Width=new GridLength(2,GridUnitType.Star)});layout.ColumnDefinitions.Add(new(){Width=new GridLength(3,GridUnitType.Star)});
  var stage=S();stage.Children.Add(new OutfitView(look.Skin,look.Cape,true){Height=290});
  var hint=T("↔  拖动旋转",13);hint.TextAlignment=TextAlignment.Center;stage.Children.Add(hint);
  layout.Children.Add(new Border{Child=stage,CornerRadius=new CornerRadius(14),Padding=new Thickness(12),Background=new LinearGradientBrush(Color.FromRgb(218,242,231),Color.FromRgb(213,229,249),45)});
  var card=S();Grid.SetColumn(card,1);layout.Children.Add(card);card.Margin=new Thickness(26,8,0,0);
  var row=new DockPanel();row.Children.Add(Face(look.Skin,52));var info=S();
  var label=T(player,20,true);info.Children.Add(label);info.Children.Add(T(offline?"离线角色":"● 正版已登录",13));row.Children.Add(info);card.Children.Add(row);
  card.Children.Add(new Separator{Margin=new Thickness(0,16,0,14)});
  card.Children.Add(T(library?.Selected?.Name??"尚未选择游戏",13));
  var title=T(look.Name,18,true);title.TextTrimming=TextTrimming.CharacterEllipsis;title.TextWrapping=TextWrapping.NoWrap;card.Children.Add(title);
  card.Children.Add(T(look.Name=="尚未配置本机皮肤"?"当前为示例外观":"本机外观 · 仅自己可见",13));
  var links=new WrapPanel{Margin=new Thickness(0,12,0,6)};
  links.Children.Add(B("更换皮肤",()=>Show("外观","本地导入"),true));links.Children.Add(B("我的衣柜",()=>Show("外观","我的衣柜")));card.Children.Add(links);
  var actions=new WrapPanel();
  void Icon(string glyph,string tooltip,params (string Label,Action Action)[] entries)
  {
   var button=B(tooltip,()=>{});button.FontSize=13;button.Padding=new Thickness(8,4,8,4);button.Margin=new Thickness(0,3,6,3);
   System.Windows.Automation.AutomationProperties.SetName(button,tooltip);
   var menu=new ContextMenu();foreach(var entry in entries){var item=new MenuItem{Header=entry.Label};item.Click+=(_,_)=>entry.Action();menu.Items.Add(item);}
   button.ContextMenu=menu;button.Click+=(_,_)=>{menu.PlacementTarget=button;menu.IsOpen=true;};actions.Children.Add(button);
  }
  void EditName()
  {
   var content=S();content.Children.Add(T("修改离线名字",22,true));var input=new TextBox{Text=LauncherSettings.Active.PlayerName,MaxLength=16,MinWidth=260};content.Children.Add(input);var feedback=T("3–16 位英文字母、数字或下划线",12);content.Children.Add(feedback);
   content.Children.Add(B("保存名字",()=>{if(!ValidOfflineName(input.Text)){feedback.Text="名字无效，已保留原名字。";return;}try{LauncherSettings.Save(data,LauncherSettings.Active with{PlayerName=input.Text});UpdateAccountHeader();PopulateMicrosoftAccount(body);feedback.Text="已保存";}catch(Exception ex){feedback.Text=ex.Message;}}));Dialog("修改名字",content);
  }
  if(offline)Icon("\uE70F","修改信息",("修改名字",EditName));
  else Icon("\uE70F","修改信息",("聊天和好友权限（Xbox）",()=>OpenResourceAddress(new System.Uri("https://account.xbox.com/settings"))),("修改正版皮肤（官网）",()=>OpenResourceAddress(new System.Uri("https://www.minecraft.net/msaprofile/mygames/editskin"))),("修改玩家名",()=>OpenResourceAddress(new System.Uri("https://www.minecraft.net/msaprofile"))),("修改密码",()=>OpenResourceAddress(new System.Uri("https://account.microsoft.com/security"))));
  if(!offline)Icon("\uE8AB","切换账号",("正版模式",()=>OpenAccountMode(false,true)),("离线模式",()=>OpenAccountMode(true,true)),("切换微软账号",()=>{accountPanelOffline=false;ShowWorkspace("设置","账号",p=>PopulateMicrosoftAccount(p,true));}));
  card.Children.Add(actions);
  var feedbackText=T("",12);card.Children.Add(feedbackText);
  var logout=B("退出登录",()=>{try{if(offline)LauncherSettings.Save(data,LauncherSettings.Active with{UseOfflineAccount=false});else{Accounts.Logout();microsoftSession=null;}accountPanelOffline=offline;UpdateAccountHeader();PopulateMicrosoftAccount(body);}catch(System.Exception ex){feedbackText.Text="退出失败："+ex.Message;}});logout.FontSize=13;logout.Margin=new Thickness(0,3,0,3);logout.Padding=new Thickness(8,4,8,4);actions.Children.Add(logout);
  body.Children.Add(new Border{CornerRadius=new CornerRadius(16),Padding=new Thickness(18),Background=new SolidColorBrush(Color.FromArgb(120,255,255,255)),Child=layout});
 }
}


