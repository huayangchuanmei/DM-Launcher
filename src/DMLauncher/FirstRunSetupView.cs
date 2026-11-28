using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;
namespace DMLauncher;
public partial class MainWindow
{
 void ShowFirstRunSetup(string? previewDirectory=null,FirstRunDirectoryResult? previewResult=null)
 {
  Show("启动");var overlay=new Grid{Background=new SolidColorBrush(Color.FromArgb(35,12,35,70)),Focusable=true};Panel.SetZIndex(overlay,20);KeyboardNavigation.SetTabNavigation(overlay,KeyboardNavigationMode.Cycle);
  var content=new StackPanel();var header=new Grid();header.ColumnDefinitions.Add(new());header.ColumnDefinitions.Add(new(){Width=GridLength.Auto});var title=JavaText("欢迎使用 DM",28,true);title.HorizontalAlignment=HorizontalAlignment.Center;header.Children.Add(title);void Close()=>Surface.Children.Remove(overlay);var close=B("×",Close);close.Width=28;close.Height=28;close.MinHeight=28;close.Padding=new Thickness(0);close.Margin=new Thickness(0);close.Background=Brushes.Transparent;close.BorderBrush=Brushes.Transparent;AutomationProperties.SetName(close,"关闭首次配置引导");Grid.SetColumn(close,1);header.Children.Add(close);content.Children.Add(header);var subtitle=JavaText("先完成基本配置，也可稍后设置。",15);subtitle.HorizontalAlignment=HorizontalAlignment.Center;content.Children.Add(subtitle);
  var steps=new Grid{Margin=new Thickness(0,16,0,20)};var labels=new[]{"① 存储位置","② 游戏来源","③ 完成"};for(var i=0;i<3;i++){steps.ColumnDefinitions.Add(new());var label=JavaText(labels[i],15,true);label.HorizontalAlignment=HorizontalAlignment.Center;label.Foreground=i==0?blue:new SolidColorBrush(Color.FromRgb(100,122,153));Grid.SetColumn(label,i);steps.Children.Add(label);}content.Children.Add(steps);content.Children.Add(JavaText("数据目录",17,true));var directory=new TextBox{Text=previewDirectory??data,IsReadOnly=true,Height=36,ToolTip=previewDirectory??data};AutomationProperties.SetAutomationId(directory,"FirstRunDirectory");var pathRow=new Grid();pathRow.ColumnDefinitions.Add(new());pathRow.ColumnDefinitions.Add(new(){Width=GridLength.Auto});pathRow.Children.Add(directory);var choose=B("选择目录",()=>{});choose.Height=36;choose.Margin=new Thickness(8,0,0,0);Grid.SetColumn(choose,1);pathRow.Children.Add(choose);content.Children.Add(pathRow);var scope=JavaText("DM 管理的数据将使用此位置；外部引用实例不会自动搬入。",12);scope.Margin=new Thickness(0,8,0,8);content.Children.Add(scope);
  var checks=new StackPanel();var space=JavaText("尚未检查",13);var permission=JavaText("尚未检查",13);checks.Children.Add(GlobalGameField("可用空间",space,null,40));checks.Children.Add(GlobalGameField("目录权限",permission,null,44));content.Children.Add(JavaPreviewPanel(checks,10));var feedback=JavaText("本页仅预览目录选择，尚未改变实际数据位置。",12);feedback.Margin=new Thickness(0,12,0,0);content.Children.Add(feedback);
  var actions=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,16,0,0)};var check=B("检查目录",()=>{});check.Width=160;actions.Children.Add(check);var next=B("下一步",()=>{},true);next.Width=160;actions.Children.Add(next);content.Children.Add(actions);var note=JavaText("本步可预览目录及检查结果，实际数据目录沿用当前设置。",12);note.HorizontalAlignment=HorizontalAlignment.Center;content.Children.Add(note);var later=B("稍后设置",Close);later.HorizontalAlignment=HorizontalAlignment.Center;later.Background=Brushes.Transparent;later.BorderBrush=Brushes.Transparent;later.Margin=new Thickness(0,6,0,0);content.Children.Add(later);
  var card=new Border{Child=content,Width=500,Padding=new Thickness(26,22,26,18),CornerRadius=new CornerRadius(18),Background=new SolidColorBrush(Color.FromArgb(248,217,237,255)),BorderBrush=Brushes.White,BorderThickness=new Thickness(1),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(20)};AutomationProperties.SetAutomationId(card,"FirstRunSetupCard");AutomationProperties.SetName(card,"首次配置向导");overlay.Children.Add(card);Surface.Children.Add(overlay);var generation=0;
  void Reset(){space.Text="尚未检查";permission.Text="尚未检查";feedback.Text="目录选择尚未应用；未创建或移动文件。";directory.ToolTip=directory.Text;check.IsEnabled=true;}
  void Apply(FirstRunDirectoryResult result){space.Text=result.AvailableBytes is long bytes?(bytes/1073741824d).ToString("0.0")+" GB · 当前可用":"未读取";permission.Text=result.PermissionMessage;feedback.Text=result.DirectoryMessage;}
  choose.Click+=(_,_)=>{var picker=new OpenFolderDialog{Title="选择数据目录（仅预览）"};if(picker.ShowDialog(this)!=true)return;generation++;directory.Text=picker.FolderName;Reset();};
  check.Click+=async(_,_)=>{var revision=++generation;var path=directory.Text;check.IsEnabled=false;feedback.Text="正在只读检查目录与本地磁盘空间…";var result=await System.Threading.Tasks.Task.Run(()=>FirstRunDirectoryProbe.Read(path));if(revision!=generation||!Surface.Children.Contains(overlay))return;Apply(result);check.IsEnabled=true;};
  var selectedSource = 2;
  var sources = new[] { "安装新游戏", "导入已有游戏", "稍后添加" };
  var descriptions = new[] { "进入安装向导选择版本。", "进入已有游戏目录导入。", "先进入首页，之后可安装或导入。" };
  next.Click+=(_,_)=>RenderGameSource();
  overlay.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Escape){Close();e.Handled=true;}};overlay.Loaded+=(_,_)=>choose.Focus();if(previewResult!=null)Apply(previewResult);
  StackPanel BeginStep(string heading, int step)
  {
   var page = S();
   var top = new DockPanel();
   var exit = B("×", Close);
   exit.MinHeight = 26;
   exit.Padding = new Thickness(7, 0, 7, 0);
   exit.Margin = new Thickness(0);
   AutomationProperties.SetName(exit, "关闭首次配置引导");
   DockPanel.SetDock(exit, Dock.Right);
   top.Children.Add(exit);
   var name = T(heading, 27, true);
   name.TextAlignment = TextAlignment.Center;
   top.Children.Add(name);
   page.Children.Add(top);
   var progress = new System.Windows.Controls.Primitives.UniformGrid { Columns = 3, Margin = new Thickness(0, 3, 0, 13) };
   var stepNames = new[] { "存储位置", "游戏来源", "完成" };
   for (var i = 0; i < stepNames.Length; i++)
   {
    var stepName = new TextBlock { Text = (i < step ? "✓  " : $"{i + 1}  ") + stepNames[i], FontSize = 14,
     FontWeight = i == step ? FontWeights.SemiBold : FontWeights.Normal, Foreground = i <= step ? blue : Foreground,
     HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(3, 7, 3, 7) };
    progress.Children.Add(new Border { Child = stepName, CornerRadius = new CornerRadius(13),
     Background = i == step ? new SolidColorBrush(Color.FromRgb(202, 224, 252)) : Brushes.Transparent });
   }
   page.Children.Add(progress);
   card.Child = page;
   return page;
  }

  void RenderGameSource()
  {
   var page = BeginStep("选择游戏来源", 1);
   page.Children.Add(T("当前数据目录", 14, true));
   page.Children.Add(new TextBox { Text = data, ToolTip = data, IsReadOnly = true, Height = 32, Margin = new Thickness(0, 0, 0, 10) });
   var choices = new List<Border>();
   void PaintChoices()
   {
    for (var i = 0; i < choices.Count; i++) choices[i].BorderBrush = i == selectedSource ? blue : Brushes.Transparent;
   }
   for (var i = 0; i < sources.Length; i++)
   {
    var index = i;
    var row = new DockPanel();
    var radio = new RadioButton { Content = sources[index], GroupName = "FirstRunGameSource", IsChecked = index == selectedSource,
     Width = 130, VerticalAlignment = VerticalAlignment.Center, FontSize = 14, FontWeight = FontWeights.SemiBold };
    radio.Checked += (_, _) => { selectedSource = index; PaintChoices(); };
    row.Children.Add(radio);
    row.Children.Add(new TextBlock { Text = descriptions[index], TextWrapping = TextWrapping.Wrap, FontSize = 12, VerticalAlignment = VerticalAlignment.Center });
    var choice = JavaPreviewPanel(row, 10);
    choices.Add(choice);
    page.Children.Add(choice);
   }
   PaintChoices();
   var hint = T("选择会用于本次引导的下一步。", 12);
   hint.Margin = new Thickness(0, 12, 0, 0);
   page.Children.Add(hint);
   var footer = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 9, 0, 0) };
   footer.Children.Add(B("上一步", () => card.Child = content));
   footer.Children.Add(B("下一步", RenderCompleted, true));
   page.Children.Add(footer);
  }

  void RenderCompleted()
  {
   var page = BeginStep("基础引导已完成", 2);
   var badge = new TextBlock { Text = "✓  游戏来源已选择", FontSize = 15, FontWeight = FontWeights.SemiBold,
    Foreground = Brushes.SeaGreen, HorizontalAlignment = HorizontalAlignment.Center };
   page.Children.Add(new Border { Child = badge, Padding = new Thickness(12, 7, 12, 7), CornerRadius = new CornerRadius(14),
    Background = new SolidColorBrush(Color.FromRgb(218, 241, 229)), Margin = new Thickness(0, 0, 0, 9) });
   foreach (var item in new[] { ("数据目录", data), ("游戏来源", sources[selectedSource]), ("当前实例", library?.Selected?.Name ?? "尚未添加"), ("账号", "尚未登录") })
   {
    var value = new TextBlock { Text = item.Item2, TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = item.Item2, FontSize = 14 };
    page.Children.Add(GlobalGameField(item.Item1, value, null, 36, 109));
   }
   var readiness = T("游戏安装、登录与联机准备可从首页继续。", 13);
   readiness.Margin = new Thickness(0, 10, 0, 3);
   page.Children.Add(readiness);
   var footer = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center };
   footer.Children.Add(B("进入首页", Close, selectedSource == 2));
   footer.Children.Add(B("安装游戏", () => { Close(); ShowInstallWizard(); }, selectedSource == 0));
   footer.Children.Add(B("导入已有游戏", () => { Close(); ShowImport(); }, selectedSource == 1));
   page.Children.Add(footer);
  }
 }
}
