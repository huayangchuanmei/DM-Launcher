using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace DMLauncher;

public partial class MainWindow
{
 void PopulateAdvancedLaunch(StackPanel body,LaunchSettingsPreview draft)=>PopulateSavedAdvanced(body,null);

 void PopulateSavedAdvanced(StackPanel body,GameInstance? instance)
 {
  body.Children.Clear();body.Children.Add(T("高级启动设置",28,true));
  var options=LauncherSettings.Load(data,instance?.Id);
  body.Children.Add(T("参数每行一项，包含空格的一行作为一个参数传递。",13));
  TextBox Editor(string title,string value)
  {
   body.Children.Add(T(title,15,true));
   var field=new TextBox{Text=value,AcceptsReturn=true,MinHeight=64,MaxLength=16384,TextWrapping=TextWrapping.Wrap};
   body.Children.Add(field);return field;
  }
  var jvm=Editor("额外 JVM 参数",options.ExtraJvmArguments);
  var game=Editor("额外游戏参数",options.ExtraGameArguments);
  var enabled=new CheckBox{Content="启用启动前任务",IsChecked=options.BeforeLaunchEnabled,Margin=new Thickness(0,16,0,12)};body.Children.Add(enabled);
  var executable=new TextBox{Text=options.BeforeLaunchExecutable,Height=36};body.Children.Add(executable);
  body.Children.Add(B("选择本机 EXE",()=>{var picker=new OpenFileDialog{Filter="程序|*.exe"};if(picker.ShowDialog(this)==true)executable.Text=picker.FileName;}));
  var args=Editor("任务参数，每行一项",options.BeforeLaunchArguments);
  body.Children.Add(T("等待上限，1–600 秒",13));
  var timeout=new TextBox{Text=options.BeforeLaunchTimeout.ToString(),Height=36};body.Children.Add(timeout);
  var feedback=T("",13);body.Children.Add(feedback);
  body.Children.Add(B("保存设置",()=>{
   try
   {
    if(!int.TryParse(timeout.Text,out var seconds))throw new InvalidDataException("等待上限需为整数。");
    LauncherSettings.Save(data,options with{ExtraJvmArguments=jvm.Text,ExtraGameArguments=game.Text,BeforeLaunchEnabled=enabled.IsChecked==true,BeforeLaunchExecutable=executable.Text.Trim(),BeforeLaunchArguments=args.Text,BeforeLaunchTimeout=seconds},instance?.Id);
    feedback.Text="已保存，下次启动生效。";
   }
   catch(Exception ex) when(ex is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException){feedback.Text=ex.Message;}
  },true));
  body.Children.Add(B("返回启动设置",()=>PopulateSavedLaunchSettings(body,instance)));
 }
}
