using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace DMLauncher;
public partial class MainWindow
{
 void OpenAbout(object sender,RoutedEventArgs e)
 {
  var dialog=new Window {Owner=this,Title="关于我们",WindowStartupLocation=WindowStartupLocation.CenterOwner,
   Width=Math.Min(950,ActualWidth*.92),Height=Math.Min(650,ActualHeight*.9),ShowInTaskbar=false,
   WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,AllowsTransparency=true,Background=Brushes.Transparent};
  var root=new Grid();
  root.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(38,GridUnitType.Star)});
  root.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(62,GridUnitType.Star)});
  var art=new Border{Background=new ImageBrush(new BitmapImage(new Uri("pack://application:,,,/about.png"))){Stretch=Stretch.UniformToFill},CornerRadius=new CornerRadius(16,0,0,16)};
  root.Children.Add(art);
  var panel=new DockPanel{Margin=new Thickness(22,12,12,16)};
  Grid.SetColumn(panel,1);root.Children.Add(panel);
  var bar=new DockPanel();
  DockPanel.SetDock(bar,Dock.Top);panel.Children.Add(bar);
  var close=new Button{Content="×",IsCancel=true,ToolTip="关闭",Width=40,Height=40,FontSize=22,Background=Brushes.Transparent,BorderThickness=new Thickness(0)};
  DockPanel.SetDock(close,Dock.Right);bar.Children.Add(close);
  var purple=new SolidColorBrush(Color.FromRgb(105,57,235));
  bar.Children.Add(new TextBlock{Text="关于我们 · V1.0.1",FontSize=17,Foreground=purple,FontWeight=FontWeights.Bold,VerticalAlignment=VerticalAlignment.Center});
  var body=new StackPanel{Margin=new Thickness(0,8,12,0)};
  using var reader=new StreamReader(Application.GetResourceStream(new Uri("pack://application:,,,/about.txt")).Stream);
  bool first=true;
  while(reader.ReadLine() is string line){
   bool heading=line.StartsWith('#');
   var label=T(line.TrimStart('#'),first?26:heading?18:15,first||heading);
   label.Foreground=heading?purple:new SolidColorBrush(Color.FromRgb(29,21,60));
   body.Children.Add(label);first=false;
  }
  body.Children.Add(B("版本、许可与版权声明",()=>ShowComponentLicenses(dialog)));
  body.Children.Add(T("联系作者 QQ 869569192  ·  QQ 扫码加入交流群",16,true));
  var contacts=new StackPanel{Orientation=Orientation.Horizontal};
  contacts.Children.Add(new Image{Width=138,Height=138,Source=new BitmapImage(new Uri("pack://application:,,,/qq-group.png"))});
  var douyin=B("访问抖音主页 ↗",()=>{
   try{System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("https://www.douyin.com/user/MS4wLjABAAAAlRvA_EGwRZmL4Z0LKtSFU7aTPkmKAS8XMZBwifffWMjTeshzo3SWrBKgksPLWp-X"){UseShellExecute=true});}
   catch(Exception error){MessageBox.Show(dialog,error.Message);}
  });
  douyin.VerticalAlignment=VerticalAlignment.Center;
  contacts.Children.Add(douyin);body.Children.Add(contacts);
  body.LayoutTransform=new ScaleTransform(LauncherSettings.Active.FontPercent/100d,LauncherSettings.Active.FontPercent/100d);
  panel.Children.Add(new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled});
  dialog.Content=new Border{Child=root,Background=Brushes.White,CornerRadius=new CornerRadius(16)};
  dialog.ShowDialog();
 }
}
