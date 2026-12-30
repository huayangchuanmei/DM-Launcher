using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
namespace DMLauncher;
public partial class MainWindow
{
 void PopulateLocalSkin(StackPanel body,LaunchSettingsPreview draft,bool accountOnly=false)
 {
  body.Children.Clear();body.Children.Add(JavaText("设置 / 游戏 / 皮肤",12));body.Children.Add(JavaText("本地身份与皮肤",28,true));body.Children.Add(JavaText(accountOnly?"当前玩家："+CurrentIdentity+" · 本地皮肤预览":"未创建本地身份 · 皮肤来源不改变账号资格或认证状态。",13));var tabs=new StackPanel{Orientation=Orientation.Horizontal};tabs.Children.Add(B("启动行为",()=>PopulateGlobalLaunchSettings(body,draft)));tabs.Children.Add(B("内存",()=>PopulateMemoryAllocation(body,draft)));tabs.Children.Add(B("皮肤",()=>{},true));if(!accountOnly)body.Children.Add(tabs);
  var grid=new Grid();grid.ColumnDefinitions.Add(new(){Width=new GridLength(260)});grid.ColumnDefinitions.Add(new());var preview=new Image{Height=270,Stretch=Stretch.Uniform};var left=new StackPanel();left.Children.Add(JavaText("皮肤纹理预览",18,true));left.Children.Add(preview);left.Children.Add(JavaText("尚未加载 · 非3D角色预览",12));grid.Children.Add(JavaPreviewPanel(left,14));var settings=new StackPanel();settings.Children.Add(JavaText("皮肤来源",18,true));var choices=new List<RadioButton>();var file=new TextBox{IsReadOnly=true,Height=34,Text="尚未选择PNG"};var choose=B("选择图片",()=>{});foreach(var name in new[]{"随机","Steve","Alex","从已验证账号获取","自定义"}){var option=new RadioButton{Content=name,GroupName="LocalSkinSource",IsChecked=name=="自定义",IsEnabled=name=="自定义",Margin=new Thickness(0,5,0,5)};choices.Add(option);settings.Children.Add(option);}settings.Children.Add(file);settings.Children.Add(choose);var model=new ComboBox{ItemsSource=new[]{"经典手臂（预览）","纤细手臂（预览）"},SelectedIndex=0,Height=34,Style=(Style)FindResource("PreviewCombo")};settings.Children.Add(GlobalGameField("模型",model,null,44));settings.Children.Add(JavaText(accountOnly?"玩家名："+CurrentIdentity:"玩家名：未创建，身份未验证",13));var feedback=JavaText("只预览纹理，不上传、不改变游戏或账号。",12);settings.Children.Add(feedback);var right=JavaPreviewPanel(settings,12);right.Margin=new Thickness(12,8,0,0);Grid.SetColumn(right,1);grid.Children.Add(right);body.Children.Add(grid);
  var skinPath=System.IO.Path.Combine(data,"local-skin.png");
  if(System.IO.File.Exists(skinPath))try{var image=new BitmapImage();image.BeginInit();image.CacheOption=BitmapCacheOption.OnLoad;image.UriSource=new Uri(skinPath);image.EndInit();image.Freeze();preview.Source=image;file.Text="已保存的本地皮肤";feedback.Text="本地皮肤已读取；尚未应用到游戏。";}catch(Exception){feedback.Text="已保存的图片无法读取，请重新选择。";}
  var modelPath=System.IO.Path.Combine(data,"local-skin-model.txt");if(System.IO.File.Exists(modelPath))model.SelectedIndex=System.IO.File.ReadAllText(modelPath)=="slim"?1:0;
  choose.Click+=(_,_)=>{var picker=new OpenFileDialog{Filter="PNG皮肤|*.png"};if(picker.ShowDialog(this)!=true)return;try{var info=new System.IO.FileInfo(picker.FileName);if(info.Length>4194304)throw new System.IO.InvalidDataException("文件超过4 MiB。");var bitmap=new BitmapImage();bitmap.BeginInit();bitmap.CacheOption=BitmapCacheOption.OnLoad;bitmap.UriSource=new System.Uri(picker.FileName);bitmap.EndInit();if(bitmap.PixelWidth!=64||(bitmap.PixelHeight!=64&&bitmap.PixelHeight!=32))throw new System.IO.InvalidDataException("仅预览64×64或64×32纹理。");bitmap.Freeze();preview.Source=bitmap;file.Text=System.IO.Path.GetFileName(picker.FileName);feedback.Text="纹理已加载，可以保存到本机；保存后可应用到所选模组游戏。";}catch(System.Exception ex) when(ex is System.IO.IOException or System.IO.FileFormatException or System.NotSupportedException or System.UnauthorizedAccessException){feedback.Text="读取失败，保留原预览："+ex.Message;}};
  body.Children.Add(JavaPreviewPanel(JavaText("游戏内及其他玩家是否可见，需要另行验证；纹理预览不等于皮肤已生效。",12),10,true));var footer=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,14,0,0)};footer.Children.Add(B(accountOnly?"← 返回账号":"取消",()=>{if(accountOnly)OpenAccountMode(LauncherSettings.Active.UseOfflineAccount);else PopulateGlobalLaunchSettings(body,draft);}));var save=B("保存并应用到所选游戏",async ()=>{try{if(preview.Source is not BitmapSource image){feedback.Text="请先选择皮肤图片。";return;}System.IO.Directory.CreateDirectory(data);var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(image));using(var stream=System.IO.File.Create(skinPath+".tmp"))encoder.Save(stream);System.IO.File.Move(skinPath+".tmp",skinPath,true);System.IO.File.WriteAllText(modelPath,model.SelectedIndex==1?"slim":"classic");var offline=LauncherSettings.Active.UseOfflineAccount;
 Wear(CurrentIdentity,offline,skinPath,"本地皮肤",false);
 if(library?.Selected is not { } selected){feedback.Text="已更新我的角色。游戏内应用还需要选择模组实例。";return;}
 var player=OfflineSkinInstall.Player(LauncherSettings.Active.UseOfflineAccount,LauncherSettings.Active.PlayerName,microsoftSession?.Username);
 if(model.SelectedIndex==1){feedback.Text="已更新我的角色；当前游戏应用先支持经典手臂，请切换模型后应用。";return;}
 feedback.Text="正在下载并配置兼容皮肤组件，请稍候…";var profile=OutfitFolder(selected,player,offline);
 var stage=System.IO.Directory.CreateTempSubdirectory("DM-import-");
 try{
  System.IO.File.Copy(skinPath,System.IO.Path.Combine(stage.FullName,"local-skin.png"));
  await OfflineSkinInstall.ApplyAsync(stage.FullName,selected,player);
  System.IO.Directory.CreateDirectory(profile);
  var dest=System.IO.Path.Combine(profile,"local-skin.png");
  System.IO.File.Copy(System.IO.Path.Combine(stage.FullName,"local-skin.png"),dest,true);
  System.IO.File.WriteAllText(dest+".name","本地皮肤");UpdateAccountHeader();
 }finally{stage.Delete(true);}feedback.Text="已应用到："+selected.Name+"。请关闭并重新启动该游戏，在第三人称查看皮肤；仅本机可见。";}catch(Exception ex){feedback.Text="保存失败："+ex.Message;}},true);save.ToolTip="为所选模组实例安装 CustomSkinLoader 并配置本地皮肤，重启游戏后加载";footer.Children.Add(save);body.Children.Add(footer);
 }
}

