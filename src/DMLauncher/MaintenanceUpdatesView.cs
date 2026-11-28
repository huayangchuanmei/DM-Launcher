using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace DMLauncher;
public partial class MainWindow
{
 void PopulateMaintenanceUpdates(StackPanel body,GameInstance? instance)
 {
  body.Children.Clear();body.Children.Add(JavaText("设置 / 诊断 / 维护更新",12));body.Children.Add(JavaText("维护与更新",28,true));body.Children.Add(JavaText("检查启动器版本与本地组件状态。",13));
  var tabs=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,6,0,0)};tabs.Children.Add(B("日志",()=>PopulateDiagnosticLogs(body,instance?.Id)));tabs.Children.Add(B("崩溃记录",()=>PopulateCrashDetails(body,instance)));tabs.Children.Add(B("维护更新",()=>{},true));tabs.Children.Add(B("启动器偏好",()=>PopulateLauncherPreferences(body,instance)));body.Children.Add(tabs);
  var launcher=new StackPanel();var top=new Grid();top.ColumnDefinitions.Add(new(){Width=new GridLength(240)});top.ColumnDefinitions.Add(new());top.ColumnDefinitions.Add(new(){Width=GridLength.Auto});var brand=JavaText("DM 启动器",22,true);brand.VerticalAlignment=VerticalAlignment.Center;top.Children.Add(brand);var version=new StackPanel();version.Children.Add(JavaText("状态：尚未检查",14));version.Children.Add(JavaText("当前版本：开发预览版",14));version.Children.Add(JavaText("更新通道：待配置",14));Grid.SetColumn(version,1);top.Children.Add(version);var update=B("检查更新",()=>{});update.IsEnabled=false;update.ToolTip="正式更新源、版本清单与更新校验尚未接入";update.VerticalAlignment=VerticalAlignment.Center;Grid.SetColumn(update,2);top.Children.Add(update);launcher.Children.Add(top);var source=JavaText("正式更新源尚未配置，当前无法在线检查。",13);source.Margin=new Thickness(0,10,0,0);launcher.Children.Add(source);body.Children.Add(JavaPreviewPanel(launcher,8));
  var components=new StackPanel();components.Children.Add(JavaText("本地组件状态",20,true));Grid Columns(){var row=new Grid{MinHeight=38};row.ColumnDefinitions.Add(new(){Width=new GridLength(260)});row.ColumnDefinitions.Add(new());row.ColumnDefinitions.Add(new(){Width=new GridLength(160)});return row;}
  var header=Columns();var labels=new[]{"项目","状态","操作"};for(var i=0;i<3;i++){var label=JavaText(labels[i],14,true);Grid.SetColumn(label,i);header.Children.Add(label);}header.MinHeight=30;header.Background=new SolidColorBrush(Color.FromArgb(90,173,207,255));components.Children.Add(header);
  void Row(string name,string state,string action,Action callback,bool enabled=true){var row=Columns();var label=JavaText(name,15,true);label.VerticalAlignment=VerticalAlignment.Center;row.Children.Add(label);var value=JavaText(state,13);value.VerticalAlignment=VerticalAlignment.Center;Grid.SetColumn(value,1);row.Children.Add(value);var button=B(action,callback);button.IsEnabled=enabled;button.Height=32;button.Margin=new Thickness(0,2,0,2);if(!enabled)button.ToolTip="配置检查与结果预览尚未接入";Grid.SetColumn(button,2);row.Children.Add(button);components.Children.Add(new Border{Child=row,BorderThickness=new Thickness(0,0,0,1),BorderBrush=new SolidColorBrush(Color.FromRgb(218,229,245))});}
  Row("Java 运行环境","尚未检测", "查看 Java 设置",()=>Show("设置","Java"));Row("联机组件","尚未检测","查看组件",()=>PopulateNetworkComponent(body,()=>PopulateMaintenanceUpdates(body,instance),"返回维护更新"));Row("本地配置","尚未检查","检查配置",()=>{},false);body.Children.Add(JavaPreviewPanel(components,8));
  body.Children.Add(JavaPreviewPanel(JavaText("更新前确认来源、版本与内容，校验后才生效；游戏运行时不自动重启。",12),8,true));body.Children.Add(JavaPreviewPanel(JavaText("配置检查只生成结果；修复前说明变更并征求确认。当前未检查或修改配置。",12),8));
  var footer=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,8,0,0)};var open=B("打开数据目录",()=>{if(!Directory.Exists(data)){Status.Text="数据目录尚不存在，未创建目录。";return;}try{System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(data){UseShellExecute=true});}catch(Exception ex){Status.Text="无法打开数据目录："+ex.Message;}});open.IsEnabled=Directory.Exists(data);open.ToolTip=data;footer.Children.Add(open);footer.Children.Add(B("返回诊断",()=>PopulateDiagnosticLogs(body,instance?.Id)));body.Children.Add(footer);
 }
}
