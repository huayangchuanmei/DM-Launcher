using System.IO;
using System.Windows;
using System.Windows.Controls;
namespace DMLauncher;

public partial class MainWindow
{
 void ShowComponentLicenses(Window owner)
 {
  var win=new Window{Owner=owner,Title="版本、许可与版权声明",Width=owner.ActualWidth*.94,Height=owner.ActualHeight*.94,WindowStartupLocation=WindowStartupLocation.CenterOwner};
  var list=new StackPanel{Margin=new Thickness(20)};
  win.Content=new ScrollViewer{Content=list,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
  list.Children.Add(T("DM Launcher  "+typeof(MainWindow).Assembly.GetName().Version?.ToString(3),22,true));
  list.Children.Add(T("这是独立开发的第三方启动器，未经 Mojang 或 Microsoft 批准，也与其没有关联。游戏、模组和第三方组件分别适用各自的许可。展开下列条目查看原文。",15));
  void Add(string title,string path){
   var file=Path.Combine(AppContext.BaseDirectory,path);
   if(!File.Exists(file))return;
   var item=new Expander{Header=T(title,16,true),Margin=new Thickness(0,8,0,0)};
   item.Expanded+=(_,_)=>{
    if(item.Content!=null)return;
    try{
     item.Content=new TextBox{Text=File.ReadAllText(file),IsReadOnly=true,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Padding=new Thickness(12),FontSize=14,MaxHeight=320};
    }catch(IOException){item.Content=T("无法读取许可文件");}
     catch(UnauthorizedAccessException){item.Content=T("没有读取许可文件的权限");}
   };
   list.Children.Add(item);
  }
  Add("Terracotta 0.4.2 · burningtnt 及贡献者 · AGPL-3.0-or-later","components/terracotta/LICENSE");
  Add("Terracotta · 版权与来源","components/terracotta/NOTICE.txt");
  Add("Terracotta · 许可例外与项目说明","components/terracotta/README.md");
  Add("EasyTier 2.6.4 · LGPL-3.0","components/easytier/LICENSE");
  Add("EasyTier · 修改与源码说明","components/easytier/BUILD-NOTICE.md");
  Add("EasyTier · GPL-3.0 附文","components/easytier/GPL-3.0.txt");
  Add("ASM · INRIA / France Telecom","components/room-account/ASM-LICENSE.txt");
  Add("CmlLib.Core.Installer.Forge · MIT","licenses/CmlLib.Core.Installer.Forge.txt");
  Add("Optifine.Installer · MIT","licenses/Optifine.Installer.txt");
  foreach(var name in new[]{"SkiaSharp","SkiaSharp.NativeAssets.Win32"})
   Add(name+" 3.119.1","licenses/"+name+".txt");
  win.ShowDialog();
 }
}
