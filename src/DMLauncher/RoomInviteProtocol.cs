using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using Microsoft.Win32;

namespace DMLauncher;

public partial class MainWindow
{
 void InitializeRoomInviteProtocol()
 {
#if !DM_STORE
  _=System.Threading.Tasks.Task.Run(()=>{
  try
  {
   var executable=Environment.ProcessPath;
   var entry=Path.Combine(AppContext.BaseDirectory,"DMLauncher.exe");
   if(Path.GetFileName(executable)=="DMDesktop.exe" && File.Exists(entry))executable=entry;
   if(!string.IsNullOrWhiteSpace(executable))
   {
    using var protocol=Registry.CurrentUser.CreateSubKey(@"Software\Classes\dmjoin");
    protocol.SetValue("", "URL:DM Launcher room invitation");
    protocol.SetValue("URL Protocol", "");
    using var command=protocol.CreateSubKey(@"shell\open\command");
    command.SetValue("", $"\"{executable}\" \"%1\"");
   }
  }
  catch(Exception ex) when(ex is UnauthorizedAccessException or IOException or System.Security.SecurityException)
  { Dispatcher.BeginInvoke(()=>Status.Text="房间链接关联失败，请手动粘贴 DMJOIN1 邀请。"); }

  });
#endif
  var link=Environment.GetCommandLineArgs().Skip(1).FirstOrDefault(value=>value.StartsWith("dmjoin://",StringComparison.OrdinalIgnoreCase));
  if(link is null)return;
  Dispatcher.BeginInvoke(()=>
  {
   try
   {
    var uri=new Uri(link);
    if(!uri.Scheme.Equals("dmjoin",StringComparison.OrdinalIgnoreCase)||!uri.Host.Equals("invite",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("不是 DM 房间邀请链接。");
    var values=System.Web.HttpUtility.ParseQueryString(uri.Query);
    var invitation=values["invite"]??values["code"];
    if(string.IsNullOrWhiteSpace(invitation)||!invitation.StartsWith("DMJOIN1.",StringComparison.Ordinal))throw new InvalidDataException("链接中没有完整房间邀请。");
    ShowPeerJoin(invitation);
   }
   catch(Exception ex) when(ex is UriFormatException or InvalidDataException or ArgumentException)
   { MessageBox.Show(this,ex.Message,"无法打开房间邀请",MessageBoxButton.OK,MessageBoxImage.Warning); }
  });
 }
}
