using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
namespace DMLauncher;
public partial class MainWindow : Window
{
 readonly string assets=Path.Combine(AppContext.BaseDirectory,"assets");
 readonly string data;
 InstanceLibrary? library;
 Brush blue=new SolidColorBrush(Color.FromRgb(22,119,255));
 public MainWindow():this(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DMLauncher")){}
 internal MainWindow(string dataDirectory){data=dataDirectory;InitializeComponent();var initialSettings=LauncherSettings.Load(data);ApplyFontScale(initialSettings.FontPercent);InitializePopupUsability();Surface.AddHandler(FrameworkElement.LoadedEvent,new RoutedEventHandler((_,e)=>{if(workspacePage is not null&&workspacePage.IsVisible&&e.OriginalSource is DependencyObject node)ApplyInnerTheme(node);}));Title="DM Launcher";BrandTitle.ToolTip="DM Launcher · 本地游戏与局域网联机";try{var preferences=initialSettings;Scenery.Opacity=preferences.BackgroundOpacity;ApplyAccent(preferences.Accent);}catch(Exception ex){Status.Text="设置读取失败："+ex.Message;}Closed+=(_,_)=>DownloadTasks.CancelAll(data);Closed+=(_,_)=>{StopLanRoom();internetOperation?.Cancel();peerRoomOperation?.Cancel();};foreach(var name in new[]{"启动","联机","资源","设置"}){var nav=B(name,()=>Show(name));nav.Style=(Style)FindResource("NavButton");nav.Tag=Geometry.Parse(name switch{
 "启动"=>"M6 4 Q6 2 8 3 L21 11 Q22 12 21 13 L8 21 Q6 22 6 20Z",
 "联机"=>"M12 8 A4 4 0 1 1 4 8 A4 4 0 1 1 12 8 M1 20Q1 14 8 14Q15 14 15 20 M16 4Q22 8 16 12 M18 14Q23 15 23 20",
 "资源"=>"M3 3H10V10H3Z M14 3H21V10H14Z M3 14H10V21H3Z M14 14H21V21H14Z",
 "设置"=>"M3 6H7 M13 6H21 M3 18H12 M18 18H21 M13 6A3 3 0 1 1 7 6A3 3 0 1 1 13 6 M18 18A3 3 0 1 1 12 18A3 3 0 1 1 18 18",
 _=>throw new ArgumentOutOfRangeException(nameof(name))
 });
 Nav.Children.Add(nav);}BeginUpdates();LoadBackground();InitializeRoomInviteProtocol();try{library=new InstanceLibrary(Path.Combine(data,"instances.json"),deferOthers:true);}catch(Exception ex){Status.Text="实例列表读取失败："+ex.Message;}Show("启动");Status.Text="DM Launcher · 本地游戏与局域网联机";Loaded+=(_,_)=>{if(library is not null && library.Items.Count==0 && !LauncherSettings.Active.GameWelcomeSeen)ShowGameWelcome();};}
 void LoadBackground(){if(CurrentTheme is { } preset){try{Scenery.Background=PresetWallpaper(preset);Scenery.Opacity=LauncherSettings.Active.BackgroundOpacity;return;}catch(Exception ex) when(ex is IOException or ArgumentException){Status.Text="主题背景加载失败："+ex.Message;}}var custom=Path.Combine(data,"arctic-background");var path=File.Exists(custom)?custom:Path.Combine(assets,"arctic.png");if(File.Exists(path))try{var im=new BitmapImage();im.BeginInit();im.CacheOption=BitmapCacheOption.OnLoad;using var imageStream=File.OpenRead(path);im.StreamSource=imageStream;im.EndInit();Scenery.Background=new ImageBrush(im){Stretch=Stretch.UniformToFill};}catch{Status.Text="背景读取失败，已使用默认渐变。";}}
 TextBlock T(string text,double size=14,bool bold=false)=>new(){Text=text,FontSize=Math.Clamp(size,13,26),FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,12)};
 Button B(string title,Action act,bool primary=false){var b=new Button{Content=title};if(primary){b.Background=(Brush)FindResource("Primary");b.Foreground=Brushes.White;b.BorderBrush=blue;}b.Click+=(_,_)=>act();return b;}
 StackPanel S()=>new(){Margin=new Thickness(0)};
 Border Card(UIElement child,bool glass=false)=>new(){Child=child,Background=new SolidColorBrush(glass?Color.FromArgb(200,206,232,255):Color.FromArgb(246,249,252,255)),BorderBrush=new SolidColorBrush(Color.FromArgb(120,255,255,255)),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(16),Padding=new Thickness(24)};
 void Demo(string what)=>Status.Text=what+" · 当前为界面预览，未执行真实操作。";
 void Row(Panel p,string label,string value,Action? action=null){var g=new Grid{Margin=new Thickness(0,0,0,2)};g.ColumnDefinitions.Add(new(){Width=new GridLength(150)});g.ColumnDefinitions.Add(new());var a=T(label);a.Margin=new Thickness(0,14,12,14);g.Children.Add(a);var b=T(value);b.Margin=new Thickness(0,14,80,14);Grid.SetColumn(b,1);g.Children.Add(b);if(action!=null){var btn=B("查看",action);btn.HorizontalAlignment=HorizontalAlignment.Right;Grid.SetColumn(btn,1);g.Children.Add(btn);}var border=new Border{Child=g,BorderBrush=new SolidColorBrush(Color.FromRgb(220,231,244)),BorderThickness=new Thickness(0,0,0,1)};p.Children.Add(border);}
 void Show(string page,string? initial=null)=>ShowWorkspace(page,initial);
 void ShowWorkspace(string page,string? initial,Action<StackPanel>? initialContent=null){
 if(currentRoute is null)PreviewKeyDown+=HandleEscape;
 RememberRoute(page,initial,initialContent);
 if(IsLoaded&&MotionEnabled)Surface.BeginAnimation(OpacityProperty,Ease(.88,1,145));
 if(Status.Text=="请检查联机码是否完整。")Status.Text="DM Launcher · 本地游戏与局域网联机";Surface.Children.Clear();StyleHeader(page);
 if(page=="外观"&&initial is "主题与颜色" or "背景图片" or "界面效果")SettingsNav.Foreground=DownloadsNav.Foreground;
 if(page=="启动"){Home();return;}
 var items=page switch{"资源"=>new[]{"原版游戏","Mod","整合包","数据包","资源包","光影包"},"设置"=>new[]{"账号","游戏","Java","网络","存储","软件更新","诊断"},"联机"=>new[]{"联机大厅","我的房间","最近房间"},"外观" when initial is "主题与颜色" or "背景图片" or "界面效果"=>new[]{"主题与颜色","背景图片"},"外观"=>new[]{"皮肤广场","我的衣柜","我的披风","本地导入"},_=>new[]{"全部任务","进行中","等待","已完成","失败"}};
 var (rail,body)=Workspace();var buttons=new List<Button>();
 void select(string item){SetWorkspaceFooter(null);foreach(var button in buttons){var active=(string)button.Content==item;button.Background=active?new SolidColorBrush(ThemeSurface(255,.88)):Brushes.Transparent;button.Foreground=active?new SolidColorBrush(ThemeSurface(255,0,.42)):new SolidColorBrush(Color.FromRgb(51,72,87));button.FontWeight=active?FontWeights.SemiBold:FontWeights.Normal;}body.Children.Clear();body.Children.Add(T(page+" / "+item,12));body.Children.Add(T(item,28,true));Populate(page,item,body);Reveal(body);}
 foreach(var item in items){if(page=="资源"&&item=="Mod"){var group=T("社区资源",12);group.Margin=new Thickness(16,10,0,2);group.Foreground=new SolidColorBrush(Color.FromRgb(84,105,138));rail.Children.Add(group);}var button=B(item,()=>select(item));
 button.Template=(ControlTemplate)FindResource("SectionLink");
 button.Tag=page=="资源"?ResourceArt.Icon(ResourceArt.Category(item),22):Glyph(SectionIcon(item),16);
 button.HorizontalContentAlignment=HorizontalAlignment.Left;button.BorderBrush=Brushes.Transparent;button.Background=Brushes.Transparent;button.Margin=new Thickness(0,3,0,3);button.Height=page=="资源"?36:42;button.FontSize=page=="资源"?14:15;buttons.Add(button);rail.Children.Add(button);}select(initial!=null&&items.Contains(initial)?initial:items[0]);if(initialContent is not null){body.Children.Clear();initialContent(body);}
 }
 static string SectionIcon(string name)=>name switch{
  "账号"=>"\uE77B","游戏"=>"\uE7FC","Java"=>"\uE950","网络"=>"\uE774","存储"=>"\uEDA2","诊断"=>"\uE9D9",
  "联机大厅"=>"\uE80F","我的房间"=>"\uE716","最近房间"=>"\uE81C",
  "皮肤广场"=>"\uECA5","我的衣柜"=>"\uE8B7","我的披风"=>"\uE7C1","本地导入"=>"\uE898",
  "主题与颜色"=>"\uE790","背景图片"=>"\uEB9F","原版游戏"=>"\uE7FC","Mod"=>"\uE74C",
  "整合包"=>"\uE7B8","数据包"=>"\uE8A5","资源包"=>"\uE8F1","光影包"=>"\uE706",
  "全部任务"=>"\uE896","进行中"=>"\uE895","等待"=>"\uE823","已完成"=>"\uE73E","失败"=>"\uE783",_=>"\uE8A9"
 };
 void StyleHeader(string page){
 FooterActions.Content=null;
 var home=page=="启动";HeaderRow.Height=new GridLength(home?48:64);
 var chrome=System.Windows.Shell.WindowChrome.GetWindowChrome(this);
 chrome.CaptionHeight=HeaderRow.Height.Value-chrome.ResizeBorderThickness.Top;
 HeaderBrandColumn.Width=new GridLength(home?250:208);HeaderUtilityColumn.Width=GridLength.Auto;HomeSkyTint.Margin=new Thickness(0,home?48:64,0,0);HomeSkyTint.Visibility=home&&library?.Selected is null&&!offlineHomeMode?Visibility.Visible:Visibility.Collapsed;var darkHome=home&&(library?.Selected is not null||offlineHomeMode);Brush foreground=home&&CurrentTheme is not null?PresetForeground:darkHome?Brushes.White:new SolidColorBrush(Color.FromRgb(18,43,79));
 HomeFooterTint.Background=new LinearGradientBrush(ThemeSurface(0),ThemeSurface(SurfaceAlpha(243),0,.45),90);
 HomeFooterTint.Visibility=home&&library?.Selected is not null&&!offlineHomeMode?Visibility.Visible:Visibility.Collapsed;
 Status.Foreground=new SolidColorBrush(Color.FromRgb(49,79,78));
 HeaderFrame.Background=home
  ?new SolidColorBrush(darkHome?ThemeSurface(SurfaceAlpha(197),0,.28):ThemeSurface(SurfaceAlpha(235),.72))
  :new SolidColorBrush(Color.FromArgb(247,250,252,252));
 HeaderFrame.Margin=home?new Thickness(0):new Thickness(24,12,24,0);
 HeaderFrame.CornerRadius=home?new CornerRadius(0):new CornerRadius(12,12,0,0);
 HeaderFrame.BorderBrush=new SolidColorBrush(home?Color.FromArgb(80,135,198,255):Color.FromRgb(205,218,240));
 // A preset overrides the default home header, including in offline mode.
 var darkBrand=home && (CurrentTheme?.Dark ?? darkHome);
 var brand=BrandPalette.Find(LauncherSettings.Active.Accent)??BrandPalette.All[0];
 BrandMark.Fill=ThemeBrush("#315BFF");
 BrandTitle.Fill=darkBrand?Brushes.White:ThemeBrush("#46464B");
 BrandDot.Fill=ThemeBrush("#23E5CE");
 var activePage=page=="游戏管理"?"启动":page;
 foreach(Button button in Nav.Children)
 {
  button.Style=(Style)FindResource(home?"HomeNavButton":"InnerNavButton");
  var active=(string)button.Content==activePage;
  button.FontWeight=active?FontWeights.SemiBold:FontWeights.Normal;
  button.Foreground=active?(home?ThemeBrush(brand.Ink):blue):foreground;
  button.Background=active&&home?ThemeBrush(brand.Paper):Brushes.Transparent;
  button.BorderBrush=active?(home?new SolidColorBrush(ThemeSurface(255,.3)):blue):Brushes.Transparent;
 }
 foreach(var control in ((Panel)Account.Parent).Children.OfType<Button>())control.Foreground=foreground;
 DownloadsNav.Foreground=page=="下载"?blue:foreground;SettingsNav.Foreground=page=="外观"?blue:foreground;Account.Foreground=foreground;
 if(home&&CurrentTheme is { } preset){
  HeaderFrame.Background=ThemeBrush(preset.Surface,LauncherSettings.Active.ThemeOpacity);
  HomeSkyTint.Visibility=Visibility.Collapsed;
  HomeFooterTint.Background=new LinearGradientBrush(Colors.Transparent,((SolidColorBrush)ThemeBrush(preset.Surface,.88)).Color,90);Status.Foreground=new SolidColorBrush(Color.FromRgb(49,79,78));
  foreach(Button item in Nav.Children){var active=(string)item.Content==activePage;item.Foreground=active?new SolidColorBrush(ThemeSurface(255,0,.48)):foreground;item.Background=active?new SolidColorBrush(ThemeSurface(255,.84)):Brushes.Transparent;item.BorderBrush=Brushes.Transparent;}
 }
 if(microsoftSession!=null||LauncherSettings.Active.UseOfflineAccount){UpdateAccountHeader();return;}
 if(home){var identity=new StackPanel{Orientation=Orientation.Horizontal};identity.Children.Add(Glyph("\uE77B",18));identity.Children.Add(new TextBlock{Text=microsoftSession?.Username??"登录微软账号",FontSize=13,Margin=new Thickness(8,0,0,0),VerticalAlignment=VerticalAlignment.Center});Account.Content=identity;System.Windows.Automation.AutomationProperties.SetName(Account,"登录微软账号");Account.ToolTip="登录微软账号";}else Account.Content=(microsoftSession?.Username??"登录微软账号")+"⌄";
 }
 (StackPanel Rail,StackPanel Body) Workspace(){
 FooterActions.Content=null;
 UpdateAccountHeader();
 var grid=new Grid();grid.ColumnDefinitions.Add(new(){Width=new GridLength(184)});grid.ColumnDefinitions.Add(new());
 var rail=new StackPanel{Margin=new Thickness(12,18,12,18)};grid.Children.Add(new Border{Child=new ScrollViewer{Content=rail,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled},CornerRadius=new CornerRadius(0,0,0,11),Background=new SolidColorBrush(Color.FromRgb(250,252,252)),BorderBrush=new SolidColorBrush(Color.FromRgb(219,230,233)),BorderThickness=new Thickness(0,0,1,0)});
 var body=S();var scroll=new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Padding=new Thickness(28,22,28,24)};workspacePage=new Grid();workspacePage.RowDefinitions.Add(new());workspacePage.RowDefinitions.Add(new(){Height=GridLength.Auto});workspacePage.Children.Add(scroll);workspaceFooter=null;Grid.SetColumn(workspacePage,1);grid.Children.Add(workspacePage);
 var frame=new Border{Margin=new Thickness(24,0,24,10),CornerRadius=new CornerRadius(0,0,12,12),Background=SurfaceBrush(LauncherSettings.Active.ContentColor,LauncherSettings.Active.ContentOpacity),BorderBrush=new SolidColorBrush(Color.FromArgb(210,255,255,255)),BorderThickness=new Thickness(1,0,1,1),Child=grid,ClipToBounds=true};frame.Loaded+=(_,_)=>{ApplyInnerTheme(frame);ApplyInnerTheme(HeaderFrame);};Surface.Children.Clear();Surface.Children.Add(frame);Reveal(frame);return(rail,body);
 }
 void ShowImport(){
 GameManager();var (rail,body)=Workspace();rail.Children.Add(T("游戏实例",16,true));rail.Children.Add(B("我的游戏",GameManager));rail.Children.Add(B("返回首页",()=>Show("启动")));body.Children.Add(T("启动 / 游戏管理 / 导入",12));body.Children.Add(T("导入游戏与整合包",28,true));var tabs=new StackPanel{Orientation=Orientation.Horizontal};tabs.Children.Add(B("已有游戏",()=>{}));var pack=B("整合包文件",ShowPackImport);tabs.Children.Add(pack);body.Children.Add(new Border{Child=tabs,BorderBrush=new SolidColorBrush(Color.FromRgb(220,230,245)),BorderThickness=new Thickness(0,0,0,1),Margin=new Thickness(0,4,0,26)});
 var source=new Grid();source.ColumnDefinitions.Add(new(){Width=new GridLength(105)});source.ColumnDefinitions.Add(new());source.ColumnDefinitions.Add(new(){Width=GridLength.Auto});source.Children.Add(T("来源目录",16));var path=new TextBox{IsReadOnly=true,Text="选择已有 Minecraft 游戏目录",Margin=new Thickness(0,0,12,0)};Grid.SetColumn(path,1);source.Children.Add(path);string? chosenFolder=null;Button? confirm=null;var pick=B("选择文件夹",()=>{var picker=new OpenFolderDialog{Title="选择 Minecraft 游戏目录"};if(picker.ShowDialog(this)!=true)return;chosenFolder=picker.FolderName;path.Text=chosenFolder;if(confirm!=null)confirm.IsEnabled=true;});pick.Margin=new Thickness(0);Grid.SetColumn(pick,2);source.Children.Add(pick);body.Children.Add(source);
 body.Children.Add(T("选择包含 versions 文件夹的目录，也支持上一级包含 .minecraft 的目录。",12));body.Children.Add(new Border{Height=1,Background=new SolidColorBrush(Color.FromRgb(220,230,245)),Margin=new Thickness(0,24,0,24)});body.Children.Add(T("导入策略",18,true));body.Children.Add(new RadioButton{Content="复制到独立目录（推荐）",IsEnabled=false,Margin=new Thickness(0,8,0,0),ToolTip="独立目录复制待接入"});body.Children.Add(new RadioButton{Content="仅添加引用",IsChecked=true,Margin=new Thickness(0,8,0,12)});body.Children.Add(T("引用模式保留原目录；复制导入仍在制作中。",12));var target=new TextBox{Text="引用模式使用来源目录",IsEnabled=false};body.Children.Add(FormRow("目标目录",target));body.Children.Add(FormRow("实例名称",new TextBox{Text="识别后使用版本名称",IsEnabled=false}));var footer=new WrapPanel{Margin=new Thickness(0,28,0,0)};confirm=B("确认引用导入",()=>{if(chosenFolder!=null)ImportDirectory(chosenFolder);},true);confirm.IsEnabled=false;footer.Children.Add(confirm);footer.Children.Add(B("返回游戏管理",GameManager));body.Children.Add(footer);
 }
 Grid FormRow(string label,UIElement control){var row=new Grid{Margin=new Thickness(0,8,0,8)};row.ColumnDefinitions.Add(new(){Width=new GridLength(105)});row.ColumnDefinitions.Add(new());var title=T(label,16);title.VerticalAlignment=VerticalAlignment.Center;title.Margin=new Thickness(0);row.Children.Add(title);Grid.SetColumn(control,1);row.Children.Add(control);return row;}
 void InstanceAction(Action action){try{action();GameManager();Status.Text="实例列表已保存到本机。";}catch(Exception ex){Status.Text="实例操作失败："+ex.Message;}}
 async void ImportDirectory(string folder){IsEnabled=false;Status.Text="正在识别本机游戏版本…";try{var count=await System.Threading.Tasks.Task.Run(()=>library!.Import(folder));GameManager();Status.Text=count==0?"这些实例已在列表中，无需重复导入。":$"已导入 {count} 个实例，游戏文件未移动。";}catch(Exception ex){Status.Text="导入失败："+ex.Message;}finally{IsEnabled=true;}}

 void Populate(string page,string item,StackPanel p){
 if(page=="设置"&&item=="软件更新"){UpdatePanel(p);return;}
 if(page=="设置"&&item=="账号"){PopulateAccountStatus(p);return;}
 if(page=="资源"){if(item=="原版游戏")PopulateOfficialGameVersions(p);else PopulateResourceCenter(p,item);return;}
 if(page=="外观"&&item is "皮肤广场" or "我的衣柜" or "我的披风" or "本地导入"){ShowWardrobe(p,item);return;}
 if(page=="外观"&&item=="界面效果"){PopulateAppearanceThemes(p);return;}
 if(page=="外观"&&item=="主题与颜色"){PopulateAppearanceThemes(p);return;}
 if(page=="外观"&&item=="背景图片"){PopulateBackgroundPresets(p);return;}
 if(page=="设置"&&item=="游戏"){PopulateGlobalGameSettings(p);return;}
 if(page=="设置"&&item=="Java"){PopulateJavaManagement(p);return;}
 if(page=="设置"&&item=="网络"){PopulateNetworkSettings(p);return;}
 if(page=="设置"&&item=="诊断"){PopulateDiagnosticLogs(p);return;}
 if(page=="设置"&&item=="存储"){PopulateStorageManagement(p);return;}
 if(page=="联机"){if(item=="我的房间" && (hostedLanRoom is not null || lanRoomPublishing is not null))PopulateLanRoomHost(p);else if(item=="异地联机"||(item=="我的房间"&&peerRoomOperation is not null))PopulatePeerRoom(p,null);else if(item=="我的房间"){if(hostedLanRoom is not null || lanRoomPublishing is not null || !string.IsNullOrWhiteSpace(lanHostStatus))PopulateLanRoomHost(p);else PopulateUnifiedRoomHost(p);}else if(item=="最近房间")PopulateLanRecentRooms(p);else if(item=="房间详情")PopulateLanRoomDetails(p);else if(item=="环境准备")PopulateRoomEnvironment(p);else PopulateLanRoomLobby(p);return;}
 else if(page=="外观"){p.Children.Add(T("主题配色",18,true));var colors=new WrapPanel();foreach(var c in new[]{"#A08ACD","#73CECC","#F16F9C","#344A8A","#23BDE0","#15C9A8","#78CD48","#98147C"}){var brush=(Brush)new BrushConverter().ConvertFromString(c)!;var b=B("●",()=>{blueColor(brush);});b.Foreground=brush;colors.Children.Add(b);}p.Children.Add(colors);p.Children.Add(B("选择本机背景图片",Upload));p.Children.Add(B("恢复默认背景",()=>{var f=Path.Combine(data,"arctic-background");if(File.Exists(f))File.Delete(f);LoadBackground();}));p.Children.Add(T("背景明暗",18));var slider=new Slider{Minimum=.25,Maximum=1,Value=Scenery.Opacity};slider.ValueChanged+=(_,_)=>Scenery.Opacity=slider.Value;p.Children.Add(slider);p.Children.Add(T("图片仅保存在本机。颜色及明暗当前为会话预览。",12));}
 else if(page=="下载"){PopulateDownloadCenter(p,item);}

 else{var rows=item switch{"Java"=>new[]{"自动管理|开启 · 示例","Java 21|推荐 · x64","Java 17|x64","Java 8|x64"},"网络"=>new[]{"连接模式|自动","组网组件|未配置","房间服务|尚未接入","检测状态|待检测"},"存储"=>new[]{"游戏实例|8 GB · 示例","资源缓存|3 GB · 示例","日志|1.4 GB · 示例"},"诊断"=>new[]{"运行环境|预览程序","真实网络检测|尚未接入","账号信息|不写入日志"},_=>new[]{"游戏目录|尚未导入","自动内存|开启 · 示例","默认内存|4 GB · 示例"}};foreach(var row in rows){var split=row.Split('|');Row(p,split[0],split[1]);}p.Children.Add(B(item=="诊断"?"导出诊断":"保存设置",()=>Demo(item)));}}
 void blueColor(Brush color){Root.Background=color;Status.Text="主题色预览已切换，界面最终配色将在正式版统一应用。";}
 void Upload(){var d=new OpenFileDialog{Filter="图片|*.png;*.jpg;*.jpeg;*.bmp"};if(d.ShowDialog()!=true)return;try{var im=new BitmapImage();im.BeginInit();im.CacheOption=BitmapCacheOption.OnLoad;im.UriSource=new Uri(d.FileName);im.EndInit();Directory.CreateDirectory(data);File.Copy(d.FileName,Path.Combine(data,"arctic-background"),true);LauncherSettings.Save(data,LauncherSettings.Load(data) with{ThemePreset=""});LoadBackground();}catch{Status.Text="图片无法读取，原背景已保留。";}}
 void Detail(string name,string type){var p=S();p.Children.Add(T(name,28,true));p.Children.Add(T(type+" · 资源详情示例"));Row(p,"适用版本","1.21.1");Row(p,"来源","待接入");p.Children.Add(B("选择版本并安装",()=>Demo("安装资源"),true));Dialog("资源详情",p);}
 void Account_Click(object sender,RoutedEventArgs e)=>OpenAccountMode(LauncherSettings.Active.UseOfflineAccount);
 Window Dialog(string title,UIElement content){var w=new Window{Title=title,Owner=this,Width=Math.Min(560,SystemParameters.WorkArea.Width-40),SizeToContent=SizeToContent.Height,MaxHeight=SystemParameters.WorkArea.Height-40,WindowStartupLocation=WindowStartupLocation.CenterOwner,ResizeMode=ResizeMode.NoResize,FontFamily=FontFamily,Background=new SolidColorBrush(Color.FromRgb(247,250,251)),FontSize=14,Content=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Content=new Border{Padding=new Thickness(28),Child=content}}};SizePopupControls(w);w.Show();return w;}
}

