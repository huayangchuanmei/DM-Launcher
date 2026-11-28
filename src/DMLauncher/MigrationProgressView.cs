using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace DMLauncher;
public partial class MainWindow
{
 void PopulateMigrationProgress(StackPanel body,string source,string target)
 {
  body.Children.Clear();body.Children.Add(JavaText("设置 / 存储 / 迁移进度",12));body.Children.Add(JavaText("迁移进度预览",28,true));body.Children.Add(JavaText("任务尚未创建，当前仍使用原目录。",13));
  var phases=new Grid();for(var i=0;i<3;i++)phases.ColumnDefinitions.Add(new());var names=new[]{"① 复制","② 校验","③ 切换目录"};for(var i=0;i<3;i++){var phase=new StackPanel{Margin=new Thickness(12,0,0,0)};phase.Children.Add(JavaText(names[i],19,true));phase.Children.Add(JavaText("未开始",13));Grid.SetColumn(phase,i);phases.Children.Add(phase);}body.Children.Add(JavaPreviewPanel(phases,8));
  var paths=new Grid();paths.ColumnDefinitions.Add(new());paths.ColumnDefinitions.Add(new());for(var i=0;i<2;i++){var path=new StackPanel{Margin=new Thickness(i==0?0:16,0,0,0)};path.Children.Add(JavaText(i==0?"源目录":"目标目录",13,true));var value=JavaText(i==0?source:string.IsNullOrEmpty(target)?"尚未选择":target,13);value.TextTrimming=TextTrimming.CharacterEllipsis;value.TextWrapping=TextWrapping.NoWrap;value.ToolTip=value.Text;path.Children.Add(value);Grid.SetColumn(path,i);paths.Children.Add(path);}body.Children.Add(JavaPreviewPanel(paths,8));
  var meters=new StackPanel();foreach(var label in new[]{"校验进度","复制进度"}){var row=new Grid{Margin=new Thickness(0,4,0,4)};row.ColumnDefinitions.Add(new(){Width=new GridLength(165)});row.ColumnDefinitions.Add(new());var title=JavaText(label,18,true);title.VerticalAlignment=VerticalAlignment.Center;row.Children.Add(title);var meter=new StackPanel();meter.Children.Add(JavaText("尚未开始 · 总量未统计",14));meter.Children.Add(new ProgressBar{Background=new SolidColorBrush(Color.FromRgb(214,228,248)),Foreground=blue,BorderThickness=new Thickness(0),Height=6,Minimum=0,Maximum=100,Value=0,IsIndeterminate=false,Margin=new Thickness(0,3,0,3)});Grid.SetColumn(meter,1);row.Children.Add(meter);meters.Children.Add(row);}body.Children.Add(JavaPreviewPanel(meters,10));
  var states=new StackPanel();foreach(var state in new[]{("原目录","继续使用，未改动"),("新目录","尚未启用"),("下载与写入任务","状态未检测，未执行暂停")}){var row=new Grid{MinHeight=30};row.ColumnDefinitions.Add(new(){Width=new GridLength(200)});row.ColumnDefinitions.Add(new());row.Children.Add(JavaText(state.Item1,14,true));var value=JavaText(state.Item2,13);Grid.SetColumn(value,1);row.Children.Add(value);states.Children.Add(row);}body.Children.Add(JavaPreviewPanel(states,8));
  var info=JavaText("实际迁移时，取消后继续使用原目录；已复制内容保留待清理，不自动删除源文件。",12);body.Children.Add(JavaPreviewPanel(info,10,true));var note=JavaText("本页仅展示流程结构，不复制、不校验、不暂停任务或切换目录。",12);note.Margin=new Thickness(0,12,0,0);body.Children.Add(note);
  var footer=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,8,0,0)};footer.Children.Add(B("返回迁移确认",()=>PopulateStorageMigration(body,source,target)));footer.Children.Add(B("查看任务详情",()=>PopulateMigrationTaskPreview(body,source,target)));foreach(var label in new[]{"安全取消","切换目录"}){var action=B(label,()=>{});action.IsEnabled=false;action.ToolTip="没有正在执行的迁移任务，实际迁移流程尚未接入";footer.Children.Add(action);}body.Children.Add(footer);
 }
 void PopulateMigrationTaskPreview(StackPanel body,string source,string target)
 {
  body.Children.Clear();body.Children.Add(JavaText("设置 / 存储 / 迁移进度 / 任务详情",12));body.Children.Add(JavaText("迁移任务详情",28,true));body.Children.Add(JavaText("流程预览 · 尚未创建实际任务或读取任务日志。",13));var details=new StackPanel();foreach(var line in new[]{"任务：未创建","复制：未开始","校验：未开始","目录切换：未开始","文件数量 / 总量：未统计","当前文件：无","错误记录：尚无检测结果"}){var item=JavaText(line,14);item.Margin=new Thickness(0,0,0,12);details.Children.Add(item);}body.Children.Add(JavaPreviewPanel(details,14));body.Children.Add(JavaText("原目录保持使用；本预览没有生成文件或更改配置。",13));var actions=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,20,0,0)};actions.Children.Add(B("返回迁移确认",()=>PopulateStorageMigration(body,source,target)));actions.Children.Add(B("返回进度预览",()=>PopulateMigrationProgress(body,source,target)));body.Children.Add(actions);
 }
}
