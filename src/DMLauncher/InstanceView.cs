using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace DMLauncher;
public partial class MainWindow
{
 void GameManager()=>ShowInstancePage("概览");
 void ShowInstancePage(string activeTab)
 {
  if(!navigatingBack && currentRoute is not null)pageHistory.Push(currentRoute);
  var returnTab=activeTab;currentRoute=()=>ShowInstancePage(returnTab);
  if(library?.Selected is null)activeTab="概览";
  if(activeTab=="数据包"&&(dataPackContext is null||dataPackContext.Value.InstanceId!=library?.Selected?.Id))activeTab="世界";
  StyleHeader("游戏管理");
  var (rail,body)=Workspace();
  PopulateInstanceRail(rail,activeTab);
  var breadcrumb=T(activeTab=="概览"?"启动 / 游戏管理":"启动 / "+library!.Selected!.Name+" / "+(activeTab=="数据包"?dataPackContext!.Value.World.Name+" / 数据包":activeTab),12);breadcrumb.TextWrapping=TextWrapping.NoWrap;breadcrumb.TextTrimming=TextTrimming.CharacterEllipsis;breadcrumb.ToolTip=breadcrumb.Text;body.Children.Add(breadcrumb);
  if(activeTab=="概览"){
  var header=new Grid{Margin=new Thickness(0,0,0,12)};header.ColumnDefinitions.Add(new());header.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
  var title=T("我的游戏",28,true);title.Margin=new Thickness(0);title.VerticalAlignment=VerticalAlignment.Center;header.Children.Add(title);
  var headerActions=new StackPanel{Orientation=Orientation.Horizontal};
  var scan=B("扫描本地电脑",()=>ShowLocalGameScan(null));scan.Margin=new Thickness(0,0,8,0);scan.Height=38;headerActions.Children.Add(scan);
  var scanFolder=B("扫描指定文件夹",ChooseGameScanFolder);scanFolder.Margin=new Thickness(0,0,8,0);scanFolder.Height=38;headerActions.Children.Add(scanFolder);
  var install=B("＋ 安装版本",ShowInstallWizard,true);install.Margin=new Thickness(0);install.Height=38;headerActions.Children.Add(install);Grid.SetColumn(headerActions,1);header.Children.Add(headerActions);body.Children.Add(header);
  body.Children.Add(Divider(0,14));
  }
  var selected=library?.Selected;
  if(selected is null)
  {
   var empty=new StackPanel{Margin=new Thickness(0,64,0,0),HorizontalAlignment=HorizontalAlignment.Center,MaxWidth=440};
   var emptyIcon=CubeIcon(54);emptyIcon.HorizontalAlignment=HorizontalAlignment.Center;emptyIcon.Margin=new Thickness(0,0,0,20);empty.Children.Add(emptyIcon);
   var emptyTitle=T("还没有游戏实例",23,true);emptyTitle.TextAlignment=TextAlignment.Center;empty.Children.Add(emptyTitle);
   var emptyHint=T("扫描本地电脑或指定文件夹查找游戏，也可安装新版本。",14);emptyHint.TextAlignment=TextAlignment.Center;empty.Children.Add(emptyHint);
   var emptyImport=B("扫描本地电脑",()=>ShowLocalGameScan(null),true);emptyImport.HorizontalAlignment=HorizontalAlignment.Center;empty.Children.Add(emptyImport);body.Children.Add(empty);return;
  }
  if(activeTab=="设置"){PopulateInstanceSettings(body,selected);return;}
  var instanceHeader=new Grid{Margin=new Thickness(0,0,0,8)};instanceHeader.ColumnDefinitions.Add(new(){Width=new GridLength(38)});instanceHeader.ColumnDefinitions.Add(new());instanceHeader.ColumnDefinitions.Add(new(){Width=GridLength.Auto});instanceHeader.Children.Add(CubeIcon(29));
  var instanceName=new TextBlock{Text=selected.Name,FontSize=24,FontWeight=FontWeights.SemiBold,TextWrapping=TextWrapping.NoWrap,TextTrimming=TextTrimming.CharacterEllipsis,ToolTip=selected.Name,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(4,0,12,0)};Grid.SetColumn(instanceName,1);instanceHeader.Children.Add(instanceName);
  var more=B("···",()=>{});more.MinWidth=32;more.Height=32;more.MinHeight=32;more.Padding=new Thickness(6,0,6,0);more.Margin=new Thickness(0);more.Background=Brushes.Transparent;more.BorderBrush=Brushes.Transparent;more.ToolTip="实例更多操作";System.Windows.Automation.AutomationProperties.SetName(more,"实例更多操作");
  more.Click+=(_,_)=>{var menu=GameOrganizationMenu(selected,activeTab);menu.PlacementTarget=more;more.ContextMenu=menu;menu.IsOpen=true;};Grid.SetColumn(more,2);instanceHeader.Children.Add(more);body.Children.Add(instanceHeader);
  if(activeTab!="概览"){var environment=T(selected.Version+" · "+selected.Loader+" · 运行状态未检测",13);environment.TextWrapping=TextWrapping.NoWrap;environment.TextTrimming=TextTrimming.CharacterEllipsis;environment.ToolTip=environment.Text;body.Children.Add(environment);}
  var tabs=new StackPanel{Orientation=Orientation.Horizontal};
  foreach(var tab in new[]{"概览","模组","世界","资源包","光影","设置"})
  {
   var button=B(tab,()=>ShowInstancePage(tab));button.Style=(Style)FindResource("InnerNavButton");button.Width=68;button.MinWidth=68;button.Height=38;button.Margin=new Thickness(0,0,14,0);button.Padding=new Thickness(0);button.Foreground=(tab==activeTab||(activeTab=="数据包"&&tab=="世界"))?blue:new SolidColorBrush(Color.FromRgb(74,88,111));button.BorderBrush=(tab==activeTab||(activeTab=="数据包"&&tab=="世界"))?blue:Brushes.Transparent;button.FontWeight=button.BorderBrush==blue?FontWeights.SemiBold:FontWeights.Normal;button.IsEnabled=true;button.ToolTip=button.IsEnabled?"查看实例"+tab:tab+"页面尚待还原";ToolTipService.SetShowOnDisabled(button,true);tabs.Children.Add(button);
  }
  body.Children.Add(new Border{Child=tabs,BorderBrush=new SolidColorBrush(Color.FromRgb(218,228,244)),BorderThickness=new Thickness(0,0,0,1),Margin=new Thickness(0,0,0,24)});
  if(activeTab=="模组"){PopulateLocalMods(body,selected);return;}
  if(activeTab=="世界"){PopulateLocalWorlds(body,selected);return;}
  if(activeTab=="资源包"){PopulateLocalResourcePacks(body,selected);return;}
  if(activeTab=="光影"){PopulateLocalShaders(body,selected);return;}
  if(activeTab=="数据包"){PopulateWorldDataPacks(body,selected,dataPackContext!.Value.World);return;}
  var columns=new Grid();columns.ColumnDefinitions.Add(new(){Width=new GridLength(.95,GridUnitType.Star)});columns.ColumnDefinitions.Add(new(){Width=new GridLength(24)});columns.ColumnDefinitions.Add(new(){Width=new GridLength(1.25,GridUnitType.Star)});
  var preferences=LauncherSettings.Load(data,selected.Id);
  var details=new StackPanel();details.Children.Add(InstanceInfoRow("游戏版本",selected.Version));details.Children.Add(InstanceInfoRow("加载器",selected.Loader));details.Children.Add(InstanceInfoRow("Java",preferences.JavaPath.Length==0?"自动匹配":preferences.JavaPath));details.Children.Add(InstanceInfoRow("内存",(preferences.AutomaticMemory?"自动 · 上限 ":"")+preferences.MemoryMb+" MB"));details.Children.Add(InstanceInfoRow("游戏目录",selected.GameDirectory,true));
  if(!Directory.Exists(selected.GameDirectory)){var warning=T("游戏目录不可用，请检查磁盘或目录位置。",12);warning.Foreground=new SolidColorBrush(Color.FromRgb(154,89,16));warning.Margin=new Thickness(0,10,0,0);details.Children.Add(warning);}columns.Children.Add(details);
  var world=new StackPanel();var picture=new Grid{Height=184,Clip=new RectangleGeometry(new Rect(0,0,444,184),8,8)};
  picture.Children.Add(new Border{Background=Scenery.Background,CornerRadius=new CornerRadius(8)});
  var pictureCaption=new Border{Background=new SolidColorBrush(Color.FromArgb(205,16,41,80)),Padding=new Thickness(10,4,10,4),VerticalAlignment=VerticalAlignment.Bottom};pictureCaption.Child=new TextBlock{Text="背景示意 · 非存档截图",Foreground=Brushes.White,FontSize=11};picture.Children.Add(pictureCaption);
  picture.SizeChanged+=(_,_)=>picture.Clip=new RectangleGeometry(new Rect(0,0,picture.ActualWidth,picture.ActualHeight),8,8);world.Children.Add(picture);
  var worldTitle=T("我的生存世界",18,true);worldTitle.Margin=new Thickness(0,9,0,6);world.Children.Add(worldTitle);
  var worldHint=T("",12);try{var worlds=LocalWorldCatalog.Read(InstancePaths.Game(selected));worldHint.Text=worlds.Count==0?"还没有本地世界":$"本地世界 {worlds.Count} 个";}catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){worldHint.Text="世界列表读取失败："+ex.Message;}worldHint.Margin=new Thickness(0,0,0,4);world.Children.Add(worldHint);
  var worldActions=new StackPanel{Orientation=Orientation.Horizontal};foreach(var label in new[]{"管理世界","数据包管理"}){var button=FlatButton(label,label=="管理世界"?"\uE8B7":"\uE81E",()=>ShowInstancePage("世界"));button.IsEnabled=true;button.ToolTip=label=="管理世界"?"查看本地世界目录":"先选择一个世界，查看其数据包";ToolTipService.SetShowOnDisabled(button,true);worldActions.Children.Add(button);}world.Children.Add(worldActions);Grid.SetColumn(world,2);columns.Children.Add(world);body.Children.Add(columns);
  var footer=new WrapPanel{Margin=new Thickness(0,28,0,0)};var start=B("▶  启动游戏",()=>ShowLocalGameLaunch(selected),true);start.IsEnabled=true;start.ToolTip="启动所选游戏实例";ToolTipService.SetShowOnDisabled(start,true);start.Height=40;start.MinWidth=138;footer.Children.Add(start);
  var open=FlatButton("打开文件夹","\uE8B7",()=>OpenInstanceFolder(selected));open.IsEnabled=Directory.Exists(selected.GameDirectory);open.ToolTip=selected.GameDirectory;ToolTipService.SetShowOnDisabled(open,true);open.Margin=new Thickness(12,4,0,4);footer.Children.Add(open);body.Children.Add(footer);
 }
 Border Divider(double top,double bottom)=>new(){Height=1,Background=new SolidColorBrush(Color.FromRgb(218,228,244)),Margin=new Thickness(0,top,0,bottom)};
 Border InstanceInfoRow(string label,string value,bool folder=false)
 {
  var row=new Grid{Height=44};row.ColumnDefinitions.Add(new(){Width=new GridLength(92)});row.ColumnDefinitions.Add(new());
  row.Children.Add(new TextBlock{Text=label,FontSize=14,VerticalAlignment=VerticalAlignment.Center});
  var content=new Grid();content.ColumnDefinitions.Add(new(){Width=folder?new GridLength(25):new GridLength(0)});content.ColumnDefinitions.Add(new());
  if(folder)content.Children.Add(FolderIcon(17));
  var text=new TextBlock{Text=value,FontSize=14,TextWrapping=TextWrapping.NoWrap,TextTrimming=TextTrimming.CharacterEllipsis,ToolTip=value,VerticalAlignment=VerticalAlignment.Center};Grid.SetColumn(text,1);content.Children.Add(text);Grid.SetColumn(content,1);row.Children.Add(content);
  return new Border{Child=row,BorderBrush=new SolidColorBrush(Color.FromRgb(223,231,244)),BorderThickness=new Thickness(0,0,0,1)};
 }
 void OpenInstanceFolder(GameInstance instance)
 {
  if(!Directory.Exists(instance.GameDirectory)){Status.Text="游戏目录不存在，请检查磁盘或目录位置。";return;}
  try{System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(instance.GameDirectory){UseShellExecute=true});}catch(Exception ex){Status.Text="无法打开目录："+ex.Message;}
 }
}
