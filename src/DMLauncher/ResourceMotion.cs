using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace DMLauncher;

public partial class MainWindow
{
 static MainWindow()
 {
  foreach(var type in new[]{typeof(ButtonBase),typeof(ListBoxItem),typeof(MenuItem),typeof(TabItem),typeof(ComboBox)})
  {
   EventManager.RegisterClassHandler(type,Mouse.MouseEnterEvent,new MouseEventHandler(MotionHover));
   EventManager.RegisterClassHandler(type,Mouse.MouseLeaveEvent,new MouseEventHandler(MotionHover));
  }
  EventManager.RegisterClassHandler(typeof(ButtonBase),Mouse.PreviewMouseDownEvent,new MouseButtonEventHandler(MotionPress),true);
  EventManager.RegisterClassHandler(typeof(ButtonBase),Mouse.PreviewMouseUpEvent,new MouseButtonEventHandler(MotionPress),true);
  EventManager.RegisterClassHandler(typeof(Expander),Expander.ExpandedEvent,new RoutedEventHandler((s,e)=>{
   if(s==e.OriginalSource && ((Expander)s).Content is FrameworkElement content)Reveal(content);
  }));
  foreach(var type in new[]{typeof(ContextMenu),typeof(ToolTip),typeof(Window)})
   EventManager.RegisterClassHandler(type,FrameworkElement.LoadedEvent,new RoutedEventHandler((s,e)=>{
    if(s is Window w){if(w is not MainWindow && w.Content is FrameworkElement root)Reveal(root);}
    else Reveal((FrameworkElement)s);
   }));
 }
 static bool MotionEnabled=>LauncherSettings.Active.InterfaceAnimation && !LauncherSettings.Active.ReducedMotion && SystemParameters.ClientAreaAnimation && !SystemParameters.HighContrast;
 static DoubleAnimation Ease(double from,double to,int ms)=>new(from,to,TimeSpan.FromMilliseconds(ms)){
  EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop};
 static void Reveal(FrameworkElement element)
 {
  if(!MotionEnabled||element.HasAnimatedProperties)return;
  element.BeginAnimation(OpacityProperty,Ease(.68,element.Opacity,165));
  if(element.RenderTransform!=Transform.Identity)return;
  var move=new TranslateTransform();
  element.RenderTransform=move;
  var animation=Ease(5,0,175);
  animation.Completed+=(_,_)=>{if(element.RenderTransform==move)element.ClearValue(RenderTransformProperty);};
  move.BeginAnimation(TranslateTransform.YProperty,animation);
 }
 static readonly DependencyProperty MotionOffset=DependencyProperty.RegisterAttached("MotionOffset",typeof(TranslateTransform),typeof(MainWindow));
 static void Shift(FrameworkElement item,double offset)
 {
  if(!MotionEnabled)offset=0;
  if(item.GetValue(MotionOffset) is not TranslateTransform transform){
   if(offset==0||item.RenderTransform!=Transform.Identity)return;
   item.Unloaded+=(_,_)=>Shift(item,0);
   transform=new TranslateTransform();item.SetValue(MotionOffset,transform);item.RenderTransform=transform;
  }
  var start=transform.Y;transform.Y=offset;
  transform.BeginAnimation(TranslateTransform.YProperty,MotionEnabled?Ease(start,offset,125):null);
 }
 static void MotionHover(object sender,MouseEventArgs e){
  if(sender is FrameworkElement item && item.IsEnabled && item is not ScrollBar && item is not RepeatButton)
  {
   if(item is ListBoxItem list && VisualTreeHelper.GetChildrenCount(list)>0 && VisualTreeHelper.GetChild(list,0) is FrameworkElement child) {
    if(MotionEnabled)child.BeginAnimation(OpacityProperty,Ease(.82,child.Opacity,140));
   } else Shift(item,item.IsMouseOver?-1:0);
  }
 }
 static void MotionPress(object sender,MouseButtonEventArgs e){
  if(sender is Button button && e.ChangedButton==MouseButton.Left)Shift(button,e.ButtonState==MouseButtonState.Pressed?1:button.IsMouseOver?-1:0);
 }
 bool compactResources=true;
 Button Quiet(string text,Action click,bool primary=false){
  var button=B(text,click,primary);
  button.MinHeight=30;button.Margin=new Thickness(0,2,5,2);button.Padding=new Thickness(10,4,10,4);
  button.BorderThickness=new Thickness(0);
  button.Background=primary?blue:Brushes.Transparent;
  button.MouseEnter+=(_,_)=>{if(button.Background!=blue)button.Background=new SolidColorBrush(Color.FromArgb(32,28,143,119));};
  button.MouseLeave+=(_,_)=>{if(button.Background!=blue)button.Background=Brushes.Transparent;};
  return button;
 }
 static Border SoftRow(UIElement content,FrameworkElement? icon=null){
  var row=new Border{CornerRadius=new CornerRadius(8),Child=content,Padding=new Thickness(8,3,8,3),Background=Brushes.Transparent};
  void Tint(){
   var active=row.IsMouseOver||row.IsKeyboardFocusWithin;
   var start=(row.Background as SolidColorBrush)?.Color??Colors.Transparent;
   var end=Color.FromArgb(active?(byte)30:(byte)0,41,148,123);
   var brush=new SolidColorBrush(end);row.Background=brush;
   if(MotionEnabled)brush.BeginAnimation(SolidColorBrush.ColorProperty,new ColorAnimation(start,end,TimeSpan.FromMilliseconds(145)){FillBehavior=FillBehavior.Stop});
   if(icon!=null)Shift(icon,active?-2:0);
  }
  row.MouseEnter+=(_,_)=>Tint();row.MouseLeave+=(_,_)=>Tint();row.IsKeyboardFocusWithinChanged+=(_,_)=>Tint();
  return row;
 }
 static readonly DependencyProperty FoldRevision=DependencyProperty.RegisterAttached("FoldRevision",typeof(int),typeof(MainWindow),new PropertyMetadata(0));
 static void FoldRows(StackPanel rows,bool expand){
  var revision=(int)rows.GetValue(FoldRevision)+1;
  rows.SetValue(FoldRevision,revision);
  rows.BeginAnimation(MaxHeightProperty,null);
  if(!MotionEnabled){rows.Visibility=expand?Visibility.Visible:Visibility.Collapsed;return;}
  rows.ClipToBounds=true;
  rows.Visibility=Visibility.Visible;
  if(expand)rows.Measure(new Size(Math.Max(1,((FrameworkElement)rows.Parent).ActualWidth),double.PositiveInfinity));
  var height=rows.DesiredSize.Height;
  var transition=Ease(expand?0:rows.ActualHeight,expand?height:0,185);
  transition.Completed+=(_,_)=>{
   if((int)rows.GetValue(FoldRevision)!=revision)return;
   if(!expand)rows.Visibility=Visibility.Collapsed;
   rows.BeginAnimation(MaxHeightProperty,null);
  };
  rows.BeginAnimation(MaxHeightProperty,transition);
 }
 static Border ResourceSurface(UIElement content)=>new(){Background=SurfaceBrush(LauncherSettings.Active.CardColor,LauncherSettings.Active.CardOpacity),CornerRadius=new CornerRadius(11),Padding=new Thickness(10,6,10,6),Margin=new Thickness(0,3,0,5),Child=content};
 static SolidColorBrush SurfaceBrush(string value,double opacity){try{var color=(Color)ColorConverter.ConvertFromString(value);color.A=(byte)Math.Round(Math.Clamp(opacity,0,1)*255);return new SolidColorBrush(color);}catch{return new SolidColorBrush(Colors.White);}}
}
