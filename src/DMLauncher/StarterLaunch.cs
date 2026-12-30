using System.IO;
using System.Windows;
using System.Windows.Controls;
namespace DMLauncher;
public partial class MainWindow
{
 bool preparingPreset;
 async void StartPreset(){
  if(preparingPreset)return;
  if(library?.Selected is {} selected){ShowLocalGameLaunch(selected);return;}
  preparingPreset=true;
  using var cancel=new CancellationTokenSource();
  var label=T("首次使用，正在下载光影组件…",15);
  label.TextWrapping=TextWrapping.Wrap;
  var content=new StackPanel{Margin=new Thickness(24)};
  content.Children.Add(label);
  content.Children.Add(new ProgressBar{Height=6,IsIndeterminate=true,Margin=new Thickness(0,16,0,16)});
  content.Children.Add(B("取消下载",()=>cancel.Cancel()));
  var dialog=new Window{Owner=this,Title="Fabric 1.21.0 · 光影",Width=460,SizeToContent=SizeToContent.Height,
    WindowStartupLocation=WindowStartupLocation.CenterOwner,Content=content,ResizeMode=ResizeMode.NoResize};
  dialog.Closing+=(_,e)=>{if(preparingPreset){cancel.Cancel();e.Cancel=true;}};
  dialog.Show();IsEnabled=false;
  GameInstance? ready=null;
  try{
   Directory.CreateDirectory(data);
   var path=Path.Combine(data,"starter-1.0.1.mrpack");
   using(var source=Application.GetResourceStream(new Uri("pack://application:,,,/starter.mrpack")).Stream)
   using(var file=File.Create(path))source.CopyTo(file);
   var progress=new Progress<string>(text=>label.Text=text);
   var game=await Task.Run(()=>ModpackInstaller.InstallAsync(data,path,progress,cancel.Token));
   cancel.Token.ThrowIfCancellationRequested();
   var pack=DesktopShaderState.Install(InstancePaths.Game(game),"Low");
   LocalResourceOperations.SelectShader(game,pack);
   library??=new InstanceLibrary(Path.Combine(data,"instances.json"));
   library.Import(game.GameDirectory);
   var item=library.Items.First(x=>x.GameDirectory==game.GameDirectory&&x.VersionId==game.VersionId);
   library.Rename(item.Id,game.Name);library.Select(item.Id);
   ready=library.Selected;
  }catch(OperationCanceledException){Status.Text="已取消下载";}
  catch(Exception error){MessageBox.Show(dialog,error.Message,"首次下载未完成，请重试");}
  finally{preparingPreset=false;IsEnabled=true;dialog.Close();}
  if(ready!=null){Home();ShowLocalGameLaunch(ready);}
 }
}
