using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Media;
using System.Windows.Data;
using Microsoft.Win32;
namespace DMLauncher;
public partial class MainWindow
{
 void PopulateJavaOverride(StackPanel body,GameInstance instance)
 {
  body.Children.Clear();body.Children.Add(JavaText("设置 / Java / 实例覆盖",12));body.Children.Add(JavaText("为实例指定 Java",28,true));body.Children.Add(JavaText("仅预览当前实例的选择，不影响其他实例；离开页面后重置。",13));
  var target=new Grid();target.ColumnDefinitions.Add(new(){Width=new GridLength(3,GridUnitType.Star)});target.ColumnDefinitions.Add(new(){Width=new GridLength(2,GridUnitType.Star)});var identity=new StackPanel();identity.Children.Add(JavaText("目标实例",13));var name=JavaText(instance.Name,17,true);name.TextWrapping=TextWrapping.NoWrap;name.TextTrimming=TextTrimming.CharacterEllipsis;name.ToolTip=instance.Name;AutomationProperties.SetAutomationId(name,"JavaOverrideTarget");identity.Children.Add(name);var version=JavaText(instance.Version+" / "+instance.Loader,12);version.TextWrapping=TextWrapping.NoWrap;version.TextTrimming=TextTrimming.CharacterEllipsis;identity.Children.Add(version);target.Children.Add(identity);var required=new StackPanel{Margin=new Thickness(18,0,0,0)};required.Children.Add(JavaText("要求",13));required.Children.Add(JavaText("尚未解析 Java 要求",15,true));Grid.SetColumn(required,1);target.Children.Add(required);body.Children.Add(JavaPreviewPanel(target,14,true));
  var modes=new StackPanel{Orientation=Orientation.Horizontal};var auto=new RadioButton{Content="自动匹配",GroupName="JavaOverrideMode",Margin=new Thickness(0,0,24,0),VerticalAlignment=VerticalAlignment.Center};var manual=new RadioButton{Content="手动指定",GroupName="JavaOverrideMode",IsChecked=true,VerticalAlignment=VerticalAlignment.Center};auto.Margin=new Thickness(0);foreach(var option in new[]{auto,manual}){option.Width=150;option.Height=36;option.Template=JavaModeTemplate();}modes.Children.Add(auto);modes.Children.Add(manual);body.Children.Add(GlobalGameField("模式",new Border{Child=modes,HorizontalAlignment=HorizontalAlignment.Left,CornerRadius=new CornerRadius(8),BorderThickness=new Thickness(1),BorderBrush=new SolidColorBrush(Color.FromRgb(190,211,240)),Padding=new Thickness(2)}));
  var path=new TextBox{Height=36,ToolTip="Java可执行文件路径草稿，未执行、未校验、未保存"};AutomationProperties.SetAutomationId(path,"JavaOverridePath");var browse=B("浏览…",()=>{var picker=new OpenFileDialog{Title="选择 Java 可执行文件（仅预览）",Filter="Java可执行文件|javaw.exe;java.exe|可执行文件|*.exe",CheckFileExists=true};if(picker.ShowDialog(this)==true)path.Text=picker.FileName;});browse.Margin=new Thickness(12,0,0,0);body.Children.Add(GlobalGameField("Java可执行文件",path,browse,72));
  var checkRow=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(160,10,0,6)};var check=B("检测所选 Java",()=>{});check.IsEnabled=false;check.ToolTip="Java执行与版本架构校验尚未接入";checkRow.Children.Add(check);var state=JavaText("尚未检测",13);state.VerticalAlignment=VerticalAlignment.Center;state.Margin=new Thickness(16,0,0,0);checkRow.Children.Add(state);body.Children.Add(checkRow);
  var warning=new StackPanel();warning.Children.Add(JavaText("待校验",18,true));warning.Children.Add(JavaText("尚未验证文件、版本与架构，不能据此判断是否兼容。",13));body.Children.Add(JavaPreviewPanel(warning,14));var note=JavaText("通过校验后才能保存。当前为界面预览，不会运行所选文件或更改实例。",12);note.Margin=new Thickness(0,18,0,0);body.Children.Add(note);
  var footer=new Grid{Margin=new Thickness(0,28,0,0)};footer.ColumnDefinitions.Add(new());footer.ColumnDefinitions.Add(new(){Width=GridLength.Auto});footer.ColumnDefinitions.Add(new(){Width=GridLength.Auto});var restore=B("恢复自动匹配",()=>{path.Text="";auto.IsChecked=true;});restore.HorizontalAlignment=HorizontalAlignment.Left;footer.Children.Add(restore);var cancel=B("取消",()=>PopulateJavaManagement(body,instance.Id));Grid.SetColumn(cancel,1);footer.Children.Add(cancel);var save=B("保存实例设置",()=>{},true);save.IsEnabled=false;save.ToolTip="Java校验和实例设置持久化尚未接入";Grid.SetColumn(save,2);footer.Children.Add(save);body.Children.Add(footer);
  void Refresh(){path.IsEnabled=manual.IsChecked==true;browse.IsEnabled=path.IsEnabled;state.Text=path.IsEnabled?"尚未检测":"自动匹配 · 仅预览，未保存";}
  auto.Checked+=(_,_)=>Refresh();manual.Checked+=(_,_)=>Refresh();path.TextChanged+=(_,_)=>{state.Text="路径已修改 · 尚未检测";};Refresh();
 }
 ControlTemplate JavaModeTemplate()
 {
  var border=new FrameworkElementFactory(typeof(Border),"Mode");border.SetValue(Border.CornerRadiusProperty,new CornerRadius(6));border.SetValue(Border.BackgroundProperty,Brushes.Transparent);
  var text=new FrameworkElementFactory(typeof(ContentPresenter));text.SetBinding(ContentPresenter.ContentProperty,new Binding("Content"){RelativeSource=new RelativeSource(RelativeSourceMode.TemplatedParent)});text.SetValue(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Center);text.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);border.AppendChild(text);
  var template=new ControlTemplate(typeof(RadioButton)){VisualTree=border};var selected=new Trigger{Property=RadioButton.IsCheckedProperty,Value=true};selected.Setters.Add(new Setter(Border.BackgroundProperty,blue,"Mode"));selected.Setters.Add(new Setter(Control.ForegroundProperty,Brushes.White));template.Triggers.Add(selected);var focus=new Trigger{Property=UIElement.IsKeyboardFocusedProperty,Value=true};focus.Setters.Add(new Setter(Border.BorderThicknessProperty,new Thickness(2),"Mode"));focus.Setters.Add(new Setter(Border.BorderBrushProperty,Brushes.DeepSkyBlue,"Mode"));template.Triggers.Add(focus);return template;
 }

}
