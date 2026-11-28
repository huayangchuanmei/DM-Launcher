using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace DMLauncher;

public partial class MainWindow
{
 string connectionReport="尚未执行连接检测。";
 void PopulateConnectionDiagnostics(StackPanel body)
 {
  body.Children.Clear();body.Children.Add(T("连接诊断",28,true));
  var status=T("点击检测，检查当前房间的游戏端口和本机账号状态。",15);body.Children.Add(status);
  var details=T(connectionReport,14);body.Children.Add(details);
  var run=B("检测当前连接",()=>{},true);body.Children.Add(run);
  CancellationTokenSource? active=null;
  status.Unloaded+=(_,_)=>active?.Cancel();
  run.Click+=async(_,_)=>{
   if(active is not null)return;
   using var operation=new CancellationTokenSource(TimeSpan.FromSeconds(15));active=operation;run.IsEnabled=false;
   try
   {
    var lines=new List<string>{"检测时间 "+DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm:ss zzz")};
    lines.Add(microsoftSession is null?"账号会话 尚未在本次运行中验证":"账号会话 已取得微软游戏会话");
    if(peerRoomOperation is not null)
    {
     lines.Add("联机组件 正在运行");
     lines.Add("链路状态 "+peerRoomDetail);
    }
    var endpoint=hostedLanRoom is {} host?new IPEndPoint(IPAddress.Loopback,host.GamePort):locatedLanRoom?.Endpoint;
    if(endpoint is not null)
    {
     var watch=System.Diagnostics.Stopwatch.StartNew();
     var result=await LanWorldDiscovery.ProbeAsync(endpoint,operation.Token);
     lines.Add("游戏端口 "+result);
     lines.Add("端口检测耗时 "+watch.ElapsedMilliseconds+" ms");
     lines.Add("TCP 端口检测通过后，游戏仍会单独验证账号、版本和模组。");
    }
    else lines.Add("局域网房间 当前没有可检测的房间地址");
    lines.Add("房间号服务 "+(string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("DM_ROOM_DIRECTORY_URL")??LauncherSettings.Active.RoomDirectoryUrl)?"未配置":"已配置，服务可用性需实际建房验证"));
    operation.Token.ThrowIfCancellationRequested();
    connectionReport=RedactDiagnostic(string.Join(Environment.NewLine,lines));
    details.Text=connectionReport;status.Text="检测完成。";
   }
   catch(OperationCanceledException){status.Text="检测已取消或超时。";}
   catch(Exception ex) when(ex is IOException or SocketException or InvalidOperationException){status.Text="检测未完成："+ex.Message;}
   finally{active=null;run.IsEnabled=true;}
  };
  body.Children.Add(B("查看报告",()=>PopulateDiagnosticReportPreview(body)));
 }
 void PopulateDiagnosticReportPreview(StackPanel body)
 {
  body.Children.Clear();body.Children.Add(T("连接检测报告",28,true));
  body.Children.Add(T(connectionReport,14));
  body.Children.Add(B("导出报告",()=>{
   var picker=new SaveFileDialog{FileName="DM连接检测.txt",Filter="文本文件|*.txt"};
   if(picker.ShowDialog(this)!=true)return;
   try{File.WriteAllText(picker.FileName,connectionReport);Status.Text="报告已导出。";}
   catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){Status.Text="导出失败："+ex.Message;}
  }));
  body.Children.Add(B("返回连接诊断",()=>PopulateConnectionDiagnostics(body)));
 }
}
