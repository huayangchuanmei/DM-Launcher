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
 var selected=library?.Selected;var host=new Grid{Margin=new Thickness(24,0,24,0)};host.RowDefinitions.Add(new());host.RowDefinitions.Add(new(){Height=new GridLength(selected is null?194:180)});host.RowDefinitions.Add(new(){Height=new GridLength(18)});
 var hero=S();hero.Margin=new Thickness(0,38,0,0);var slogan=T("因为爱，所以热爱！",40,true);slogan.FontFamily=new FontFamily("SimSun");slogan.Foreground=library?.Selected is null?new SolidColorBrush(Color.FromRgb(12,39,84)):Brushes.White;slogan.Margin=new Thickness(0,0,0,8);hero.Children.Add(slogan);slogan.FontSize=36;slogan.Margin=new Thickness(0,0,0,18);
 var login=B("登录微软账号     →",()=>OpenAccountMode(false,true));AutomationProperties.SetName(login,"登录微软账号");
 if(selected is null){var setup=B("添加游戏引导",ShowGameWelcome);setup.Height=28;setup.MinHeight=28;setup.Padding=new Thickness(10,3,10,3);setup.FontSize=12;setup.Background=new SolidColorBrush(Color.FromArgb(230,221,242,255));setup.HorizontalAlignment=HorizontalAlignment.Left;setup.Margin=new Thickness(0,8,0,0);setup.BorderBrush=new SolidColorBrush(Color.FromRgb(138,174,205));hero.Children.Add(setup);}host.Children.Add(hero);
 var accountRow=new StackPanel{Orientation=Orientation.Horizontal};accountRow.Children.Add(login);
 var offline=B("离线模式",()=>{try{OpenAccountMode(true,true);}catch(Exception ex){Status.Text=ex.Message;}});AutomationProperties.SetName(offline,"离线模式");
 accountRow.Children.Add(offline);hero.Children.Insert(1,accountRow);
 var selectedOffline=LauncherSettings.Active.UseOfflineAccount;
 var panels=new Grid();
 panels.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});
 panels.ColumnDefinitions.Add(new(){Width=new GridLength(18)});
 panels.ColumnDefinitions.Add(new(){Width=new GridLength(1.12,GridUnitType.Star)});
 var launch=S();if(selected is null){var manageHeading=Heading("我的游戏","\uE7FC");manageHeading.Margin=new Thickness(0);var manageEmpty=B("管理我的游戏",GameManager);manageEmpty.Style=(Style)FindResource("HomeInstancePicker");manageEmpty.Height=28;manageEmpty.MinHeight=28;manageEmpty.Margin=new Thickness(0,0,0,8);manageEmpty.Content=manageHeading;manageEmpty.ToolTip="管理游戏实例";System.Windows.Automation.AutomationProperties.SetName(manageEmpty,"管理我的游戏");launch.Children.Add(manageEmpty);}
 if(selected is null){var icon=CubeIcon(36);icon.HorizontalAlignment=HorizontalAlignment.Center;icon.Margin=new Thickness(0,6,0,8);launch.Children.Add(icon);var empty=T("Fabric 1.21.0 · 光影",17);empty.TextAlignment=TextAlignment.Center;launch.Children.Add(empty);var buttons=new Grid();buttons.ColumnDefinitions.Add(new());buttons.ColumnDefinitions.Add(new());var install=B("启动游戏",StartPreset,true);install.Margin=new Thickness(0,0,10,0);install.FontSize=16;install.Height=38;buttons.Children.Add(install);var import=B("其他版本",ShowInstallWizard);import.Margin=new Thickness(0);import.FontSize=16;import.Height=38;Grid.SetColumn(import,1);buttons.Children.Add(import);launch.Children.Add(buttons);}
 else
 {
  var picker=B("选择游戏实例",()=>{});picker.Style=(Style)FindResource("HomeInstancePicker");picker.ToolTip=selected.Name;picker.Foreground=Brushes.White;picker.Height=40;picker.MinHeight=40;picker.Margin=new Thickness(0,0,0,6);
  System.Windows.Automation.AutomationProperties.SetName(picker,"选择游戏实例");
  var title=new Grid();title.ColumnDefinitions.Add(new(){Width=new GridLength(30)});title.ColumnDefinitions.Add(new());title.ColumnDefinitions.Add(new(){Width=new GridLength(96)});
  title.Children.Add(CubeIcon(24,Brushes.White));
  var name=new TextBlock{Text=selected.Name,FontSize=21,FontWeight=FontWeights.SemiBold,TextWrapping=TextWrapping.NoWrap,TextTrimming=TextTrimming.CharacterEllipsis,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(6,0,6,0)};Grid.SetColumn(name,1);title.Children.Add(name);
  var switchContent=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};switchContent.Children.Add(Glyph("\uE70D",14));switchContent.Children.Add(new TextBlock{Text="版本选择",FontSize=14,FontWeight=FontWeights.SemiBold,Foreground=Brushes.White,Margin=new Thickness(6,0,0,0),VerticalAlignment=VerticalAlignment.Center});var switchBadge=new Border{Width=96,Height=32,CornerRadius=new CornerRadius(8),Background=new SolidColorBrush(Color.FromArgb(55,255,255,255)),BorderBrush=new SolidColorBrush(Color.FromArgb(120,255,255,255)),BorderThickness=new Thickness(1),Child=switchContent};Grid.SetColumn(switchBadge,2);title.Children.Add(switchBadge);picker.Content=title;picker.Click+=(_,_)=>OpenHomeInstanceMenu(picker);picker.PreviewKeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Down||e.Key==System.Windows.Input.Key.F4||(e.Key==System.Windows.Input.Key.System&&e.SystemKey==System.Windows.Input.Key.Down)){OpenHomeInstanceMenu(picker);e.Handled=true;}};launch.Children.Add(picker);
  var prefix=selected.Version+"-";
  var autoName=selected.Name.StartsWith(prefix+selected.Loader,StringComparison.OrdinalIgnoreCase)&&!string.IsNullOrWhiteSpace(selected.Loader);
  if(autoName)name.Text=selected.Version;
  var versionText=autoName?selected.Name[prefix.Length..]:selected.Version+" · "+selected.Loader;
  var versionRow=new Grid{Margin=new Thickness(1,2,1,8),Height=32};versionRow.ColumnDefinitions.Add(new());versionRow.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
  var versionLabel=new TextBlock{Text=versionText,FontSize=13,Foreground=Brushes.White,Opacity=.85,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis,Margin=new Thickness(4,0,10,0),ToolTip=versionText};
  versionLabel.FontSize=14;versionRow.Children.Add(versionLabel);
  var version=B("版本设置",GameManager);version.Width=96;version.Height=32;version.MinHeight=32;version.Padding=new Thickness(9,2,9,2);version.Margin=new Thickness(0);version.Foreground=Brushes.White;version.Background=new SolidColorBrush(Color.FromArgb(55,255,255,255));version.BorderBrush=new SolidColorBrush(Color.FromArgb(120,255,255,255));version.ToolTip="管理当前版本、Mod、世界和启动设置";
  var settingsContent=new StackPanel{Orientation=Orientation.Horizontal};settingsContent.Children.Add(Glyph("\uE713",14));settingsContent.Children.Add(new TextBlock{Text="版本设置",FontSize=14,FontWeight=FontWeights.SemiBold,Margin=new Thickness(6,0,0,0),VerticalAlignment=VerticalAlignment.Center});version.Content=settingsContent;System.Windows.Automation.AutomationProperties.SetName(version,"版本设置");Grid.SetColumn(version,1);versionRow.Children.Add(version);launch.Children.Add(versionRow);
  var directoryAvailable=System.IO.Directory.Exists(selected.GameDirectory);
  var start=B("▶  启动本地游戏",()=>ShowLocalGameLaunch(selected),true);start.Background=HomeActionBackground();start.IsEnabled=directoryAvailable;start.Height=44;start.FontSize=19;start.FontWeight=FontWeights.SemiBold;start.Margin=new Thickness(0);ToolTipService.SetShowOnDisabled(start,true);start.ToolTip=directoryAvailable?"配置 Java 和玩家名称后启动单人游戏":"请先检查游戏目录是否存在";launch.Children.Add(start);
 }

 var join=S();
 var joinHeading=Heading("和朋友一起","\uE716");joinHeading.Margin=new Thickness(0,6,0,10);join.Children.Add(joinHeading);
 var joinFields=new Grid{Margin=selected is null?new Thickness(0,22,0,20):new Thickness(0,20,0,0)};
 joinFields.ColumnDefinitions.Add(new());
 joinFields.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
 var code=new TextBox{ToolTip="粘贴联机码",MaxLength=16384,FontSize=16};
 AutomationProperties.SetName(code,"联机码");
 const string roomHint="粘贴朋友的联机码，自动匹配版本和模组。";
 const string roomHelp="请输入朋友分享的联机码。";
 var joinHint=T(roomHint,selected is null?14:12);
 joinHint.Margin=new Thickness(0);
 var normalHintBrush=CurrentTheme is not null?PresetForeground:selected is null?joinHint.Foreground:Brushes.White;
 joinHint.Foreground=normalHintBrush;
 AutomationProperties.SetHelpText(code,roomHelp);
 if(selected is not null)code.Background=new SolidColorBrush(Color.FromRgb(224,238,255));
 var placeholder=new TextBlock{Text="粘贴联机码",Foreground=new SolidColorBrush(Color.FromRgb(49,79,120)),Margin=new Thickness(12,10,0,0),IsHitTestVisible=false};
 joinFields.Children.Add(code);
 joinFields.Children.Add(placeholder);
 code.TextChanged+=(_,_)=>
 {
  placeholder.Visibility=string.IsNullOrEmpty(code.Text)?Visibility.Visible:Visibility.Collapsed;
  joinHint.Text=roomHint;
  joinHint.Foreground=normalHintBrush;
  if(Status.Text=="请检查联机码是否完整。")Status.Text="等待加入房间";
  code.BorderBrush=new SolidColorBrush(Color.FromRgb(157,185,222));
  AutomationProperties.SetHelpText(code,roomHelp);
 };
 void SubmitRoom()
 {
  if(IsTerraCode(code.Text)){ShowTerra(code.Text);return;}
  if(code.Text.Trim().StartsWith("DMJOIN1.",StringComparison.Ordinal)||code.Text.Trim().StartsWith("dmjoin://",StringComparison.OrdinalIgnoreCase)){ShowPeerJoin(code.Text.Trim());return;}
  var normalized=LanRoomDirectory.NormalizeCode(code.Text);
  if(normalized is null)
  {
   joinHint.Text="请检查联机码是否完整。";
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
 var find=B("加入并启动",SubmitRoom,selected is not null);
 if(selected is not null)find.Background=HomeActionBackground();
 find.Margin=new Thickness(8,0,0,0);
 find.FontSize=16;
 find.FontWeight=FontWeights.SemiBold;
 find.Height=44;code.Height=44;code.VerticalContentAlignment=VerticalAlignment.Center;
 Grid.SetColumn(find,1);
 joinFields.Children.Add(find);
 join.Children.Add(joinFields);
 join.Children.Add(joinHint);
 if(selected is not null){joinHint.Margin=new Thickness(0,8,0,0);join.Children.Remove(joinHint);joinHint.Visibility=Visibility.Visible;joinHint.Margin=new Thickness(0,4,0,0);joinHint.FontSize=13;join.Children.Insert(1,joinHint);}

 var stacks=new[]{launch,join};
 var panelIds=new[]{"HomeLaunchPanel","HomeJoinPanel"};
 for(int i=0;i<stacks.Length;i++)
 {
  var installed=selected is not null;
  var card=Glass(stacks[i],installed);
  if(CurrentTheme is not null)ApplyPresetHome(stacks[i]);
  if(installed)
  {
   card.Height=176;
   card.VerticalAlignment=VerticalAlignment.Bottom;
   card.Margin=new Thickness(0);
   stacks[i].SetValue(TextElement.ForegroundProperty,CurrentTheme is not null?PresetForeground:Brushes.White);
  }
  card.VerticalAlignment=VerticalAlignment.Bottom;
  AutomationProperties.SetAutomationId(card,panelIds[i]);
  Grid.SetColumn(card,i*2);
  panels.Children.Add(card);
 }
 if(CurrentTheme is not null){
  ApplyPresetHome(hero);
  var selectionFrame=LogicalDescendants(launch).OfType<Border>().FirstOrDefault(x=>x.Child is StackPanel row&&row.Children.OfType<TextBlock>().Any(t=>t.Text=="版本选择"));
  if(selectionFrame is not null){selectionFrame.BorderBrush=ThemeBrush(CurrentTheme.Foreground,.3);selectionFrame.Background=ThemeBrush("#FFFFFF",CurrentTheme.Dark?.08:.55);}
slogan.Foreground=PresetForeground;
  foreach(var button in LogicalDescendants(launch).OfType<Button>())if(button.Content is string label&&(label.Contains("启动")||label.Contains("安装")))SetPresetPrimary(button);
  find.Background=new SolidColorBrush(ThemeSurface(255,.86));
  find.Foreground=new SolidColorBrush(ThemeSurface(255,0,.52));
  find.BorderBrush=new SolidColorBrush(ThemeSurface(255,.55));

 }
 bool aligned=false;
 if(selected is not null)panels.LayoutUpdated+=(_,_)=>{
  if(aligned||panels.ActualWidth<=0)return;aligned=true;
  var launchButton=LogicalDescendants(launch).OfType<Button>().FirstOrDefault(b=>b.Content is string label&&label.Contains("启动本地游戏"));
  if(launchButton is not null){var offset=launchButton.TranslatePoint(new Point(),panels).Y-joinFields.TranslatePoint(new Point(),panels).Y;joinFields.Margin=new Thickness(0,Math.Max(0,joinFields.Margin.Top+offset),0,0);}
 };
 Grid.SetRow(panels,1);host.Children.Add(panels);
 foreach(var mode in new[]{login,offline}){
  mode.Width=112;mode.Height=36;mode.Padding=new Thickness(8,0,8,0);mode.Margin=new Thickness(0);
  mode.HorizontalContentAlignment=HorizontalAlignment.Center;
  bool active=mode==offline?selectedOffline:!selectedOffline&&microsoftSession!=null;
  mode.Content=mode==offline?"离线":microsoftSession==null?"正版登录":"正版";
  if(active)mode.Content="✓  "+mode.Content;
  mode.FontSize=15;mode.FontWeight=FontWeights.SemiBold;
  mode.Foreground=active?Brushes.White:new SolidColorBrush(Color.FromRgb(31,57,65));
  mode.Background=active?new SolidColorBrush(ThemeSurface(255,0,.22)):new SolidColorBrush(Color.FromArgb(222,255,255,255));
  mode.BorderBrush=Brushes.Transparent;
 }
 offline.Margin=new Thickness(4,0,0,0);
 var shortcuts=new Grid{MinHeight=52};
 var appearance=FlatButton("主题切换","\uE790",()=>Show("外观","主题与颜色"));
 AutomationProperties.SetAutomationId(appearance,"HomeThemeSwitch");
 appearance.ToolTip="主题与颜色、背景图片";
 var repair=FlatButton("一键检测并修复","\uE90F",ShowOneClickRepair);
 AutomationProperties.SetAutomationId(repair,"HomeRepairAction");
 repair.ToolTip="检查 Java、游戏文件与 Mod 依赖";
 AddHomeCloseGame(shortcuts,appearance,false);
 var actions=(StackPanel)appearance.Parent;
 actions.Children.Insert(actions.Children.Count-1,repair);
 actions.Children.Insert(actions.Children.Count-1,new Border{Width=1,Height=16,Margin=new Thickness(5,0,5,0),Background=new SolidColorBrush(Color.FromRgb(189,209,207))});
 foreach(var action in actions.Children.OfType<Button>()){
  action.Foreground=new SolidColorBrush(Color.FromRgb(37,75,72));
  action.Margin=new Thickness(0);action.Padding=new Thickness(9,5,9,5);
  if(action.Content is StackPanel icons)foreach(var part in icons.Children.OfType<TextBlock>())part.FontSize=part.FontFamily.Source.Contains("MDL2")?18:15;
 }
 if(appearance.Content is StackPanel themeParts){
  themeParts.Children.RemoveAt(0);
  themeParts.Children.Insert(0,new System.Windows.Shapes.Ellipse{
   Width=18,Height=18,Margin=new Thickness(0,0,8,0),Stroke=new SolidColorBrush(Color.FromArgb(55,20,51,47)),
   Fill=new LinearGradientBrush(new GradientStopCollection{
    new GradientStop(Color.FromRgb(126,201,246),0.39),new GradientStop(Color.FromRgb(250,187,186),0.4),
    new GradientStop(Color.FromRgb(250,187,186),0.65),new GradientStop(Color.FromRgb(103,174,130),0.66)},50)});
 }
 FooterActions.Content=shortcuts;
 host.Unloaded+=(_,_)=>{if(ReferenceEquals(FooterActions.Content,shortcuts))FooterActions.Content=null;};
 AttachCompanion(host,0);Surface.Children.Add(host);Reveal(host);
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
  menu.MaxHeight=Math.Min(410,SystemParameters.WorkArea.Height*.65);
  menu.MaxWidth=Math.Min(480,SystemParameters.WorkArea.Width*.9);
  var scroll=new FrameworkElementFactory(typeof(ScrollViewer));
  scroll.SetValue(ScrollViewer.VerticalScrollBarVisibilityProperty,ScrollBarVisibility.Auto);
  scroll.SetValue(ScrollViewer.HorizontalScrollBarVisibilityProperty,ScrollBarVisibility.Disabled);
  scroll.SetValue(ScrollViewer.CanContentScrollProperty,false);
  scroll.SetValue(Control.BackgroundProperty,SystemColors.MenuBrush);
  scroll.AppendChild(new FrameworkElementFactory(typeof(ItemsPresenter)));
  menu.Template=new ControlTemplate(typeof(ContextMenu)){VisualTree=scroll};
  menu.Opened+=(_,_)=>{
   var selected=menu.Items.OfType<MenuItem>().FirstOrDefault(x=>x.IsChecked);
   selected?.Dispatcher.BeginInvoke(new Action(()=>selected.BringIntoView()),System.Windows.Threading.DispatcherPriority.Loaded);
  };
  foreach(var instance in library?.Items ?? Array.Empty<GameInstance>())
  {
   var name=new TextBlock{Text=instance.Name,MaxWidth=320,TextWrapping=TextWrapping.NoWrap,TextTrimming=TextTrimming.CharacterEllipsis};
   var choice=new MenuItem{Header=name,Icon=instance.Favorite?Glyph("\uE735",14):null,ToolTip=instance.Name+"\n"+instance.GameDirectory,IsCheckable=true,IsChecked=library?.Selected?.Id==instance.Id};
   System.Windows.Automation.AutomationProperties.SetName(choice,instance.Name);
   choice.Click+=(_,_)=>{try{library!.Select(instance.Id);Show("启动");Status.Text="已切换当前游戏实例。";}catch(Exception ex){Status.Text="实例切换失败："+ex.Message;}};
   menu.Items.Add(choice);
  }
  menu.Items.Add(new Separator());var manage=new MenuItem{Header="管理我的游戏"};manage.Click+=(_,_)=>GameManager();menu.Items.Add(manage);
  if(library?.Selected is {} current){
   var remove=new MenuItem{Header="移除当前实例（保留文件）"};
   remove.Click+=(_,_)=>{
    if(MessageBox.Show(this,"从列表移除「"+current.Name+"」？游戏文件、模组和存档都会保留。","移除实例",MessageBoxButton.OKCancel)!=MessageBoxResult.OK)return;
    try{library.Remove(current.Id);Show("启动");}catch(Exception ex){Status.Text=ex.Message;}
   };
   menu.Items.Add(remove);
  }
  return menu;
 }
 FrameworkElement FolderIcon(double size,Brush? stroke=null)=>new System.Windows.Shapes.Path{Data=Geometry.Parse("M2,6 L11,6 L15,10 L30,10 L30,29 L2,29 Z"),Stroke=stroke??new SolidColorBrush(Color.FromRgb(40,78,128)),StrokeThickness=2,StrokeLineJoin=PenLineJoin.Round,Stretch=Stretch.Uniform,Width=size,Height=size,VerticalAlignment=VerticalAlignment.Center};
 Brush HomeActionBackground(){var brush=blue.CloneCurrentValue();brush.Opacity=LauncherSettings.Active.HomeButtonOpacity;return brush;}
 FrameworkElement AuthenticatedAccountMark(){var mark=Glyph("\uE73E",20);mark.VerticalAlignment=VerticalAlignment.Center;mark.IsHitTestVisible=false;return mark;}
 FrameworkElement ClockIcon(double size,Brush? stroke=null)=>new System.Windows.Shapes.Path{Data=Geometry.Parse("M16,1 A15,15 0 1 1 15.99,1 M16,7 L16,16 L23,20"),Stroke=stroke??new SolidColorBrush(Color.FromRgb(67,105,157)),StrokeThickness=2,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,Stretch=Stretch.Uniform,Width=size,Height=size,VerticalAlignment=VerticalAlignment.Center};
 FrameworkElement CubeIcon(double size,Brush? stroke=null)=>new System.Windows.Shapes.Path{Data=Geometry.Parse("M16,1 L30,9 L30,25 L16,33 L2,25 L2,9 Z M2,9 L16,17 L30,9 M16,17 L16,33"),Stroke=stroke??new SolidColorBrush(Color.FromRgb(57,104,163)),StrokeThickness=1.8,StrokeLineJoin=PenLineJoin.Round,Stretch=Stretch.Uniform,Width=size,Height=size,VerticalAlignment=VerticalAlignment.Center};
 TextBlock Glyph(string glyph,double size=20)=>new(){Text=glyph,FontFamily=new FontFamily("Segoe MDL2 Assets"),FontSize=size,VerticalAlignment=VerticalAlignment.Center};
 StackPanel Heading(string title,string glyph){var row=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,0,0,10)};FrameworkElement icon=glyph=="\uE7FC"?CubeIcon(24):glyph=="\uE81C"?ClockIcon(24):Glyph(glyph,24);icon.Margin=new Thickness(0,0,12,0);row.Children.Add(icon);var text=T(title,20,true);text.Margin=new Thickness(0);row.Children.Add(text);return row;}
 Button FlatButton(string title,string glyph,Action action){var content=new StackPanel{Orientation=Orientation.Horizontal};FrameworkElement icon=glyph=="\uE7FC"?CubeIcon(23):glyph=="\uE8B7"?FolderIcon(23):Glyph(glyph,23);icon.Margin=new Thickness(0,0,10,0);content.Children.Add(icon);content.Children.Add(new TextBlock{Text=title,FontSize=15,VerticalAlignment=VerticalAlignment.Center});var button=B(title,action);System.Windows.Automation.AutomationProperties.SetName(button,title);button.Content=content;button.Background=Brushes.Transparent;button.BorderBrush=Brushes.Transparent;button.Padding=new Thickness(4);return button;}
 Border Glass(UIElement child,bool dark=false,FrameworkElement? scenery=null,double? opacity=null,bool? glassEffect=null,ThemePreset? previewTheme=null)
 {
  const double radius = 16;
  const double bleed = 22;
  scenery ??= Scenery;
  var surfaceOpacity=opacity??LauncherSettings.Active.ThemeOpacity;
  var useGlass=glassEffect??LauncherSettings.Active.GlassEffect;
  var backdropBrush = new VisualBrush(scenery)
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
   Opacity = useGlass?surfaceOpacity:0,
   Margin = new Thickness(-bleed),
   IsHitTestVisible = false,
   Effect = useGlass ? new System.Windows.Media.Effects.BlurEffect { Radius = 18, RenderingBias = System.Windows.Media.Effects.RenderingBias.Quality } : null
  };
  layers.Children.Add(backdrop);
  layers.Children.Add(new Border
  {
   IsHitTestVisible = false,
   Background = previewTheme is not null?PresetCardBrush(previewTheme,surfaceOpacity):HomeCardBrush(dark,surfaceOpacity)
  });
  layers.Children.Add(new Border { Padding = new Thickness(20, 16, 20, 14), Child = child });
  var card = new Border
  {
   Child = layers,
   CornerRadius = new CornerRadius(radius),
   BorderThickness = new Thickness(1),
   BorderBrush = new SolidColorBrush(Color.FromArgb(ThemePresets.Alpha(.92*surfaceOpacity), 242, 253, 255)),
   Effect = new System.Windows.Media.Effects.DropShadowEffect
   { Color = Color.FromRgb(45, 105, 174), BlurRadius = 18, ShadowDepth = 5, Opacity = .13*surfaceOpacity }
  };
  void UpdateBackdrop()
  {
   if (layers.ActualWidth <= 0 || layers.ActualHeight <= 0) return;
   layers.Clip = new RectangleGeometry(new Rect(0, 0, layers.ActualWidth, layers.ActualHeight), radius - 1, radius - 1);
   var origin = layers.TranslatePoint(new Point(0, 0), scenery);
   // Sample only the scenery, so the backdrop cannot recursively include its own text or tint.
   backdropBrush.Viewbox = new Rect(origin.X - bleed, origin.Y - bleed,
    layers.ActualWidth + bleed * 2, layers.ActualHeight + bleed * 2);
  }
  layers.SizeChanged += (_, _) => UpdateBackdrop();
  card.Loaded += (_, _) => UpdateBackdrop();
  return card;
 }

 void Downloads_Click(object sender,RoutedEventArgs e)=>Show("下载");
 void Settings_Click(object sender,RoutedEventArgs e)=>Show("外观","皮肤广场");
 void Minimize_Click(object sender,RoutedEventArgs e)=>WindowState=WindowState.Minimized;
 void Maximize_Click(object sender,RoutedEventArgs e)=>WindowState=WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized;
 void Close_Click(object sender,RoutedEventArgs e)=>Close();
}




