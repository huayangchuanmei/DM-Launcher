using System.Windows;
using System.Windows.Interop;
using System.Runtime.InteropServices;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace DMLauncher;

internal sealed partial class HomeCompanion
{
 internal FrameworkElement[] Ledges=Array.Empty<FrameworkElement>();
 long restStart,nextWalk=Environment.TickCount64+9000,lastTick;
 double bend;
 int direction;
 bool walking;
 Point goal;
 Window? desktop;
 DesktopSurface? mirror;
 internal bool outside=>desktop!=null;
 bool Captured=>IsMouseCaptured||mirror?.IsMouseCaptured==true;
 Canvas Home=>(Canvas)Parent;

 static readonly Pen Cord=new(Brushes.MidnightBlue,.48);
 static readonly int[] CanopyWidths={6,10,13,15,17,18,19,19};
 static void DrawCanopy(DrawingContext dc,double open){
  double spread=.2+.8*open;
  foreach(int sign in new[]{-1,1}){
   dc.DrawLine(Cord,new Point(sign*5.5,-20),new Point(sign*18*spread,-41));
   dc.DrawLine(Cord,new Point(sign*5.5,-20),new Point(sign*7*spread,-41));
  }
  dc.PushTransform(new ScaleTransform(spread,1));
  for(int i=0;i<CanopyWidths.Length;i++){
   int r=CanopyWidths[i];
   dc.DrawRectangle(Brushes.MidnightBlue,null,new Rect(-r,-50+i,r*2,1.1));
   if(i==0)continue;
   dc.DrawRectangle(Brushes.MediumSlateBlue,null,new Rect(1-r,-50+i,2*r-2,1.1));
   int band=2+i;
   foreach(int sign in new[]{-1,1})
    dc.DrawRectangle(Brushes.Ivory,null,new Rect(sign*band-2,-50+i,4,1.1));
  }
  for(int i=-1;i<=1;i++)dc.DrawRectangle(Brushes.MidnightBlue,null,new Rect(12*i-5,-42,10,1));
  dc.Pop();
 }
 internal enum EdgeAction { None,Top,Left,Right }
 internal EdgeAction Edge {get;private set;}
 long edgeStart;
 double reach;
 int Inward=>Edge==EdgeAction.Left?1:-1;
 internal bool TryEdge(long now){
  if(reduced||outside||walking||flying||Width<=0)return false;
  // A deliberate placement on a card always wins over a side gesture.
  foreach(var ledge in Ledges){
   var r=Card(ledge);
   if(feet.X>=r.Left&&feet.X<=r.Right&&Math.Abs(feet.Y-r.Top)<=40)return false;
  }
  Edge=feet.X<=Width*.35?EdgeAction.Left:feet.X>=w-Width*.35?EdgeAction.Right:
    feet.Y<=Height*.90?EdgeAction.Top:EdgeAction.None;
  if(Edge==EdgeAction.None)return false;
  edgeStart=now;reach=0;Act("edge");return true;
 }
 void EndEdge(){
  if(Edge==EdgeAction.None)return;
  Edge=EdgeAction.None;reach=0;
  Canvas.SetLeft(this,feet.X-Width/2);Canvas.SetTop(this,feet.Y-Height*.885);
  Act("");
 }
 bool AnimateEdge(long now){
  if(Edge==EdgeAction.None)return false;
  long age=now-edgeStart;
  if(age>=3000){EndEdge();return false;}
  double u=Math.Clamp(Math.Min(age,3000-age)/420d,0,1);
  reach=u*u*(3-2*u);
  if(Edge==EdgeAction.Top)
   Canvas.SetTop(this,(feet.Y-Height*.885)*(1-reach)-Height*.195*reach);
  else{
   double inset=Width*(.025+.025*Math.Sin(age*.005));
   double side=Inward==1?inset:w-inset;
   Canvas.SetLeft(this,feet.X+(side-feet.X)*reach-Width/2);
  }
  return true;
 }
 void StopWalk(){
  starUntil=0;visit=null;curious=false;StopClip();EndEdge();
  restStart=0;walking=false;bend=0;nextWalk=Environment.TickCount64+10000;
 }
 void Sit(long now){
  walking=false;restStart=now;nextWalk=now+7500;Act("rest");
 }
 Rect Card(FrameworkElement card)=>new(card.TranslatePoint(new Point(),Home),card.RenderSize);
 void Settle(long? tick=null){
  foreach(var ledge in Ledges){
   var r=Card(ledge);
   if(feet.X<r.Left||feet.X>r.Right||Math.Abs(feet.Y-r.Top)>40)continue;
   feet.Y=r.Top;
   Canvas.SetTop(this,feet.Y-Height*.885);
   Sit(tick??Environment.TickCount64);break;
  }
  if(tick==null)SaveLayout();
 }
 internal void Stroll(long now){
  double dt=Math.Clamp((now-lastTick)/1000d,0,.05);lastTick=now;
  if(Captured||flying||!IsVisible||Parent is not Canvas||w<=0||h<=0)return;
  if(outside&&(hiddenCorner!=0||!FollowDesktop()))return;
  if(starUntil!=0){
   if(now>=starUntil)Play("scratch",now);
   return;
  }
  if(UpdateClip(now)||AnimateEdge(now))return;
  if(restStart!=0){
   bend=reduced?1:Math.Clamp(Math.Min(now-restStart,nextWalk-now)/380d,0,1);
   if(now<nextWalk||reduced)return;
   restStart=0;Act("");
   if(Routine&&!outside&&Play(NextIdle(),now))return;
  }
  if(reduced||now<nextWalk)return;
  if(outside){
   if(!walking&&(pinned||rests<2)){
    if(Routine)StartRoutine(now);
    else if(!pinned)WalkDesktop(dt,now);
    return;
   }
   WalkDesktop(dt,now);return;
  }
  if(Ledges.Length==0)return;
  if(!walking){
   var card=Card(Ledges.OrderByDescending(c=>Math.Abs(Card(c).Left+c.ActualWidth/2-feet.X)).First());
   goal=new(card.Left+card.Width/2,card.Top);
   direction=goal.X>feet.X?1:-1;walking=true;
  }
  Vector delta=goal-feet;
  if(delta.Length<=Math.Max(6,Math.Abs(goal.Y-h)+2)){
   Place(goal);Settle(now);return;
  }
  delta.Normalize();
  var before=feet;
  Place(feet+delta*(dt*90));
  if((feet-before).Length<.01&&dt>0)StopWalk();
 }

