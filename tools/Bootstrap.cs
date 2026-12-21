using System;
using System.IO;
using System.Reflection;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
[assembly: AssemblyVersion("1.0.1.2")]
[assembly: AssemblyInformationalVersion("1.0.1")]
[assembly: AssemblyProduct("DM Launcher")]
[assembly: AssemblyTitle("DM Launcher")]
static class Bootstrap {
 [STAThread] static void Main(){
  var path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"DMDesktop.exe");
  var cmd=Environment.CommandLine;
  int end=cmd.StartsWith("\"")?cmd.IndexOf('"',1):cmd.IndexOfAny(new[]{' ','\t'});
  string args=end<0?"":cmd.Substring(end+1);
  using(var form=new Form {FormBorderStyle=FormBorderStyle.None,StartPosition=FormStartPosition.CenterScreen,
    ClientSize=new Size(224,150),BackColor=Color.White,ShowInTaskbar=false,Text="DM Launcher"})
  using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("dm.ico"))
  using(var logo=new Icon(stream,80,80))
  using(var timer=new Timer {Interval=50}){
   form.Paint+=(s,e)=>{
    e.Graphics.DrawIcon(logo,new Rectangle(72,18,80,80));
    TextRenderer.DrawText(e.Graphics,"DM Launcher 正在启动…",SystemFonts.MessageBoxFont,new Rectangle(0,106,224,30),Color.MidnightBlue,TextFormatFlags.HorizontalCenter);
   };
   form.Show();form.Update();
   try {
    using(var child=Process.Start(new ProcessStartInfo(path,args){UseShellExecute=false})){
     var clock=Stopwatch.StartNew();
     timer.Tick+=(s,e)=>{
      child.Refresh();
      if(child.HasExited||child.MainWindowHandle!=IntPtr.Zero||clock.ElapsedMilliseconds>15000)form.Close();
     };
     timer.Start();
     Application.Run(form);
    }
   }catch(Exception ex){MessageBox.Show("无法启动 DM Launcher，请检查安装目录是否完整。\n"+ex.Message);}
  }
 }
}
