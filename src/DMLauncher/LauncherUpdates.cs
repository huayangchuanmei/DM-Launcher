using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
namespace DMLauncher;

internal sealed record UpdateInfo(int build,string version,string notes,bool required,long size,string hash,string primary,string backup)
{
 internal static UpdateInfo Read(byte[] bytes){
  using var envelope=JsonDocument.Parse(bytes);
  var payload=envelope.RootElement.GetProperty("data").GetBytesFromBase64();
  using var key=RSA.Create();
  key.ImportSubjectPublicKeyInfo(Convert.FromBase64String("MIIBojANBgkqhkiG9w0BAQEFAAOCAY8AMIIBigKCAYEA2IXrfh5WDdb54o2XdKZ4jjSBUn+/ZU8SPC7tUevjjOQ8Q70ZpoTxnNJsUZ0M/qCe0R3P4Ogc5jgi84pkJs1APdoT4oVOSf+hO4YxMz5SPa2gkhkZ5qQ7ge5V3NTzBw12/gMgu8oHfDNyWBPnya0tS7Zz3Unp53ZjnCYzFT7Is+H5PR1gJJ2+MoKNAZaei4cJDypxJf3hh0v8ljX1VaeQWAQAUf9VF0g9PbL+XhhdzI0Cob5EsQrdFKItAKckS+19rfm3X48S1jyYhVb2Vrnnn7c41NIov8dhFe63mq/UgVkMxDzjSvwdZcvVtjYiNyb9cVPxI6hHxJafzmGtgasA3qmeQ06XNIvLzm7ZEIgkYFfS2OHodUQz6FNOEA3taMGQxacn5GU4Cgt0pyJT6VFybP1Vz6UPNC3obqhXrKsVNnV3FV2jRI7kC0ox2R1BNfBoOuXpvxe1U5D4CSv/E7H4sDEAPeuAWRG4W9KeeScw4DiCNuhgorNPHiFlT3/yFeP9AgMBAAE="),out _);
  if(!key.VerifyData(payload,envelope.RootElement.GetProperty("signature").GetBytesFromBase64(),HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1))throw new InvalidDataException();
  using var json=JsonDocument.Parse(payload);
  return json.RootElement.GetProperty("windows").Deserialize<UpdateInfo>()??throw new InvalidDataException();
 }
}
public partial class MainWindow
{
 const int LauncherBuild=10105;
 const string Feed="https://huayangchuanmei.github.io/DM-Launcher/updates.json";
 static readonly HttpClient UpdateHttp=new(){Timeout=TimeSpan.FromSeconds(15),MaxResponseContentBufferSize=65536};
 bool updateBusy,updateShown;
 int gamesActive;
 DateTime nextCheck;
 string UpdatePref(string file)=>Path.Combine(data,"update-"+file);
 void BeginUpdates(){
  var timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(6)};
  timer.Tick+=(_,_)=>{
   timer.Interval=TimeSpan.FromSeconds(30);
   if(IsActive&&!updateShown&&gamesActive==0&&DateTime.UtcNow>=nextCheck&&!File.Exists(UpdatePref("off")))CheckUpdate(false);
  };
  Closed+=(_,_)=>timer.Stop();
  timer.Start();
 }
 void UpdatePanel(StackPanel p){
  var panel=new StackPanel();
  panel.Children.Add(JavaText("DM Launcher  V1.0.1",20,true));
  var auto=new CheckBox{Content="启动时自动检查更新",IsChecked=!File.Exists(UpdatePref("off")),Margin=new Thickness(0,18,0,16)};
  auto.Click+=(_,_)=>{
   try{
    Directory.CreateDirectory(data);
    if(auto.IsChecked==true)File.Delete(UpdatePref("off"));else File.WriteAllText(UpdatePref("off"),"1");
   }catch(Exception e){auto.IsChecked=!File.Exists(UpdatePref("off"));MessageBox.Show(this,e.Message);}
  };
  panel.Children.Add(auto);
  panel.Children.Add(B("检查更新",()=>CheckUpdate(true),true));
  p.Children.Add(JavaPreviewPanel(panel,16));
 }
 async void CheckUpdate(bool manual){
  if(updateBusy||gamesActive>0){if(manual)MessageBox.Show(this,"请等待更新完成或退出游戏后再试。");return;}
  updateBusy=true;
  if(manual)Status.Text="正在检查更新…";
  try{
   var info=UpdateInfo.Read(await UpdateHttp.GetByteArrayAsync(Feed+"?t="+DateTime.UtcNow.Ticks));
   if(!IsVisible||gamesActive>0||(!manual&&(!IsActive||File.Exists(UpdatePref("off")))))return;
   nextCheck=DateTime.UtcNow.AddHours(4);
   if(info.build<=LauncherBuild){if(manual)MessageBox.Show(this,"V1.0.1 已是最新版本。","软件更新");return;}
   if(!manual&&!info.required&&File.Exists(UpdatePref("skip"))&&File.ReadAllText(UpdatePref("skip"))==info.build.ToString())return;
   updateShown=true;
   var dialog=new Window{Owner=this,Title="DM Launcher · 软件更新",Width=500,SizeToContent=SizeToContent.Height,MaxHeight=550,WindowStartupLocation=WindowStartupLocation.CenterOwner,ResizeMode=ResizeMode.NoResize};
   var content=new StackPanel{Margin=new Thickness(24)};
   dialog.Content=content;
   content.Children.Add(T(info.required?"需要更新":"发现新版本",24,true));
   content.Children.Add(T("V1.0.1 → V"+info.version,17,true));
   content.Children.Add(new ScrollViewer{MaxHeight=210,Content=T(info.notes),VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
   var buttons=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};
   content.Children.Add(buttons);
   if(!info.required)buttons.Children.Add(B("跳过此版本",()=>{Directory.CreateDirectory(data);File.WriteAllText(UpdatePref("skip"),info.build.ToString());dialog.Close();}));
   buttons.Children.Add(B(info.required?"退出启动器":"稍后提醒",dialog.Close));
   buttons.Children.Add(B("立即升级",()=>dialog.DialogResult=true,true));
   if(dialog.ShowDialog()!=true){if(info.required)Close();return;}
   await InstallUpdate(info);
  }catch(Exception){nextCheck=DateTime.UtcNow.AddMinutes(15);if(manual&&IsVisible)MessageBox.Show(this,"无法获取或验证更新信息，请稍后重试。");}
  finally{updateBusy=false;if(manual)Status.Text="DM Launcher · 本地游戏与局域网联机";}
 }
}