 // Pointer and drag offsets stay in the launcher's coordinate system across HWNDs.
 Point Pointer(FrameworkElement source,MouseEventArgs e)=>Home.PointFromScreen(source.PointToScreen(e.GetPosition(source)));
 bool Inside(Point pointer){
  var owner=Window.GetWindow(Home);
  return owner.WindowState!=WindowState.Minimized&&new Rect(owner.RenderSize).Contains(Home.TranslatePoint(pointer,owner));
 }
 internal void ReturnHome(){
  if(!outside)return;
  var back=DesktopFeet();CloseDesktop();Place(back);
 }
 Point screenFeet;
 Point DesktopFeet()=>Home.PointFromScreen(screenFeet);
 sealed class DesktopSurface(HomeCompanion avatar):FrameworkElement
 {
  protected override void OnRender(DrawingContext dc)=>avatar.DrawAvatar(dc);
 }
 internal void Drag(Point target,Point pointer,Action wardrobe){
  if(!outside&&Inside(pointer)){Place(target);return;}
  if(walking||restStart!=0)StopWalk();
  hiddenCorner=0;dock=Dock.Free;
  screenFeet=Home.PointToScreen(target);
  if(desktop==null){
   mirror=new DesktopSurface(this){Cursor=Cursors.Hand,ToolTip="我的角色 · 点身体玩游戏 · 长按松手固定 · 双击或右键召回"};
   // The overlay has its own visual tree, separate from the wardrobe model.
   RenderOptions.SetBitmapScalingMode(mirror,RenderOptions.GetBitmapScalingMode(this));
   BindInput(mirror,wardrobe);
   mirror.MouseRightButtonUp+=(_,e)=>{e.Handled=true;CloseDesktop();};
   desktop=new Window{
    WindowStyle=WindowStyle.None,AllowsTransparency=true,
    Background=null,ShowInTaskbar=false,ShowActivated=false,Topmost=true,
    ResizeMode=ResizeMode.NoResize,Content=mirror,Title="我的角色"
   };
   var launcher=Window.GetWindow(Home);
   void OnExit(object? sender,EventArgs args)=>CloseDesktop();
   void OnState(object? sender,EventArgs args){
    if(launcher.WindowState==WindowState.Minimized&&dock==Dock.Window){
     dock=Dock.Free;StopWalk();FollowDesktop();
    }
   }
   launcher.Closed+=OnExit;
   launcher.StateChanged+=OnState;
   desktop.DpiChanged+=(_,_)=>Dispatcher.InvokeAsync(PositionDesktop);
   desktop.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Escape){Cancel();CloseDesktop();}};
   desktop.Closed+=(sender,_)=>{
    launcher.Closed-=OnExit;launcher.StateChanged-=OnState;
    if(sender==desktop){desktop=null;mirror=null;StopWalk();InvalidateVisual();}
   };
   rests=2;pinned=false;RefreshIcons();
   InvalidateVisual();
   PositionDesktop();desktop.Show();
  }
  PositionDesktop();
 }
 internal bool IsSitting=>restStart!=0;
 internal void SendToDesktop(Action wardrobe){
  var area=MonitorArea(Home.PointToScreen(new Point(w/2,h/2)));
  var size=Width*VisualTreeHelper.GetDpi(this).DpiScaleX;
  if(area.IsEmpty)return;
  var target=Home.PointFromScreen(new Point(area.Right-size*.6,area.Bottom-1));
  StopWalk();
  Drag(target,new Point(-10000,-10000),wardrobe);
  DockDesktop();
 }
 void PositionDesktop(){
  if(desktop==null)return;
  desktop.Width=Width;desktop.Height=Height*1.16;
  var handle=new WindowInteropHelper(desktop).EnsureHandle();
  var dpi=VisualTreeHelper.GetDpi(desktop);
  // Keep the foot anchor in screen pixels even on displays left of the primary.
  int x=(int)Math.Round(screenFeet.X-Width*dpi.DpiScaleX/2);
  int y=(int)Math.Round(screenFeet.Y-Height*.885*dpi.DpiScaleY);
  const uint noSizeOrZOrderOrActivation=0x0001|0x0004|0x0010;
  SetWindowPos(handle,IntPtr.Zero,x,y,0,0,noSizeOrZOrderOrActivation);
 }
 void CloseDesktop(){
  if(desktop==null)return;
  hiddenCorner=0;dock=Dock.Free;
  var previous=desktop;desktop=null;mirror=null;
  previous.Close();StopWalk();InvalidateVisual();
 }
 enum Dock { Free,Window,Taskbar }
 Dock dock;
 double windowFraction;
 [StructLayout(LayoutKind.Sequential)]
 struct NativePoint { public int X,Y; }
 [StructLayout(LayoutKind.Sequential)]
 struct NativeRect { public int Left,Top,Right,Bottom; }
 [StructLayout(LayoutKind.Sequential)]
 struct MonitorInfo { public int Size; public NativeRect Monitor,Work; public uint Flags; }
 [DllImport("user32.dll")]
 static extern IntPtr MonitorFromPoint(NativePoint point,uint flags);
 [DllImport("user32.dll",EntryPoint="GetMonitorInfoW")]
 static extern bool GetMonitorInfo(IntPtr monitor,ref MonitorInfo info);
 [DllImport("user32.dll")]
 static extern bool SetWindowPos(IntPtr hwnd,IntPtr after,int x,int y,int width,int height,uint flags);
 static Rect MonitorArea(Point p){
  var monitor=MonitorFromPoint(new NativePoint{X=(int)Math.Floor(p.X),Y=(int)Math.Floor(p.Y)},2);
  var info=new MonitorInfo{Size=Marshal.SizeOf<MonitorInfo>()};
  if(!GetMonitorInfo(monitor,ref info))return Rect.Empty;
  var r=info.Work;
  return new Rect(r.Left,r.Top,r.Right-r.Left,r.Bottom-r.Top);
 }
 Rect WorkArea()=>MonitorArea(new Point(screenFeet.X,screenFeet.Y-1));
 double DesktopSize=>Width*VisualTreeHelper.GetDpi(desktop??(Visual)this).DpiScaleX;
 internal Point DesktopAnchor=>screenFeet;
 internal static Point KeepVisible(Point feet,Rect area,double size){
  double margin=Math.Min(area.Width/2,size*.28);
  return new Point(Math.Clamp(feet.X,area.Left+margin,area.Right-margin),
   Math.Clamp(feet.Y,Math.Min(area.Bottom,area.Top+size*.8),area.Bottom));
 }
 bool FollowDesktop(){
  if(dock==Dock.Window&&Window.GetWindow(Home).WindowState==WindowState.Minimized)dock=Dock.Free;
  var old=screenFeet;
  if(dock==Dock.Window){
   var edge=WindowEdge();
   screenFeet=new(edge.Left+windowFraction*edge.Width,edge.Top);
  }
  var area=WorkArea();
  if(area.IsEmpty||area.Width<DesktopSize*.65||area.Height<DesktopSize*.85){CloseDesktop();return false;}
  if(dock==Dock.Window){
   if(screenFeet.Y<area.Top+DesktopSize*.55||screenFeet.Y>area.Bottom||
      screenFeet.X<area.Left||screenFeet.X>area.Right){CloseDesktop();return false;}
   if(walking)goal+=screenFeet-old;
  }else{
   if(dock==Dock.Taskbar)screenFeet.Y=area.Bottom;
   screenFeet=KeepVisible(screenFeet,area,DesktopSize);
   if(screenFeet!=old)walking=false;
  }
  if(screenFeet!=old)PositionDesktop();
  return true;
 }
 Rect WindowEdge(){
  var owner=Window.GetWindow(Home);
  if(owner.WindowState==WindowState.Minimized)return Rect.Empty;
  return new Rect(owner.PointToScreen(new Point()),owner.PointToScreen(new Point(owner.ActualWidth,owner.ActualHeight)));
 }
 internal void DockDesktop(){
  double size=DesktopSize;
  var area=WorkArea();var window=WindowEdge();
  if(area.IsEmpty){CloseDesktop();return;}
  dock=Dock.Free;
  if(screenFeet.X>=window.Left&&screenFeet.X<=window.Right&&window.Top-area.Top>size*.55&&Math.Abs(screenFeet.Y-window.Top)<size*.5){
   dock=Dock.Window;screenFeet.Y=window.Top;windowFraction=(screenFeet.X-window.Left)/window.Width;
  }else if(screenFeet.Y>=area.Bottom-size*.32){
   dock=Dock.Taskbar;screenFeet.Y=area.Bottom;
  }
  if(dock!=Dock.Window)screenFeet=KeepVisible(screenFeet,area,size);
  PositionDesktop();
  if(dock!=Dock.Free){rests=2;Sit(Environment.TickCount64);}
  else{rests=0;Act("land");nextWalk=Environment.TickCount64+1800;}
 }
 int hiddenCorner,trip;
 internal bool HiddenInCorner=>hiddenCorner!=0;
 internal bool HideAtCorner(Point pointer){
  var area=MonitorArea(pointer);
  if(area.IsEmpty)return false;
  double zone=Math.Clamp(DesktopSize*.16,36,108);
  int x=pointer.X<=area.Left+zone?-1:pointer.X>=area.Right-zone?1:0;
  int y=pointer.Y<=area.Top+zone?-1:pointer.Y>=area.Bottom-zone?1:0;
  if(x==0||y==0)return false;
  StopWalk();dock=Dock.Free;hiddenCorner=x;Act("peek");
  // Head centre is 27 model units above the foot anchor.
  double inset=DesktopSize*.13;
  screenFeet=new(x<0?area.Left+inset:area.Right-inset,
   (y<0?area.Top+inset:area.Bottom-inset)+DesktopSize*27/46);
  PositionDesktop();mirror?.InvalidateVisual();return true;
 }
 Task<DesktopIcon[]>? scan;
 DesktopIcon[] icons=[];
 long refreshed;
 DesktopIcon? visit;
 bool curious;
 void RefreshIcons(){
  if(scan is {IsCompleted:false})return;
  refreshed=Environment.TickCount64;
  scan=Task.Run(DesktopIcons.Read);
 }
 void PickDestination(Rect area,double size){
  if(scan is {IsCompletedSuccessfully:true}){
   icons=scan.Result;scan=null;
  }
  if(Environment.TickCount64-refreshed>12000)RefreshIcons();
  dock=Dock.Free;
  int side=screenFeet.X<area.Left+area.Width/2?1:-1;
  double x=screenFeet.X+side*size*(.42+.45*Random.Shared.NextDouble());
  double y=screenFeet.Y;
  visit=null;
  if(trip++%3!=2){
   var candidates=icons.Where(i=>area.Contains(i.Center)&&i.Center!=lastIcon)
    .OrderBy(i=>(i.Center-screenFeet).Length+Random.Shared.NextDouble()*size).OrderByDescending(i=>trip%3==1&&i.Kind=="folder");
   foreach(var icon in candidates){
    if(!DesktopIcons.Visible(icon.Center))continue;
    visit=icon;lastIcon=icon.Center;
    x=icon.Center.X+(icon.Center.X<area.Left+area.Width/2?1:-1)*size*.36;
    y=icon.Center.Y+size*.4;
    break;
   }
  }
  goal=KeepVisible(new(x,y),area,size);
  goal.Y=Math.Min(goal.Y,area.Bottom-size*.04);
  direction=goal.X>screenFeet.X?1:-1;walking=true;
  routeOrigin=screenFeet;progress=stride=0;rests=0;
  var delta=goal-screenFeet;
  arc=new Vector(Math.Abs(delta.Y)>.5*size?side*size*.32:0,-Math.Min(size*.14,delta.Length*.15));
  duration=Math.Clamp(delta.Length/size*2.5,1.3,8);
 }
 Point lastIcon,routeOrigin;
 Vector arc;
 double progress,duration,stride;
 void WalkDesktop(double dt,long now){
  var area=WorkArea();
  double size=DesktopSize;
  if(!walking){curious=false;PickDestination(area,size);}
  goal=KeepVisible(goal,area,size);
  progress=Math.Min(1,progress+dt/duration);
  double ease=progress*progress*(3-2*progress);
  if(progress<1){
   var point=KeepVisible(routeOrigin+(goal-routeOrigin)*ease+arc*Math.Sin(ease*Math.PI),area,size);
   var movement=point-screenFeet;
   if(Math.Abs(movement.X)>.3)direction=Math.Sign(movement.X);
   stride+=movement.Length/size*16;
   screenFeet=point;
  }else{
   screenFeet=goal;walking=false;nextWalk=now+2600;
   if(visit is {} icon&&DesktopIcons.Visible(icon.Center)){
    direction=icon.Center.X>screenFeet.X?1:-1;
    if(icon.Kind=="folder"){
     curious=true;Act("inspect");nextWalk=now+3600;
    }else Play(icon.Kind,now);
   }else Act("land");
   visit=null;
  }
  PositionDesktop();
 }
}
