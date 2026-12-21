using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace DMLauncher;
public partial class MainWindow {
 Grid? workspacePage;
 Border? workspaceFooter;
 void SetWorkspaceFooter(UIElement? content){
  if(workspacePage is null)return;
  if(workspaceFooter is not null)workspacePage.Children.Remove(workspaceFooter);
  workspaceFooter=null;if(content is null)return;
  workspaceFooter=new Border{Child=content,Padding=new Thickness(20,12,20,12),Background=new SolidColorBrush(Color.FromRgb(244,248,254)),BorderBrush=new SolidColorBrush(Color.FromRgb(209,223,241)),BorderThickness=new Thickness(0,1,0,0)};
  System.Windows.Automation.AutomationProperties.SetAutomationId(workspaceFooter,"AppearanceFixedFooter");Grid.SetRow(workspaceFooter,1);workspacePage.Children.Add(workspaceFooter);
 }
 void PopulateBackgroundPresets(StackPanel body){
  body.Children.Clear();AddThemeGallery(body);
  var footer=new StackPanel();var status=T("主题点击预览后应用；上传图片仅保存在本机。",12);status.Margin=new Thickness(0,0,0,6);
  var shade=new Slider{Minimum=.25,Maximum=1,Value=LauncherSettings.Load(data).BackgroundOpacity,Width=200,VerticalAlignment=VerticalAlignment.Center};
  var row=new WrapPanel{Margin=new Thickness(0,0,0,8)};var label=T("背景明暗",13);label.Margin=new Thickness(0,0,12,0);label.VerticalAlignment=VerticalAlignment.Center;row.Children.Add(label);row.Children.Add(shade);footer.Children.Add(row);
  shade.ValueChanged+=(_,_)=>Scenery.Opacity=shade.Value;
  var actions=new WrapPanel();
  actions.Children.Add(B("自定义上传图片",()=>{Upload();Show("外观","背景图片");}));
  actions.Children.Add(B("恢复默认背景",()=>{try{var path=System.IO.Path.Combine(data,"arctic-background");if(System.IO.File.Exists(path))System.IO.File.Delete(path);LauncherSettings.Save(data,LauncherSettings.Load(data) with{ThemePreset=""});LoadBackground();Show("外观","背景图片");}catch(Exception ex){status.Text="恢复失败："+ex.Message;}}));
  actions.Children.Add(B("保存设置",()=>{try{LauncherSettings.Save(data,LauncherSettings.Load(data) with{BackgroundOpacity=shade.Value});Status.Text="背景设置已保存。";status.Text="背景设置已保存，下次启动继续使用。";}catch(Exception ex){status.Text="保存失败："+ex.Message;}},true));
  foreach(Button button in actions.Children){button.Height=42;button.MinHeight=42;button.FontSize=14;button.Padding=new Thickness(18,8,18,8);button.Margin=new Thickness(0,0,10,0);}
  footer.Children.Add(actions);footer.Children.Add(status);SetWorkspaceFooter(footer);
 }
}
