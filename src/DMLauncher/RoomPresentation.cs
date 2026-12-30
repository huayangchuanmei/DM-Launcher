using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace DMLauncher;

public partial class MainWindow
{
 Border RoomShareCard(TextBox code)
 {
  var content=new StackPanel();
  var card=Card(content);
  card.Background=new SolidColorBrush(Color.FromArgb(212,255,255,255));
  card.Margin=new Thickness(0,6,0,18);
  var label=T("房间联机码",15,true);
  content.Children.Add(label);

  code.FontFamily=new FontFamily("Consolas");
  code.FontSize=28;
  code.FontWeight=FontWeights.Bold;
  code.Padding=new Thickness(12,4,12,4);
  code.Height=56;
  code.TextAlignment=TextAlignment.Center;
  code.BorderBrush=Brushes.Transparent;
  code.Background=new SolidColorBrush(((SolidColorBrush)blue).Color){Opacity=.09};
  AutomationProperties.SetName(code,"房间联机码");
  var row=new DockPanel();
  const string hint="把联机码发给朋友，在首页粘贴即可加入。";
  var feedback=T(hint,13);
  feedback.Margin=new Thickness(0,14,0,0);
  AutomationProperties.SetLiveSetting(feedback,AutomationLiveSetting.Polite);
  var copy=B("复制联机码",()=>{},true);
  copy.Margin=new Thickness(14,0,0,0);
  copy.MinWidth=144;
  copy.MinHeight=48;
  copy.FontSize=16;
  copy.FontWeight=FontWeights.Bold;
  var accent=((SolidColorBrush)blue).Color;
  static double Linear(byte x)=>x<=10?x/3294.6:Math.Pow((x/255d+.055)/1.055,2.4);
  var luminance=.2126*Linear(accent.R)+.7152*Linear(accent.G)+.0722*Linear(accent.B);
  copy.Foreground=luminance>.183?Brushes.Black:Brushes.White;
  int revision=0;
  var pending=T("等待生成联机码…",18,true);
  void Reset(){
   revision++;
   bool ready=!string.IsNullOrWhiteSpace(code.Text);
   pending.Visibility=ready?Visibility.Hidden:Visibility.Visible;
   copy.IsEnabled=ready;
   copy.Content="复制联机码";
   feedback.Text=ready?hint:"房间开放后会自动显示联机码。";
  }
  Reset();
  code.TextChanged+=(_,_)=>Reset();
  copy.Click+=async (_,_)=>{
   int click=++revision;
   try{
    var value=code.Text;
    for(int attempt=0;;attempt++){
     if(click!=revision||!code.IsLoaded)return;
     try{Clipboard.SetText(value);break;}
     catch(System.Runtime.InteropServices.ExternalException) when(attempt<3){await Task.Delay(80);}
    }
    copy.Content="✓  已复制";
    feedback.Text="联机码已复制，现在可以发给朋友。";
    await Task.Delay(2200);
    if(click==revision)Reset();
   }
   catch(System.Runtime.InteropServices.ExternalException){
    copy.Content="重新复制";
    feedback.Text="剪贴板暂不可用，联机码已选中，请按 Ctrl+C 复制。";
    code.Focus();code.SelectAll();
   }
  };
  DockPanel.SetDock(copy,Dock.Right);
  row.Children.Add(copy);
  var field=new Grid();
  field.Children.Add(pending);
  field.Children.Add(new Viewbox{Child=code,StretchDirection=StretchDirection.DownOnly,Stretch=Stretch.Uniform,HorizontalAlignment=HorizontalAlignment.Left});
  row.Children.Add(field);
  content.Children.Add(row);
  content.Children.Add(feedback);
  return card;
 }

 Border RoomSyncCard(TextBlock status,out Action<int,string> report)
 {
  var content=new StackPanel();
  var card=Card(content);
  card.Margin=new Thickness(0,6,0,16);
  card.Background=new SolidColorBrush(Color.FromArgb(212,255,255,255));
  var heading=new DockPanel{Margin=new Thickness(0,4,0,14)};
  var cube=CubeIcon(32,blue);
  var lift=new TranslateTransform();
  cube.RenderTransform=lift;
  cube.Margin=new Thickness(0,0,12,0);
  heading.Children.Add(cube);
  var title=T("正在同步房主资源",22,true);
  title.Margin=new Thickness(0);
  heading.Children.Add(title);
  content.Children.Add(heading);
  status.FontWeight=FontWeights.Normal;
  status.MinHeight=28;
  AutomationProperties.SetLiveSetting(status,AutomationLiveSetting.Polite);
  content.Children.Add(status);
  var stages=new UniformGrid{Rows=1,Columns=4,Margin=new Thickness(-4,10,-4,0)};
  string[] names=["连接房主","核对版本","同步模组","进入世界"];
  var bars=new List<Border>();
  var labels=new List<TextBlock>();
  foreach(var name in names){
   var step=new StackPanel{Margin=new Thickness(4,0,4,0)};
   var line=new Border{Height=5,CornerRadius=new CornerRadius(2.5),Background=blue};
   var label=T(name,14);label.Margin=new Thickness(0,10,0,0);
   step.Children.Add(line);step.Children.Add(label);stages.Children.Add(step);
   bars.Add(line);labels.Add(label);
  }
  content.Children.Add(stages);
  int current=-2;
  void Update(int stage,string message)
  {
   if(!Dispatcher.CheckAccess()){Dispatcher.InvokeAsync(()=>Update(stage,message));return;}
   status.Text=message;
   if(stage==current)return;
   if(current<0&&stage>=0&&SystemParameters.ClientAreaAnimation)
    lift.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(1,-4,TimeSpan.FromMilliseconds(840)){
     AutoReverse=true,RepeatBehavior=RepeatBehavior.Forever,EasingFunction=new SineEase{EasingMode=EasingMode.EaseInOut}});
   if(stage<0)lift.BeginAnimation(TranslateTransform.YProperty,null);
   current=stage;
   title.Text=stage switch{<0=>"同步未完成",0=>"正在连接房主",3=>"正在启动游戏",_=>"正在同步房主资源"};
   for(int i=0;i<bars.Count;i++){
    var bar=bars[i];
    bar.BeginAnimation(OpacityProperty,null);
    bar.Opacity=i<=stage?1:.14;
    labels[i].FontWeight=i==stage?FontWeights.Bold:FontWeights.Normal;
    labels[i].Text=i<stage?"✓  "+names[i]:names[i];
    if(i==stage&&SystemParameters.ClientAreaAnimation)
     bar.BeginAnimation(OpacityProperty,new DoubleAnimation(.34,1,TimeSpan.FromMilliseconds(720)){AutoReverse=true,RepeatBehavior=RepeatBehavior.Forever});
   }
  }
  card.Unloaded+=(_,_)=>{
   lift.BeginAnimation(TranslateTransform.YProperty,null);
   foreach(var bar in bars)bar.BeginAnimation(OpacityProperty,null);
  };
  report=Update;
  return card;
 }
}
