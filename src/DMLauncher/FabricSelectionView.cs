using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Media;
namespace DMLauncher;
public partial class MainWindow
{
 void RenderFabricSelection(StackPanel body,InstallPreviewDraft draft)
 {
  body.Children.Clear();body.Children.Add(JavaText("游戏 / 安装游戏 / 选择组件",12));body.Children.Add(JavaText("Fabric 版本选择",28,true));body.Children.Add(JavaText("当前游戏版本：Minecraft "+draft.Version+" · 设计示例",14));
  var steps=new Grid{Margin=new Thickness(0,12,0,12)};var labels=new[]{"1 选择版本","2 选择组件","3 实例配置","4 确认安装"};for(var i=0;i<4;i++){steps.ColumnDefinitions.Add(new());var label=JavaText(labels[i],15,true);label.Foreground=i==1?blue:new SolidColorBrush(Color.FromRgb(90,108,135));var panel=new Border{Child=label,Padding=new Thickness(10,8,8,4),CornerRadius=new CornerRadius(10),Background=i==1?new SolidColorBrush(Color.FromArgb(100,175,209,255)):Brushes.Transparent};Grid.SetColumn(panel,i);steps.Children.Add(panel);}body.Children.Add(steps);
  var vanilla=new RadioButton{Content="原版（不安装加载器） · 不使用模组加载器",IsChecked=draft.Loader=="原版",GroupName="FabricDetailMode",FontSize=17,Margin=new Thickness(4)};body.Children.Add(JavaPreviewPanel(vanilla,12));
  var content=new StackPanel();var fabric=new RadioButton{Content="Fabric · 仅安装加载器，模组稍后按需添加",IsChecked=draft.Loader=="Fabric",GroupName="FabricDetailMode",FontSize=17,Margin=new Thickness(4,0,0,10)};content.Children.Add(fabric);
  var versions=new ComboBox{ItemsSource=new[]{"0.16.9（设计示例）"},SelectedIndex=draft.LoaderVersion=="0.16.9"?0:-1,Height=36,Width=320,HorizontalAlignment=HorizontalAlignment.Left,Style=(Style)FindResource("PreviewCombo"),ToolTip="仅提供设计中的示例版本，不代表在线可安装清单"};AutomationProperties.SetAutomationId(versions,"FabricVersionPreview");content.Children.Add(GlobalGameField("加载器版本",versions,null,54));content.Children.Add(GlobalGameField("游戏版本",JavaText(draft.Version??"未选择",14),null,38));content.Children.Add(GlobalGameField("Java 要求",JavaText("尚未解析",14),null,38));content.Children.Add(GlobalGameField("版本匹配",JavaText("真实兼容性尚未查询或验证",14),null,38));body.Children.Add(JavaPreviewPanel(content,12,true));
  var note=JavaText("本页仅展示设计示例组合；Fabric API 等模组不自动包含在加载器内。",12);body.Children.Add(new Border{Child=note,Padding=new Thickness(10),Margin=new Thickness(0,12,0,0),CornerRadius=new CornerRadius(8),Background=new SolidColorBrush(Color.FromRgb(255,246,230))});var hint=JavaText("更改游戏版本或切换加载器会清空旧版本选择；不会下载或写入文件。",12);hint.Margin=new Thickness(0,12,0,0);body.Children.Add(hint);
  var footer=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,18,0,0)};footer.Children.Add(B("上一步",()=>RenderInstallWizard(body,draft,1)));var next=B("下一步",()=>RenderInstallWizard(body,draft,2),true);footer.Children.Add(next);body.Children.Add(footer);
  void Refresh(){versions.IsEnabled=draft.Loader=="Fabric";next.IsEnabled=draft.Loader=="原版"||draft.LoaderVersion!=null;}
  vanilla.Checked+=(_,_)=>{draft.Loader="原版";draft.LoaderVersion=null;versions.SelectedIndex=-1;Refresh();};fabric.Checked+=(_,_)=>{draft.Loader="Fabric";Refresh();};versions.SelectionChanged+=(_,_)=>{draft.LoaderVersion=versions.SelectedIndex==0?"0.16.9":null;Refresh();};Refresh();
 }
}
