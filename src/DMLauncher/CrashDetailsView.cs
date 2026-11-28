using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace DMLauncher;
public partial class MainWindow
{
 void PopulateCrashDetails(StackPanel body,GameInstance? instance)
 {
  body.Children.Clear();body.Children.Add(JavaText("设置 / 诊断 / 崩溃记录",12));body.Children.Add(JavaText("异常退出排查",28,true));body.Children.Add(JavaText("尚未读取异常退出记录；查看完整线索后再决定下一步。",13));
  var tabs=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,4,0,0)};tabs.Children.Add(B("日志",()=>PopulateDiagnosticLogs(body,instance?.Id)));tabs.Children.Add(B("崩溃记录",()=>{},true));var maintenance=B("维护更新",()=>PopulateMaintenanceUpdates(body,instance));tabs.Children.Add(maintenance);body.Children.Add(tabs);
  var summary=new Grid();summary.ColumnDefinitions.Add(new());summary.ColumnDefinitions.Add(new(){Width=new GridLength(155)});summary.ColumnDefinitions.Add(new(){Width=new GridLength(150)});var name=JavaText(instance is null?"尚未选择实例":instance.Name,17,true);name.TextTrimming=TextTrimming.CharacterEllipsis;name.TextWrapping=TextWrapping.NoWrap;name.ToolTip=instance?.Name;summary.Children.Add(name);var code=JavaText("退出码 · 未读取",14);Grid.SetColumn(code,1);summary.Children.Add(code);var status=JavaText("状态 · 未分析",14);Grid.SetColumn(status,2);summary.Children.Add(status);body.Children.Add(JavaPreviewPanel(summary,8,true));
  var environment=JavaText(instance is null?"游戏环境未选择 · Java 未读取":"游戏 "+instance.Version+" / "+instance.Loader+" · Java 未读取",14);environment.TextWrapping=TextWrapping.NoWrap;environment.TextTrimming=TextTrimming.CharacterEllipsis;environment.ToolTip=environment.Text;body.Children.Add(JavaPreviewPanel(environment,8));var heading=JavaText("排查线索",21,true);heading.Margin=new Thickness(0,6,0,4);body.Children.Add(heading);
  var clues=new StackPanel();foreach(var clue in new[]{("Java 版本","未检查"),("模组依赖","未检查"),("完整启动日志","未读取")}){var row=new Grid{MinHeight=30};row.ColumnDefinitions.Add(new(){Width=new GridLength(220)});row.ColumnDefinitions.Add(new());row.Children.Add(JavaText(clue.Item1,16,true));var state=JavaText(clue.Item2,14);Grid.SetColumn(state,1);row.Children.Add(state);clues.Children.Add(new Border{Child=row,BorderThickness=new Thickness(0,0,0,1),BorderBrush=new SolidColorBrush(Color.FromRgb(218,229,245))});}body.Children.Add(JavaPreviewPanel(clues,8));
  body.Children.Add(JavaPreviewPanel(JavaText("退出码不能单独确定原因。不会自动禁用模组或修改存档。",13),8,true));var stepsTitle=JavaText("建议步骤",21,true);stepsTitle.Margin=new Thickness(0,6,0,4);body.Children.Add(stepsTitle);var steps=new Grid();for(var i=0;i<3;i++)steps.ColumnDefinitions.Add(new());var suggestions=new[]{"① 查看完整启动日志","② 核对近期模组与依赖","③ 调整后由你重新启动"};for(var i=0;i<3;i++){var label=JavaText(suggestions[i],13,true);label.Margin=new Thickness(8,0,0,0);Grid.SetColumn(label,i);steps.Children.Add(label);}body.Children.Add(JavaPreviewPanel(steps,8));
  var note=JavaText("报告仅在确认后导出，不自动上传；当前未读取记录、未生成报告。",12);note.Margin=new Thickness(0,8,0,0);body.Children.Add(note);var footer=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,8,0,0)};footer.Children.Add(B("返回日志列表",()=>PopulateDiagnosticLogs(body,instance?.Id)));foreach(var title in new[]{"查看启动日志","预览脱敏报告"}){var button=B(title,()=>{},title=="查看启动日志");button.IsEnabled=false;button.ToolTip="异常退出记录、日志关联及脱敏尚未接入";footer.Children.Add(button);}body.Children.Add(footer);
 }
}
