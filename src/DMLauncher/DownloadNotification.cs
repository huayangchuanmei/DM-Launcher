using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
namespace DMLauncher;
public partial class MainWindow
{
 Border? downloadNotice;
 DispatcherTimer? noticeTimer;
 void ShowDownloadComplete(string name,string destination)
 {
  Status.Text="下载完成："+destination;
  noticeTimer?.Stop();if(downloadNotice is not null)Root.Children.Remove(downloadNotice);
  var content=new StackPanel();content.Children.Add(new TextBlock{Text="✓ 下载完成",FontSize=18,FontWeight=FontWeights.SemiBold,Foreground=Brushes.White});content.Children.Add(new TextBlock{Text=name,FontSize=14,TextWrapping=TextWrapping.Wrap,Foreground=Brushes.White,Margin=new Thickness(0,8,0,0)});
  downloadNotice=new Border{Child=content,Background=new SolidColorBrush(Color.FromRgb(25,119,74)),CornerRadius=new CornerRadius(10),Padding=new Thickness(18),Margin=new Thickness(24,0,24,44),MaxWidth=460,HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Bottom,IsHitTestVisible=false};
  System.Windows.Automation.AutomationProperties.SetAutomationId(downloadNotice,"DownloadCompleteNotification");Panel.SetZIndex(downloadNotice,100);Root.Children.Add(downloadNotice);Reveal(downloadNotice);
  noticeTimer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(8)};noticeTimer.Tick+=(_,_)=>{noticeTimer.Stop();if(downloadNotice is not null){Root.Children.Remove(downloadNotice);downloadNotice=null;}};noticeTimer.Start();
 }
}
