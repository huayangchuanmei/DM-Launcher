using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Media;
using Microsoft.Win32;
namespace DMLauncher;
public partial class MainWindow
{
 void PopulateStorageMigration(StackPanel body,string source,string? targetDraft=null)
 {
  body.Children.Clear();body.Children.Add(JavaText("设置 / 存储 / 迁移确认",12));body.Children.Add(JavaText("迁移数据目录",28,true));body.Children.Add(JavaText("复制到新目录，校验通过后再切换。当前仅为界面预览。",13));
  var paths=new StackPanel();var current=JavaText(source,14);current.TextWrapping=TextWrapping.NoWrap;current.TextTrimming=TextTrimming.CharacterEllipsis;current.ToolTip=source;paths.Children.Add(GlobalGameField("当前目录",current,null,42));
  var target=new TextBox{IsReadOnly=true,Height=34,ToolTip="选择目标目录，仅预览，不创建或写入文件"};AutomationProperties.SetAutomationId(target,"MigrationTargetPreview");var targetHost=new Grid();targetHost.Children.Add(target);var placeholder=new TextBlock{Text="请选择目标目录",FontSize=13,Margin=new Thickness(12,8,0,0),Foreground=new SolidColorBrush(Color.FromRgb(100,119,145)),IsHitTestVisible=false};targetHost.Children.Add(placeholder);var browse=B("更改…",()=>{var picker=new OpenFolderDialog{Title="选择迁移目标（仅预览，不写入）"};if(picker.ShowDialog(this)==true)target.Text=picker.FolderName;});browse.Margin=new Thickness(10,0,0,0);paths.Children.Add(GlobalGameField("目标目录",targetHost,browse,44));body.Children.Add(JavaPreviewPanel(paths,8));
  var sizes=new Grid();for(var i=0;i<3;i++)sizes.ColumnDefinitions.Add(new());var headings=new[]{"需复制","目标可用","所需空间（含预留）"};for(var i=0;i<headings.Length;i++){var cell=new StackPanel{Margin=new Thickness(10,0,0,0)};cell.Children.Add(JavaText(headings[i],14));cell.Children.Add(JavaText(i==1?"未读取":"未统计",19,true));Grid.SetColumn(cell,i);sizes.Children.Add(cell);}body.Children.Add(JavaPreviewPanel(sizes,8));
  var checks=new Grid();checks.ColumnDefinitions.Add(new(){Width=new GridLength(165)});checks.ColumnDefinitions.Add(new());checks.Children.Add(JavaText("迁移前检查",18,true));var list=new StackPanel();foreach(var title in new[]{"游戏运行状态","下载与写入任务状态","目标目录可写性与空目录","源与目标目录关系","空间是否满足迁移要求"}){var row=new Grid{MinHeight=28};row.ColumnDefinitions.Add(new());row.ColumnDefinitions.Add(new(){Width=GridLength.Auto});var label=JavaText(title,13);label.VerticalAlignment=VerticalAlignment.Center;row.Children.Add(label);var state=JavaText("未检查",13);state.VerticalAlignment=VerticalAlignment.Center;Grid.SetColumn(state,1);row.Children.Add(state);list.Children.Add(new Border{Child=row,BorderThickness=new Thickness(0,0,0,1),BorderBrush=new SolidColorBrush(Color.FromRgb(218,229,245))});}Grid.SetColumn(list,1);checks.Children.Add(list);body.Children.Add(JavaPreviewPanel(checks,8));
  var info=new StackPanel();info.Children.Add(JavaText("迁移范围：DM 管理目录中的数据；外部引用实例不会自动纳入。",12));info.Children.Add(JavaText("源目录保留；失败或取消时继续使用原目录，不覆盖目标已有文件。",12));body.Children.Add(JavaPreviewPanel(info,8,true));var note=JavaText("操作尚未开始；选择目标目录不会执行检查或复制。",12);note.Margin=new Thickness(0,12,0,0);body.Children.Add(note);
  if(!string.IsNullOrEmpty(targetDraft)){target.Text=targetDraft;target.ToolTip=targetDraft;placeholder.Visibility=Visibility.Collapsed;}
  target.TextChanged+=(_,_)=>{placeholder.Visibility=target.Text.Length==0?Visibility.Visible:Visibility.Collapsed;target.ToolTip=target.Text.Length==0?"选择迁移目标（仅预览）":target.Text;note.Text="目标已选择，尚未检查；不会创建目录、复制文件或切换配置。";};
  var footer=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,8,0,0)};footer.Children.Add(B("预览迁移进度",()=>PopulateMigrationProgress(body,source,target.Text)));footer.Children.Add(B("取消",()=>PopulateStorageManagement(body,source)));var start=B("开始复制",()=>{},true);start.IsEnabled=false;start.ToolTip="迁移预检查、复制校验、事务切换与恢复尚未接入";ToolTipService.SetShowOnDisabled(start,true);footer.Children.Add(start);body.Children.Add(footer);
 }
}
