using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Controls;
namespace DMLauncher;
public partial class MainWindow
{
 async Task InstallUpdate(UpdateInfo info){
  var progress=new ProgressBar{Height=9,Maximum=info.size};
  var label=T("正在下载更新…");
  var box=new StackPanel{Margin=new Thickness(24)};box.Children.Add(label);box.Children.Add(progress);
  var loading=new Window{Owner=this,Title="DM Launcher",Width=420,Height=145,WindowStartupLocation=WindowStartupLocation.CenterOwner,Content=box,ResizeMode=ResizeMode.NoResize};
  loading.Closing+=(_,e)=>e.Cancel=updateBusy;
  IsEnabled=false;
  try{
   loading.Show();
   var dir=Directory.CreateTempSubdirectory("dm-update-").FullName;
   var zip=Path.Combine(dir,"update.zip");
   bool valid=false;
   foreach(var url in new[]{info.primary,info.backup}){
    try{
     if(new Uri(url).Scheme!="https")continue;
     label.Text=url==info.primary?"正在下载更新…":"正在通过备用线路下载…";
     using var timeout=new CancellationTokenSource(TimeSpan.FromMinutes(15));
     using var response=await UpdateHttp.GetAsync(url,HttpCompletionOption.ResponseHeadersRead,timeout.Token);
     response.EnsureSuccessStatusCode();
     using var input=await response.Content.ReadAsStreamAsync(timeout.Token);
     using var output=File.Create(zip);
     using var sha=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
     byte[] buf=new byte[131072];int count;progress.Value=0;
     while((count=await input.ReadAsync(buf,timeout.Token))>0){
      if(output.Position+count>info.size)throw new InvalidDataException();
      sha.AppendData(buf,0,count);await output.WriteAsync(buf.AsMemory(0,count),timeout.Token);progress.Value=output.Position;
     }
     if(output.Position==info.size&&Convert.ToHexStringLower(sha.GetHashAndReset())==info.hash){valid=true;break;}
    }catch(Exception ex)when(ex is IOException or HttpRequestException or OperationCanceledException){}
   }
   if(!valid){File.Delete(zip);throw new IOException("两条线路均未通过下载校验。");}
   var helper=Path.Combine(dir,"ApplyUpdate.exe");
   File.Copy(Path.Combine(AppContext.BaseDirectory,"ApplyUpdate.exe"),helper);
   Process.Start(new ProcessStartInfo(helper){UseShellExecute=false,WorkingDirectory=dir,ArgumentList={Environment.ProcessId.ToString(),AppContext.BaseDirectory,zip,info.hash}});
  }catch(Exception e){MessageBox.Show(loading,"升级失败："+e.Message);if(!info.required)return;}
  finally{updateBusy=false;loading.Close();IsEnabled=true;}
  Close();
 }
}
