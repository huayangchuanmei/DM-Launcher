using System.Windows;
namespace DMLauncher;
public partial class MainWindow
{
 async Task<bool> ConfirmRoomModTransfer(IReadOnlyList<RoomModFile> missing,CancellationToken token)
 {
  token.ThrowIfCancellationRequested();
  return await Dispatcher.InvokeAsync(()=>
  {
   if(token.IsCancellationRequested||!IsVisible)return false;
   var names=string.Join("\n",missing.Take(15).Select(m=>m.Name));
   if(missing.Count>15)names+=$"\n另有 {missing.Count-15} 个文件。";
   return MessageBox.Show(this,$"以下 {missing.Count} 个 Mod 的资源平台下载尚未完成（可能下载缓慢、连接失败或没有对应文件）：\n\n"+names+"\n\n是否改从房主获取？这会占用房主上传带宽，速度取决于实际直连或中转线路。\n选择“否”不启用房主传输；平台任务仍在运行时继续等待，已失败时保留缓存并停止匹配。","选择 Mod 获取方式",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes;
  });
 }
}
