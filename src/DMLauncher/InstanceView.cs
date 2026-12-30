using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace DMLauncher;
public partial class MainWindow
{
 double instanceRailWidth=280;
 void GameManager()=>ShowInstancePage("概览");
 void ShowInstancePage(string activeTab)
 {
  if(!navigatingBack && currentRoute is not null)pageHistory.Push(currentRoute);
  var returnTab=activeTab;currentRoute=()=>ShowInstancePage(returnTab);
  if(library?.Selected is null)activeTab="概览";
  if(activeTab=="数据包"&&(dataPackContext is null||dataPackContext.Value.InstanceId!=library?.Selected?.Id))activeTab="世界";
  StyleHeader("游戏管理");
  var (rail,body)=Workspace();
  var railScroll=(ScrollViewer)rail.Parent;
  var railFrame=(Border)railScroll.Parent;
  var layout=(Grid)railFrame.Parent;
  layout.ColumnDefinitions[0].Width=new GridLength(instanceRailWidth);
  layout.ColumnDefinitions[0].MinWidth=220;layout.ColumnDefinitions[0].MaxWidth=440;
  var splitter=new GridSplitter{Width=6,HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Stretch,ResizeDirection=GridResizeDirection.Columns,ResizeBehavior=GridResizeBehavior.CurrentAndNext,Background=Brushes.Transparent,ToolTip="拖动调整游戏列表宽度"};
  System.Windows.Automation.AutomationProperties.SetName(splitter,"调整游戏列表宽度");
  splitter.DragCompleted+=(_,_)=>instanceRailWidth=layout.ColumnDefinitions[0].ActualWidth;
  layout.Children.Add(splitter);

  PopulateInstanceRail(rail,activeTab);
  var breadcrumb=T(activeTab=="概览"?"启动 / 游戏管理":"启动 / "+library!.Selected!.Name+" / "+(activeTab=="数据包"?dataPackContext!.Value.World.Name+" / 数据包":activeTab),12);breadcrumb.TextWrapping=TextWrapping.NoWrap;breadcrumb.TextTrimming=TextTrimming.CharacterEllipsis;breadcrumb.ToolTip=breadcrumb.Text;if(activeTab!="概览")body.Children.Add(breadcrumb);
  if(activeTab=="概览" && library?.Selected is null){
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
  var instanceName=new TextBlock{Text=selected.Name,FontSize=24,FontWeight=FontWeights.SemiBold,TextWrapping=TextWrapping.NoWrap,TextTrimming=TextTrimming.CharacterEllipsis,ToolTip=selected.Name,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(4,0,12,0)};var titleRow=new DockPanel{HorizontalAlignment=HorizontalAlignment.Left};
  if(activeTab=="概览"){
   var installGame=B("＋ 安装版本",ShowInstallWizard,true);
   var scanGame=B("扫描游戏 ⌄",()=>{});
   scanGame.Click+=(_,_)=>{
    var menu=new ContextMenu{PlacementTarget=scanGame};
    var pc=new MenuItem{Header="扫描本地电脑"};pc.Click+=(_,_)=>ShowLocalGameScan(null);
    var folder=new MenuItem{Header="扫描指定文件夹"};folder.Click+=(_,_)=>ChooseGameScanFolder();
    menu.Items.Add(pc);menu.Items.Add(folder);menu.IsOpen=true;
   };
   titleRow.HorizontalAlignment=HorizontalAlignment.Stretch;
   foreach(var button in new[]{installGame,scanGame}){DockPanel.SetDock(button,Dock.Right);titleRow.Children.Add(button);}
  }
  titleRow.Children.Add(instanceName);
  Grid.SetColumn(titleRow,1);instanceHeader.Children.Add(titleRow);
  var more=B("···",()=>{});more.MinWidth=32;more.Height=32;more.MinHeight=32;more.Padding=new Thickness(6,0,6,0);more.Margin=new Thickness(0);more.Background=Brushes.Transparent;more.BorderBrush=Brushes.Transparent;more.ToolTip="实例更多操作";System.Windows.Automation.AutomationProperties.SetName(more,"实例更多操作");
  more.Click+=(_,_)=>{var menu=GameOrganizationMenu(selected,activeTab);var export=new MenuItem{Header="导出整合包"};export.Click+=(_,_)=>ShowGameExport(selected);menu.Items.Add(export);menu.PlacementTarget=more;more.ContextMenu=menu;menu.IsOpen=true;};Grid.SetColumn(more,2);instanceHeader.Children.Add(more);body.Children.Add(instanceHeader);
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
  RecentShots(body,selected);
  var columns=new Grid();columns.ColumnDefinitions.Add(new());columns.ColumnDefinitions.Add(new(){Width=new GridLength(14)});columns.ColumnDefinitions.Add(new());
  var preferences=LauncherSettings.Load(data,selected.Id);
  StackPanel Card(string caption,int column){
   var inside=new StackPanel();
   var label=T(caption,16,true);label.Margin=new Thickness(14,6,8,6);
   inside.Children.Add(new Border{Background=new SolidColorBrush(Color.FromRgb(237,233,255)),CornerRadius=new CornerRadius(10,10,0,0),Child=label});
   var content=new StackPanel{Margin=new Thickness(12,6,8,6)};inside.Children.Add(content);
   var frame=new Border{Background=Brushes.White,CornerRadius=new CornerRadius(10),Child=inside};Grid.SetColumn(frame,column);columns.Children.Add(frame);
   return content;
  }
  var details=Card("实例信息",0);
  details.Children.Add(T(selected.Version+"  ·  "+selected.Loader,14,true));
  details.Children.Add(T("Java "+(preferences.JavaPath.Length==0?"自动":"自定义")+"  ·  内存 "+(preferences.AutomaticMemory?"自动":preferences.MemoryMb+" MB"),13));
  if(!Directory.Exists(selected.GameDirectory))details.Children.Add(T("游戏目录不可用",12));
  var world=Card("我的生存世界",2);
  var worldHint=T("",12);try{var worlds=LocalWorldCatalog.Read(InstancePaths.Game(selected));worldHint.Text=worlds.Count==0?"还没有本地世界":$"本地世界 {worlds.Count} 个";}catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){worldHint.Text="世界列表读取失败："+ex.Message;}worldHint.Margin=new Thickness(0,0,0,4);world.Children.Add(worldHint);
  var worldActions=new WrapPanel();foreach(var label in new[]{"管理世界","数据包管理"}){var button=FlatButton(label,label=="管理世界"?"\uE8B7":"\uE81E",()=>ShowInstancePage("世界"));button.IsEnabled=true;button.ToolTip=label=="管理世界"?"查看本地世界目录":"先选择一个世界，查看其数据包";ToolTipService.SetShowOnDisabled(button,true);worldActions.Children.Add(button);}world.Children.Add(worldActions);body.Children.Add(columns);
  var footer=new WrapPanel{Margin=new Thickness(10)};var start=B("▶  启动游戏",()=>ShowLocalGameLaunch(selected),true);start.IsEnabled=true;start.ToolTip="启动所选游戏实例";ToolTipService.SetShowOnDisabled(start,true);start.Height=40;start.MinWidth=138;footer.Children.Add(start);AddShaderControls(footer,selected);
  var open=FlatButton("打开文件夹","\uE8B7",()=>OpenInstanceFolder(selected));open.IsEnabled=Directory.Exists(selected.GameDirectory);open.ToolTip=InstancePaths.Game(selected);ToolTipService.SetShowOnDisabled(open,true);open.Margin=new Thickness(12,4,0,4);footer.Children.Add(open);body.Children.Add(new Border{Margin=new Thickness(0,16,0,0),Child=footer,Background=Brushes.White,CornerRadius=new CornerRadius(12)});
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
  var directory=InstancePaths.Game(instance);
  if(!Directory.Exists(directory)){Status.Text="游戏目录不存在，请检查磁盘或目录位置。";return;}
  try{System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(directory){UseShellExecute=true});}catch(Exception ex){Status.Text="无法打开目录："+ex.Message;}
 }
}
