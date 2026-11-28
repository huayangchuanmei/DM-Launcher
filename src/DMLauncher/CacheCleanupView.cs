using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Media;
namespace DMLauncher;
public partial class MainWindow
{
 void PopulateCacheCleanup(StackPanel body,string directory)
 {
  body.Children.Clear();body.Children.Add(JavaText("设置 / 存储 / 缓存清理",12));body.Children.Add(JavaText("清理缓存",28,true));body.Children.Add(JavaText("预览要删除的内容，确认后再清理。当前仅为分类选择预览。",13));
  var summary=JavaText("已选 0 类 · 可释放空间未统计",19,true);body.Children.Add(JavaPreviewPanel(summary,10,true));
  var all=new CheckBox{IsThreeState=true,IsChecked=false,VerticalAlignment=VerticalAlignment.Center,ToolTip="选择或清空前三个预览分类，不包含正在使用的文件"};AutomationProperties.SetAutomationId(all,"CleanupAll");
  var table=new StackPanel();Grid Columns(){var row=new Grid();row.ColumnDefinitions.Add(new(){Width=new GridLength(40)});row.ColumnDefinitions.Add(new(){Width=new GridLength(280)});row.ColumnDefinitions.Add(new(){Width=new GridLength(110)});row.ColumnDefinitions.Add(new());return row;}
  var header=Columns();header.MinHeight=40;header.Children.Add(all);var titles=new[]{"缓存类别","大小","说明"};for(var i=0;i<titles.Length;i++){var label=JavaText(titles[i],15,true);label.VerticalAlignment=VerticalAlignment.Center;Grid.SetColumn(label,i+1);header.Children.Add(label);}table.Children.Add(header);
  var choices=new List<CheckBox>();var categories=new[]{("已完成下载的安装缓存","删除后再次安装可能需要重新下载。"),("过期临时文件","尚未扫描，未检查文件是否正在使用。"),("历史诊断日志","可保留，便于排查问题。"),("正在使用的文件","不可清理；占用检测尚未接入。")};
  for(var i=0;i<categories.Length;i++){var row=Columns();row.MinHeight=40;var check=new CheckBox{IsChecked=false,IsEnabled=i<3,VerticalAlignment=VerticalAlignment.Center};AutomationProperties.SetAutomationId(check,"CleanupCategory"+i);AutomationProperties.SetName(check,categories[i].Item1);choices.Add(check);row.Children.Add(check);var label=JavaText(categories[i].Item1,15,true);label.VerticalAlignment=VerticalAlignment.Center;Grid.SetColumn(label,1);row.Children.Add(label);var size=JavaText("未统计",13);size.VerticalAlignment=VerticalAlignment.Center;Grid.SetColumn(size,2);row.Children.Add(size);var detail=JavaText(categories[i].Item2,12);detail.VerticalAlignment=VerticalAlignment.Center;Grid.SetColumn(detail,3);row.Children.Add(detail);if(i==3)row.Opacity=.5;table.Children.Add(new Border{Child=row,BorderThickness=new Thickness(0,0,0,1),BorderBrush=new SolidColorBrush(Color.FromRgb(218,229,245))});}
  body.Children.Add(JavaPreviewPanel(table,10));var retained=new StackPanel();retained.Children.Add(JavaText("保留内容",17,true));retained.Children.Add(JavaText("游戏实例、存档、模组、资源包和世界备份不在本次清理范围。",13));body.Children.Add(JavaPreviewPanel(retained,10,true));
  var warning=new StackPanel();warning.Children.Add(JavaText("清理前需确认实际文件清单",16,true));warning.Children.Add(JavaText("尚未扫描或生成清理清单；本页选择不会删除任何文件，离开后重置。",12));body.Children.Add(new Border{Child=warning,Padding=new Thickness(12),Margin=new Thickness(0,10,0,0),CornerRadius=new CornerRadius(10),Background=new SolidColorBrush(Color.FromRgb(255,245,227)),BorderBrush=new SolidColorBrush(Color.FromRgb(242,208,159)),BorderThickness=new Thickness(1)});
  var footer=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,12,0,0)};footer.Children.Add(B("返回存储管理",()=>PopulateStorageManagement(body,directory)));var files=B("查看文件清单",()=>{});files.IsEnabled=false;files.ToolTip="文件扫描与清单预览尚未接入";footer.Children.Add(files);var clean=B("清理所选",()=>{},true);clean.IsEnabled=false;clean.ToolTip="扫描、文件占用检测及清理确认尚未接入";footer.Children.Add(clean);body.Children.Add(footer);
  var updating=false;
  void Update(){if(updating)return;updating=true;var count=choices.Take(3).Count(x=>x.IsChecked==true);all.IsChecked=count==0?false:count==3?true:null;summary.Text="已选 "+count+" 类 · 可释放空间未统计";updating=false;}
  foreach(var check in choices.Take(3)){check.Checked+=(_,_)=>Update();check.Unchecked+=(_,_)=>Update();}
  void SetAll(){if(updating)return;updating=true;var selected=all.IsChecked==true;foreach(var check in choices.Take(3))check.IsChecked=selected;updating=false;Update();}
  all.Checked+=(_,_)=>SetAll();all.Unchecked+=(_,_)=>SetAll();all.Indeterminate+=(_,_)=>SetAll();Update();
 }
}
