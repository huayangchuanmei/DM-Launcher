using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
namespace DMLauncher;
public partial class MainWindow {
 void ShowGameExport(GameInstance instance){
  StyleHeader("游戏管理");var (rail,body)=Workspace();rail.Children.Add(B("← 返回游戏管理",GameManager));body.Children.Add(T("导出游戏整合包",28,true));body.Children.Add(T(instance.Name+" · "+instance.Version+" · "+instance.Loader,15));
  var name=new TextBox{Text=instance.Name};var version=new TextBox{Text="1.0.0"};body.Children.Add(FormRow("整合包名称",name));body.Children.Add(FormRow("整合包版本",version));body.Children.Add(T("导出内容",20,true));
  var choices=new List<(CheckBox Box,string[] Paths)>();
  void Choice(string label,bool value,params string[] paths){var box=new CheckBox{Content=label,IsChecked=value,FontSize=16,Margin=new Thickness(0,8,0,8)};body.Children.Add(box);choices.Add((box,paths));}
  Choice("Mod 模组",true,"mods");Choice("Mod 配置",true,"config","defaultconfigs");Choice("资源包",true,"resourcepacks");Choice("光影包与设置",true,"shaderpacks","optionsshaders.txt");Choice("游戏设置（键位、声音、视频）",true,"options.txt","optionsof.txt");Choice("单人游戏存档",false,"saves");Choice("截图",false,"screenshots");Choice("多人服务器列表",false,"servers.dat");
  body.Children.Add(T("格式：MRPACK，可通过本软件的整合包导入还原。游戏核心和加载器按清单重新下载；模组等勾选文件直接打包。不会打包账号凭据或Java。存档和服务器列表可能包含个人信息，请自行选择。当前支持原版、Fabric、Forge、NeoForge。",13));
  var status=T("请选择内容后开始导出。",14);body.Children.Add(status);CancellationTokenSource? active=null;
  var actions=new WrapPanel();Button? start=null;var cancel=B("取消导出",()=>active?.Cancel());cancel.IsEnabled=false;
  start=B("开始导出",async ()=>{
   if(active is not null)return;
   if(GameRepairGuard.ActiveGames(new[]{InstancePaths.Game(instance)}).Count>0){status.Text="请先正常关闭该游戏，避免导出未保存或正在修改的文件。";return;}
   var picker=new SaveFileDialog{Filter="Modrinth整合包|*.mrpack",FileName="game-export.mrpack",DefaultExt=".mrpack"};if(picker.ShowDialog(this)!=true)return;
   var packName=name.Text.Trim();var packVersion=version.Text.Trim();var selected=choices.Where(x=>x.Box.IsChecked==true).SelectMany(x=>x.Paths).ToArray();
   using var operation=new CancellationTokenSource();active=operation;start!.IsEnabled=false;cancel.IsEnabled=true;
   try{var progress=new Progress<string>(message=>status.Text=message);await Task.Run(async()=>{var snapshot=await RoomEnvironment.ReadSnapshotAsync(instance,operation.Token,false);await GameExport.WriteAsync(InstancePaths.Game(instance),snapshot.Profile,packName,packVersion,picker.FileName,selected,progress,operation.Token);});status.Text="导出完成："+picker.FileName;}
   catch(OperationCanceledException){status.Text="已取消导出，未生成不完整的整合包。";}catch(Exception ex){status.Text="导出失败："+ex.Message;}finally{active=null;start.IsEnabled=true;cancel.IsEnabled=false;}
  },true);actions.Children.Add(start);actions.Children.Add(cancel);SetWorkspaceFooter(actions);
 }
}
