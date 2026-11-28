using System.IO;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Controls;
namespace DMLauncher;
public partial class MainWindow
{
 void PopulateNetworkComponent(StackPanel body,Action back,string backLabel="返回网络设置")
 {
  body.Children.Clear();body.Children.Add(T("设置 / 网络 / 联机组件",12));body.Children.Add(T("开源联机组件",28,true));
  body.Children.Add(T("EasyTier 2.6.4 · 独立进程 · 免虚拟网卡模式",19,true));
  var state=T(File.Exists(PeerRoomSession.CorePath)?"程序目录已包含组网组件，可校验后使用。":"程序目录缺少组件，请重新解压新版完整程序包。",14);body.Children.Add(state);
  body.Children.Add(T("只转发房间的游戏与模组清单连接，不修改系统路由，不安装网卡，不注册后台服务；停止联机或关闭启动器会结束本次组件进程。",14));
  var verify=B("校验联机组件",()=>{});body.Children.Add(verify);
  verify.Click+=async(_,_)=>{verify.IsEnabled=false;try{using var file=File.OpenRead(PeerRoomSession.CorePath);var hash=Convert.ToHexString(await SHA256.HashDataAsync(file));state.Text=hash==PeerRoomSession.CoreHash?"校验通过，可前往异地联机创建或加入房间。":"组件校验失败，请重新解压完整程序包。";}catch(IOException){state.Text="组件无法读取，请重新解压完整程序包。";}finally{verify.IsEnabled=true;}};
  body.Children.Add(T("组件以独立开源程序形式提供，许可、源码及构建变更记录随程序附带。",13));var footer=new WrapPanel();footer.Children.Add(B("前往异地联机",()=>ShowPeerRoom(),true));footer.Children.Add(B(backLabel,back));body.Children.Add(footer);
 }
}
