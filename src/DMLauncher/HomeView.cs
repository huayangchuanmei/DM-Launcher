using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Documents;
using System.Windows.Media;
namespace DMLauncher;
public partial class MainWindow
{
 void Home(){
 UpdateAccountHeader();
 if(offlineHomeMode){PopulateOfflineHome();return;}
 var selected=library?.Selected;var host=new Grid{Margin=new Thickness(24,0,24,0)};host.RowDefinitions.Add(new());host.RowDefinitions.Add(new(){Height=new GridLength(selected is null?194:207)});host.RowDefinitions.Add(new(){Height=new GridLength(80)});
 var hero=S();hero.Margin=new Thickness(12,38,0,0);var slogan=T("把远方，变成下一站。",40,true);slogan.FontFamily=new FontFamily("SimSun");slogan.Foreground=library?.Selected is null?new SolidColorBrush(Color.FromRgb(12,39,84)):Brushes.White;slogan.Margin=new Thickness(0,0,0,8);hero.Children.Add(slogan);var accent=new Grid{Width=230,Height=10,HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(0,0,0,10),IsHitTestVisible=false};accent.Children.Add(new System.Windows.Shapes.Path{Data=Geometry.Parse("M0,10 L7,0 L13,0 L6,10 Z M11,10 L18,0 L24,0 L17,10 Z"),Fill=new SolidColorBrush(Color.FromRgb(105,229,255))});accent.Children.Add(new Border{Height=1,Margin=new Thickness(29,0,0,0),VerticalAlignment=VerticalAlignment.Center,Background=new LinearGradientBrush(Color.FromArgb(210,189,245,255),Colors.Transparent,0)});hero.Children.Add(accent);
 var login=B("登录微软账号     →",()=>OpenAccountMode(false,true));login.HorizontalAlignment=HorizontalAlignment.Left;login.Width=228;login.Height=40;login.FontSize=16;login.FontWeight=FontWeights.SemiBold;login.Background=new SolidColorBrush(Color.FromArgb(230,221,242,255));var loginContent=new Grid{Width=192};loginContent.ColumnDefinitions.Add(new(){Width=new GridLength(22)});loginContent.ColumnDefinitions.Add(new());loginContent.ColumnDefinitions.Add(new(){Width=new GridLength(20)});loginContent.Children.Add(MicrosoftMark());var loginText=new TextBlock{Text=microsoftSession?.Username??"登录微软账号",FontSize=16,FontWeight=FontWeights.SemiBold,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(10,0,0,0)};Grid.SetColumn(loginText,1);loginContent.Children.Add(loginText);var arrow=Glyph("\uE72A",20);Grid.SetColumn(arrow,2);loginContent.Children.Add(arrow);login.Content=loginContent;System.Windows.Automation.AutomationProperties.SetName(login,"登录微软账号");hero.Children.Add(login);if(selected is null){var setup=B("添加游戏引导",ShowGameWelcome);setup.Height=28;setup.MinHeight=28;setup.Padding=new Thickness(10,3,10,3);setup.FontSize=12;setup.Background=new SolidColorBrush(Color.FromArgb(230,221,242,255));setup.HorizontalAlignment=HorizontalAlignment.Left;setup.Margin=new Thickness(0,8,0,0);setup.BorderBrush=new SolidColorBrush(Color.FromRgb(138,174,205));hero.Children.Add(setup);}host.Children.Add(hero);
 var accountRow=new StackPanel{Orientation=Orientation.Horizontal};hero.Children.Remove(login);accountRow.Children.Add(login);
 var offline=B("离线模式",()=>{try{OpenAccountMode(true,true);}catch(Exception ex){Status.Text=ex.Message;}});offline.Width=228;offline.Height=40;offline.FontSize=16;offline.FontWeight=FontWeights.SemiBold;offline.Background=login.Background;offline.Foreground=login.Foreground;offline.BorderBrush=login.BorderBrush;offline.Margin=new Thickness(12,0,0,0);
 var offlineContent=new Grid{Width=192};offlineContent.ColumnDefinitions.Add(new(){Width=new GridLength(22)});offlineContent.ColumnDefinitions.Add(new());offlineContent.ColumnDefinitions.Add(new(){Width=new GridLength(20)});offlineContent.Children.Add(Glyph("\uE77B",20));var offlineLabel=new TextBlock{Text="离线模式",FontSize=16,FontWeight=FontWeights.SemiBold,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(10,0,0,0)};Grid.SetColumn(offlineLabel,1);offlineContent.Children.Add(offlineLabel);var offlineArrow=Glyph("\uE72A",20);Grid.SetColumn(offlineArrow,2);offlineContent.Children.Add(offlineArrow);offline.Content=offlineContent;AutomationProperties.SetName(offline,"离线模式");accountRow.Children.Add(offline);hero.Children.Insert(2,accountRow);
 loginText.Text="正版模式";
 var selectedOffline=LauncherSettings.Active.UseOfflineAccount;
 void HighlightMode(Button button,bool active){button.Background=active?blue:new SolidColorBrush(Color.FromRgb(221,226,233));button.Foreground=active?Brushes.White:new SolidColorBrush(Color.FromRgb(112,122,137));button.BorderBrush=active?new SolidColorBrush(Color.FromRgb(92,222,255)):new SolidColorBrush(Color.FromRgb(173,183,196));button.BorderThickness=new Thickness(active?2:1);}
 HighlightMode(offline,selectedOffline);HighlightMode(login,!selectedOffline && microsoftSession is not null);
 var panels=new Grid();
 var panelWeights=selected is null?new[]{1d,1d,1d}:new[]{.96,1.1,.84};
 for(int i=0;i<5;i++)panels.ColumnDefinitions.Add(new(){Width=i%2==0?new GridLength(panelWeights[i/2],GridUnitType.Star):new GridLength(18)});
 var launch=S();if(selected is null){var manageHeading=Heading("我的游戏","\uE7FC");manageHeading.Margin=new Thickness(0);var manageEmpty=B("管理我的游戏",GameManager);manageEmpty.Style=(Style)FindResource("HomeInstancePicker");manageEmpty.Height=28;manageEmpty.MinHeight=28;manageEmpty.Margin=new Thickness(0,0,0,8);manageEmpty.Content=manageHeading;manageEmpty.ToolTip="管理游戏实例";System.Windows.Automation.AutomationProperties.SetName(manageEmpty,"管理我的游戏");launch.Children.Add(manageEmpty);}
 if(selected is null){var icon=CubeIcon(36);icon.HorizontalAlignment=HorizontalAlignment.Center;icon.Margin=new Thickness(0,6,0,8);launch.Children.Add(icon);var empty=T("还没有游戏实例",17);empty.TextAlignment=TextAlignment.Center;launch.Children.Add(empty);var buttons=new Grid();buttons.ColumnDefinitions.Add(new());buttons.ColumnDefinitions.Add(new());var install=B("安装游戏",ShowInstallWizard,true);install.Margin=new Thickness(0,0,10,0);install.FontSize=16;install.Height=38;buttons.Children.Add(install);var import=B("扫描已有游戏",()=>ShowLocalGameScan(null));import.Margin=new Thickness(0);import.FontSize=16;import.Height=38;Grid.SetColumn(import,1);buttons.Children.Add(import);launch.Children.Add(buttons);}
 else
 {
  var picker=B("选择游戏实例",()=>{});picker.Style=(Style)FindResource("HomeInstancePicker");picker.ToolTip=selected.Name;picker.Foreground=Brushes.White;
  System.Windows.Automation.AutomationProperties.SetName(picker,"选择游戏实例");
  var title=new Grid();title.ColumnDefinitions.Add(new(){Width=new GridLength(34)});title.ColumnDefinitions.Add(new());title.ColumnDefinitions.Add(new(){Width=new GridLength(20)});
  title.Children.Add(CubeIcon(27,Brushes.White));
  var name=new TextBlock{Text=selected.Name,FontSize=21,FontWeight=FontWeights.SemiBold,TextWrapping=TextWrapping.NoWrap,TextTrimming=TextTrimming.CharacterEllipsis,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(6,0,6,0)};Grid.SetColumn(name,1);title.Children.Add(name);
  var chevron=Glyph("\uE70D",15);Grid.SetColumn(chevron,2);title.Children.Add(chevron);picker.Content=title;picker.Click+=(_,_)=>OpenHomeInstanceMenu(picker);picker.PreviewKeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Down||e.Key==System.Windows.Input.Key.F4||(e.Key==System.Windows.Input.Key.System&&e.SystemKey==System.Windows.Input.Key.Down)){OpenHomeInstanceMenu(picker);e.Handled=true;}};launch.Children.Add(picker);
  var versionText=selected.Version+" · "+selected.Loader;
  var version=B(versionText,GameManager);version.Height=30;version.MinHeight=30;version.Padding=new Thickness(10,3,10,3);version.Margin=new Thickness(0,0,0,6);version.ToolTip=versionText;version.Foreground=Brushes.White;version.Background=new SolidColorBrush(Color.FromArgb(44,255,255,255));
  var versionContent=new Grid{Width=260};versionContent.ColumnDefinitions.Add(new(){Width=new GridLength(26)});versionContent.ColumnDefinitions.Add(new());versionContent.ColumnDefinitions.Add(new(){Width=new GridLength(16)});versionContent.Children.Add(Glyph("\uE81E",18));var versionLabel=new TextBlock{Text=versionText,FontSize=15,TextTrimming=TextTrimming.CharacterEllipsis,TextWrapping=TextWrapping.NoWrap,VerticalAlignment=VerticalAlignment.Center};Grid.SetColumn(versionLabel,1);versionContent.Children.Add(versionLabel);var details=Glyph("\uE70D",12);Grid.SetColumn(details,2);versionContent.Children.Add(details);version.Content=versionContent;System.Windows.Automation.AutomationProperties.SetName(version,"查看当前实例版本");launch.Children.Add(version);
  var directoryAvailable=System.IO.Directory.Exists(selected.GameDirectory);
  var directoryStatus=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,0,0,6)};var folder=FolderIcon(18,Brushes.White);folder.Margin=new Thickness(0,0,9,0);directoryStatus.Children.Add(folder);directoryStatus.Children.Add(new TextBlock{Text=directoryAvailable?"目录可访问 · 依赖待检查":"游戏目录不可用",FontSize=13,VerticalAlignment=VerticalAlignment.Center,Foreground=directoryAvailable?Brushes.White:new SolidColorBrush(Color.FromRgb(255,220,165))});launch.Children.Add(directoryStatus);
  var start=B("▶  启动本地游戏",()=>ShowLocalGameLaunch(selected),true);start.IsEnabled=directoryAvailable;start.Height=44;start.FontSize=19;start.FontWeight=FontWeights.SemiBold;start.Margin=new Thickness(0);ToolTipService.SetShowOnDisabled(start,true);start.ToolTip=directoryAvailable?"配置 Java 和玩家名称后启动单人游戏":"请先检查游戏目录是否存在";launch.Children.Add(start);
  var help=T("点击启动，配置 Java 与玩家名称。",12);help.Margin=new Thickness(0,7,0,0);help.TextAlignment=TextAlignment.Center;launch.Children.Add(help);
 }

 var join=S();
 join.Children.Add(Heading("和朋友一起","\uE716"));
 var joinFields=new Grid{Margin=selected is null?new Thickness(0,22,0,20):new Thickness(0,0,0,7)};
 joinFields.ColumnDefinitions.Add(new());
 joinFields.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
 var code=new TextBox{ToolTip="输入8位房间号",MaxLength=16384,FontSize=16};
 AutomationProperties.SetName(code,"房间号");
 const string roomHint="输入朋友分享的 8 位房间号。";
 const string roomHelp="请输入8位数字房间号，可包含空格。";
 var joinHint=T(roomHint,selected is null?14:12);
 joinHint.Margin=new Thickness(0);
 var normalHintBrush=selected is null?joinHint.Foreground:Brushes.White;
 joinHint.Foreground=normalHintBrush;
 AutomationProperties.SetHelpText(code,roomHelp);
 if(selected is not null)code.Background=new SolidColorBrush(Color.FromRgb(224,238,255));
 var placeholder=new TextBlock{Text="输入8位房间号",Foreground=new SolidColorBrush(Color.FromRgb(49,79,120)),Margin=new Thickness(12,10,0,0),IsHitTestVisible=false};
 joinFields.Children.Add(code);
 joinFields.Children.Add(placeholder);
 code.TextChanged+=(_,_)=>
 {
  placeholder.Visibility=string.IsNullOrEmpty(code.Text)?Visibility.Visible:Visibility.Collapsed;
  joinHint.Text=roomHint;
  joinHint.Foreground=normalHintBrush;
  if(Status.Text=="请输入8位数字房间号。")Status.Text="开发预览 · 已接入局域网房间";
  code.BorderBrush=new SolidColorBrush(Color.FromRgb(157,185,222));
  AutomationProperties.SetHelpText(code,roomHelp);
 };
 void SubmitRoom()
 {
  if(code.Text.Trim().StartsWith("DMJOIN1.",StringComparison.Ordinal)){ShowPeerRoom(code.Text.Trim());return;}
  var normalized=LanRoomDirectory.NormalizeCode(code.Text);
  if(normalized is null)
  {
   joinHint.Text="请输入8位数字房间号。";
   joinHint.Foreground=selected is null?new SolidColorBrush(Color.FromRgb(175,49,47)):new SolidColorBrush(Color.FromRgb(255,223,200));
   code.BorderBrush=new SolidColorBrush(Color.FromRgb(196,69,66));
   AutomationProperties.SetHelpText(code,joinHint.Text);
   Status.Text=joinHint.Text;
   code.Focus();
   return;
  }
  ShowLanRoomLookup(normalized);
 }
 code.KeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Enter){SubmitRoom();e.Handled=true;}};
 var find=B("查找房间",SubmitRoom,selected is not null);
 find.Margin=new Thickness(8,0,0,0);
 find.FontSize=16;
 find.FontWeight=FontWeights.SemiBold;
 find.Height=40;
 Grid.SetColumn(find,1);
 joinFields.Children.Add(find);
 join.Children.Add(joinFields);
 join.Children.Add(joinHint);

 var recent=S();
 var recentHeading=Heading("最近房间","\uE81C");
 if(selected is not null)
 {
  var icon=ClockIcon(22,Brushes.White);
  icon.Margin=new Thickness(0,0,12,0);
  recentHeading.Children.RemoveAt(0);
  recentHeading.Children.Insert(0,icon);
 }
 recent.Children.Add(recentHeading);
 var history=ReadRecentRooms(out var historyFailed);
 var recentLabel=T(historyFailed?"本机记录读取失败":history.FirstOrDefault()?.Name??"暂无最近房间",16);
 recentLabel.TextWrapping=TextWrapping.NoWrap;
 recentLabel.TextTrimming=TextTrimming.CharacterEllipsis;
 recentLabel.ToolTip=recentLabel.Text;
 var historyButton=B("查看记录",ShowLanRecentRooms);
 historyButton.Margin=new Thickness(0);
 if(selected is null)
 {
  var clock=ClockIcon(36);
  clock.HorizontalAlignment=HorizontalAlignment.Center;
  clock.Margin=new Thickness(0,6,0,8);
  recent.Children.Add(clock);
  recentLabel.TextAlignment=TextAlignment.Center;
  recentLabel.Margin=new Thickness(0,0,0,4);
  recent.Children.Add(recentLabel);
  historyButton.HorizontalAlignment=HorizontalAlignment.Center;
  recent.Children.Add(historyButton);
 }
 else
 {
  var recentDetails=new Grid();
  recentDetails.ColumnDefinitions.Add(new());
  recentDetails.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
  recentLabel.VerticalAlignment=VerticalAlignment.Center;
  recentLabel.Margin=new Thickness(0,0,8,0);
  recentDetails.Children.Add(recentLabel);
  historyButton.Foreground=Brushes.White;
  historyButton.Background=new SolidColorBrush(Color.FromArgb(44,255,255,255));
  historyButton.BorderBrush=new SolidColorBrush(Color.FromRgb(160,204,250));
  Grid.SetColumn(historyButton,1);
  recentDetails.Children.Add(historyButton);
  recent.Children.Add(recentDetails);
 }
 var stacks=new[]{launch,join,recent};
 var panelIds=new[]{"HomeLaunchPanel","HomeJoinPanel","HomeRecentPanel"};
 for(int i=0;i<3;i++)
 {
  var installed=selected is not null;
  var card=Glass(stacks[i],installed);
  if(installed)
  {
   card.Height=i switch{0=>207,1=>133,_=>118};
   card.VerticalAlignment=VerticalAlignment.Bottom;
   card.Margin=new Thickness(0);
   stacks[i].SetValue(TextElement.ForegroundProperty,Brushes.White);
  }
  AutomationProperties.SetAutomationId(card,panelIds[i]);
  Grid.SetColumn(card,i*2);
  panels.Children.Add(card);
 }
 Grid.SetRow(panels,1);host.Children.Add(panels);
 var shortcuts=new Grid{Margin=new Thickness(0,20,0,0)};shortcuts.Children.Add(new Border{BorderBrush=new SolidColorBrush(Color.FromArgb(150,255,255,255)),BorderThickness=new Thickness(0,1,0,0)});var links=new Grid{Width=710,HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Center};var names=new[]{"Mod","整合包","资源包","光影包","数据包"};var icons=new[]{"\uEA86","\uE7FC","\uEB9F","\uE706","\uE81E"};for(int i=0;i<names.Length;i++){links.ColumnDefinitions.Add(new(){Width=new GridLength(142)});var label=names[i];var button=FlatButton(label,icons[i],()=>Show("资源",label));button.Margin=new Thickness(16,0,0,0);if(selected is not null)SetHomeShortcutForeground(button);button.HorizontalAlignment=HorizontalAlignment.Left;foreach(var text in ((StackPanel)button.Content).Children.OfType<TextBlock>().Where(t=>t.FontFamily.Source!="Segoe MDL2 Assets"))text.FontSize=16;Grid.SetColumn(button,i);links.Children.Add(button);if(i<names.Length-1){var separator=new Border{Width=1,Height=20,Background=new SolidColorBrush(Color.FromArgb(100,54,106,175)),HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Center};Grid.SetColumn(separator,i);links.Children.Add(separator);}}shortcuts.Children.Add(links);var appearance=FlatButton("背景","\uEB9F",()=>Show("外观","背景图片"));if(selected is not null)SetHomeShortcutForeground(appearance);appearance.HorizontalAlignment=HorizontalAlignment.Right;appearance.VerticalAlignment=VerticalAlignment.Center;shortcuts.Children.Add(appearance);Grid.SetRow(shortcuts,2);host.Children.Add(shortcuts);Surface.Children.Add(host);
 }
 void SetHomeShortcutForeground(Button button)
 {
  button.Foreground=Brushes.White;
  foreach(var icon in ((StackPanel)button.Content).Children.OfType<System.Windows.Shapes.Path>())icon.Stroke=Brushes.White;
 }
 void OpenHomeInstanceMenu(Button picker){var menu=BuildHomeInstanceMenu(picker);picker.ContextMenu=menu;menu.IsOpen=true;}
 ContextMenu BuildHomeInstanceMenu(Button picker)
 {
  var menu=new ContextMenu{PlacementTarget=picker,Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom};
  foreach(var instance in library?.Items ?? Array.Empty<GameInstance>())
  {
   var name=new TextBlock{Text=instance.Name,MaxWidth=320,TextWrapping=TextWrapping.NoWrap,TextTrimming=TextTrimming.CharacterEllipsis};
   var choice=new MenuItem{Header=name,Icon=instance.Favorite?Glyph("\uE735",14):null,ToolTip=instance.Name+"\n"+instance.GameDirectory,IsCheckable=true,IsChecked=library?.Selected?.Id==instance.Id};
   System.Windows.Automation.AutomationProperties.SetName(choice,instance.Name);
   choice.Click+=(_,_)=>{try{library!.Select(instance.Id);Show("启动");Status.Text="已切换当前游戏实例。";}catch(Exception ex){Status.Text="实例切换失败："+ex.Message;}};
   menu.Items.Add(choice);
  }
  menu.Items.Add(new Separator());var manage=new MenuItem{Header="管理我的游戏"};manage.Click+=(_,_)=>GameManager();menu.Items.Add(manage);return menu;
 }
 FrameworkElement FolderIcon(double size,Brush? stroke=null)=>new System.Windows.Shapes.Path{Data=Geometry.Parse("M2,6 L11,6 L15,10 L30,10 L30,29 L2,29 Z"),Stroke=stroke??new SolidColorBrush(Color.FromRgb(40,78,128)),StrokeThickness=2,StrokeLineJoin=PenLineJoin.Round,Stretch=Stretch.Uniform,Width=size,Height=size,VerticalAlignment=VerticalAlignment.Center};
 FrameworkElement MicrosoftMark(){var mark=new Grid{Width=20,Height=20,VerticalAlignment=VerticalAlignment.Center};for(int i=0;i<2;i++){mark.RowDefinitions.Add(new());mark.ColumnDefinitions.Add(new());}var colors=new[]{"#F25022","#7FBA00","#00A4EF","#FFB900"};for(int i=0;i<4;i++){var square=new Border{Background=(Brush)new BrushConverter().ConvertFromString(colors[i])!,Margin=new Thickness(0,0,1,1)};Grid.SetRow(square,i/2);Grid.SetColumn(square,i%2);mark.Children.Add(square);}return mark;}
 FrameworkElement ClockIcon(double size,Brush? stroke=null)=>new System.Windows.Shapes.Path{Data=Geometry.Parse("M16,1 A15,15 0 1 1 15.99,1 M16,7 L16,16 L23,20"),Stroke=stroke??new SolidColorBrush(Color.FromRgb(67,105,157)),StrokeThickness=2,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,Stretch=Stretch.Uniform,Width=size,Height=size,VerticalAlignment=VerticalAlignment.Center};
 FrameworkElement CubeIcon(double size,Brush? stroke=null)=>new System.Windows.Shapes.Path{Data=Geometry.Parse("M16,1 L30,9 L30,25 L16,33 L2,25 L2,9 Z M2,9 L16,17 L30,9 M16,17 L16,33"),Stroke=stroke??new SolidColorBrush(Color.FromRgb(57,104,163)),StrokeThickness=1.8,StrokeLineJoin=PenLineJoin.Round,Stretch=Stretch.Uniform,Width=size,Height=size,VerticalAlignment=VerticalAlignment.Center};
 TextBlock Glyph(string glyph,double size=20)=>new(){Text=glyph,FontFamily=new FontFamily("Segoe MDL2 Assets"),FontSize=size,VerticalAlignment=VerticalAlignment.Center};
 StackPanel Heading(string title,string glyph){var row=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,0,0,10)};FrameworkElement icon=glyph=="\uE7FC"?CubeIcon(24):glyph=="\uE81C"?ClockIcon(24):Glyph(glyph,24);icon.Margin=new Thickness(0,0,12,0);row.Children.Add(icon);var text=T(title,20,true);text.Margin=new Thickness(0);row.Children.Add(text);return row;}
 Button FlatButton(string title,string glyph,Action action){var content=new StackPanel{Orientation=Orientation.Horizontal};FrameworkElement icon=glyph=="\uE7FC"?CubeIcon(23):glyph=="\uE8B7"?FolderIcon(23):Glyph(glyph,23);icon.Margin=new Thickness(0,0,10,0);content.Children.Add(icon);content.Children.Add(new TextBlock{Text=title,FontSize=15,VerticalAlignment=VerticalAlignment.Center});var button=B(title,action);System.Windows.Automation.AutomationProperties.SetName(button,title);button.Content=content;button.Background=Brushes.Transparent;button.BorderBrush=Brushes.Transparent;button.Padding=new Thickness(4);return button;}
 Border Glass(UIElement child,bool dark=false)
 {
  const double radius = 16;
  const double bleed = 22;
  var backdropBrush = new VisualBrush(Scenery)
  {
   ViewboxUnits = BrushMappingMode.Absolute,
   Stretch = Stretch.Fill,
   AlignmentX = AlignmentX.Center,
   AlignmentY = AlignmentY.Center
  };
  var layers = new Grid { IsHitTestVisible = true };
  var backdrop = new Border
  {
   Background = backdropBrush,
   Margin = new Thickness(-bleed),
   IsHitTestVisible = false,
   Effect = LauncherSettings.Active.GlassEffect ? new System.Windows.Media.Effects.BlurEffect { Radius = 18, RenderingBias = System.Windows.Media.Effects.RenderingBias.Quality } : null
  };
  layers.Children.Add(backdrop);
  layers.Children.Add(new Border
  {
   IsHitTestVisible = false,
   Background = new LinearGradientBrush(new GradientStopCollection
   {
    new(dark?Color.FromArgb(SurfaceAlpha(180),34,76,130):Color.FromArgb(SurfaceAlpha(205),214,235,255), 0),
    new(dark?Color.FromArgb(SurfaceAlpha(190),27,66,117):Color.FromArgb(SurfaceAlpha(178),179,215,252), .48),
    new(dark?Color.FromArgb(SurfaceAlpha(150),39,96,160):Color.FromArgb(SurfaceAlpha(222),218,238,255), 1)
   }, new Point(0, 0), new Point(1, 1))
  });
  layers.Children.Add(new Border
  {
   IsHitTestVisible = false,
   Height = 52,
   VerticalAlignment = VerticalAlignment.Top,
   Background = new LinearGradientBrush(Color.FromArgb(55, 255, 255, 255), Colors.Transparent, 90)
  });
  layers.Children.Add(new Border { Padding = new Thickness(20, 16, 20, 14), Child = child });
  var card = new Border
  {
   Child = layers,
   CornerRadius = new CornerRadius(radius),
   BorderThickness = new Thickness(1),
   BorderBrush = new SolidColorBrush(Color.FromArgb(235, 242, 253, 255)),
   Effect = new System.Windows.Media.Effects.DropShadowEffect
   { Color = Color.FromRgb(45, 105, 174), BlurRadius = 18, ShadowDepth = 5, Opacity = .13 }
  };
  void UpdateBackdrop()
  {
   if (layers.ActualWidth <= 0 || layers.ActualHeight <= 0) return;
   layers.Clip = new RectangleGeometry(new Rect(0, 0, layers.ActualWidth, layers.ActualHeight), radius - 1, radius - 1);
   var origin = layers.TranslatePoint(new Point(0, 0), Scenery);
   // Sample only the scenery, so the backdrop cannot recursively include its own text or tint.
   backdropBrush.Viewbox = new Rect(origin.X - bleed, origin.Y - bleed,
    layers.ActualWidth + bleed * 2, layers.ActualHeight + bleed * 2);
  }
  layers.SizeChanged += (_, _) => UpdateBackdrop();
  card.Loaded += (_, _) => UpdateBackdrop();
  return card;
 }
 void TitleBar_MouseLeftButtonDown(object sender,System.Windows.Input.MouseButtonEventArgs e){if(e.ChangedButton!=System.Windows.Input.MouseButton.Left)return;if(e.ClickCount==2)WindowState=WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized;else DragMove();}
 void Downloads_Click(object sender,RoutedEventArgs e)=>Show("下载");
 void Settings_Click(object sender,RoutedEventArgs e)=>Show("外观");
 void Minimize_Click(object sender,RoutedEventArgs e)=>WindowState=WindowState.Minimized;
 void Maximize_Click(object sender,RoutedEventArgs e)=>WindowState=WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized;
 void Close_Click(object sender,RoutedEventArgs e)=>Close();
}



