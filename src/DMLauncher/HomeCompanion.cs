using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Windows.Input;

namespace DMLauncher;
public partial class MainWindow
{
 string AvatarFile(int mode){
  var options=LauncherSettings.Active;
  var custom=Path.Combine(data,"arctic-background");
  var theme=CurrentTheme?.Id??(File.Exists(custom)?File.GetLastWriteTimeUtc(custom).Ticks.ToString():"default");
  string key=$"{options.UseOfflineAccount}|{CurrentIdentity}|{theme}|{options.Accent}|{mode}";
  string hash=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(key)));
  return Path.Combine(data,"avatar-v1",hash+".json");
 }
 string nextPetAction="wave";
 readonly AvatarReminders avatarReminders=new();
 void AttachCompanion(Grid host,int row){
  if(LauncherSettings.Active.HideHomePet&&nextPetAction=="wave")return;
  try{
   var look=Appearance(CurrentIdentity,LauncherSettings.Active.UseOfflineAccount);
   var pet=new HomeCompanion(look.Skin,look.Cape,()=>Show("外观","我的衣柜"),LauncherSettings.Active.ReducedMotion,nextPetAction,AvatarFile(row));
   avatarReminders.Configure(LauncherSettings.Active.AvatarReminderMinutes,Environment.TickCount64);
   pet.Reminders=avatarReminders;
   pet.Theme=CurrentTheme?.Id??"";
   pet.Routine=LauncherSettings.Active.AvatarRoutine;
   nextPetAction="wave";
   pet.Controls=host.Children.OfType<StackPanel>().Where(panel=>Grid.GetRow(panel)==row).SelectMany(LogicalDescendants).OfType<Button>().ToArray();
   pet.Ledges=host.Children.OfType<Grid>().Where(g=>Grid.GetRow(g)==row+1)
    .SelectMany(g=>g.Children.OfType<FrameworkElement>()).Where(v=>!string.IsNullOrEmpty(System.Windows.Automation.AutomationProperties.GetAutomationId(v))).ToArray();
   var space=new Canvas();
   Grid.SetRow(space,row);
   space.Children.Add(pet);
   space.SizeChanged+=(_,_)=>pet.Resize(space.ActualWidth,space.ActualHeight);
   // The canvas has no background. Empty space passes clicks through to the page.
   host.Children.Add(space);
  }catch(Exception e)when(e is IOException or ArgumentException or NotSupportedException){
   System.Diagnostics.Debug.WriteLine(e.Message);
  }
 }
}

internal sealed partial class HomeCompanion:OutfitView
{
 static readonly Lazy<float[]> Atlas=new(()=>{
  byte[] bytes=File.ReadAllBytes(Path.Combine(Assets,"poses.bin"));
  if(bytes.Length!=75*48*27*56)throw new InvalidDataException();
  var data=new float[bytes.Length/4];Buffer.BlockCopy(bytes,0,data,0,bytes.Length);return data;
 });
 readonly float[] atlas=Atlas.Value;
 readonly double[][] faces=Enumerable.Range(0,27).Select(_=>new double[14]).ToArray();
 readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromMilliseconds(33)};
 readonly bool reduced;
 internal Button[] Controls=Array.Empty<Button>();
 readonly string file;
 long began,down,tap,sample,frame;
 Point start,origin,previous,feet;
 Vector velocity;
 double yaw=-4,travel,last,zoom=1,w,h;
 bool moved,head,flying,pulledFromCorner;
 string action="";
 record Layout(double X,double Y,double Zoom,double Yaw);
 Layout? saved;
 void Act(string name){action=name;began=Environment.TickCount64;InvalidateVisual();}
 void SaveLayout(){
  if(w<=0||h<=0||outside)return;
  saved=new(feet.X/w,feet.Y/h,zoom,yaw%48);
  try{
   Directory.CreateDirectory(Path.GetDirectoryName(file)!);
   File.WriteAllText(file+".tmp",System.Text.Json.JsonSerializer.Serialize(saved));
   File.Move(file+".tmp",file,true);
  }catch(Exception ex)when(ex is IOException or UnauthorizedAccessException){System.Diagnostics.Debug.WriteLine(ex);}
 }
 internal void Resize(double width,double height){
  if(Captured)Mouse.Capture(null);
  if(flying){flying=parachuting=false;Canopy=0;SaveLayout();}
  w=width;h=height;
  if(outside){PositionDesktop();return;}
  StopWalk();
  if(w<=0||h<=0)return;
  Place(new Point((saved?.X??.205)*w,(saved?.Y??1)*h));
 }
 void Place(Point target){
  double size=Math.Min(Math.Min(h*.78,340),w*.29)*zoom;
  size=Math.Min(size,Math.Min(w,h));
  Width=Height=size;
  feet=new(Math.Clamp(target.X,size*.34,w-size*.34),Math.Clamp(target.Y,size*.885,Ledges.Length==0?h-size*.115:h));
  if(Parent is Canvas canvas){
   foreach(var button in Controls){
    if(!button.IsVisible)continue;
    Point corner=button.TranslatePoint(new Point(),canvas);
    double right=corner.X+button.ActualWidth+size*.3+6;
    if(feet.X>size*.35&&feet.X<right&&feet.Y>corner.Y&&feet.Y-size*.78<corner.Y+button.ActualHeight){
     if(walking||feet.Y>=h-40){
      double available=h-corner.Y-button.ActualHeight-6;
      size=Math.Min(size,Math.Max(70,available/.78));
      Width=Height=size;
     }else feet.X=Math.Min(w-size*.34,right);
    }
   }
  }
  Canvas.SetLeft(this,feet.X-size/2);
  Canvas.SetTop(this,feet.Y-size*.885);
 }
 internal double Canopy {get;private set;}
 bool parachuting;
 internal void BeginThrow(Vector speed,long now){
  StopWalk();flying=true;
  velocity=speed*Math.Min(1,2400/speed.Length);frame=now;
  double ceiling=Height*.885;
  double floor=Ledges.Length==0?h-Height*.115:h;
  double apex=Math.Max(ceiling,feet.Y-Math.Max(0,-velocity.Y)*.18);
  parachuting=Math.Abs(speed.Y)>Math.Abs(speed.X)&&floor-apex>=Height*.25;
  Canopy=0;
  if(parachuting)velocity.X*=.35;
 }
 internal void Step(long now){
  double dt=Math.Clamp((now-frame)/1000d,0,.05);frame=now;
  if(parachuting){
   double floor=Ledges.Length==0?h-Height*.115:h;
   double remaining=floor-feet.Y;
   if(velocity.Y<0){
    velocity.Y=Math.Min(0,velocity.Y+Height*7*dt);
    if(feet.Y<=Height*.885+1)velocity.Y=0;
   }else{
    Canopy=Math.Clamp(Math.Min(Canopy+dt*6,remaining/(Height*.075)),0,1);
    velocity.Y=Height*(.55-.23*Canopy);
   }
   velocity.X*=Math.Exp(-4*dt);
   var targetY=feet.Y+velocity.Y*dt;
   Place(new Point(feet.X+velocity.X*dt,targetY));
   if(targetY>=floor){
    flying=parachuting=false;Canopy=0;Act("land");Settle();
   }
   return;
  }
  Point target=feet+velocity*dt;
  Place(target);
  if(feet.X!=target.X)velocity.X*=-.55;
  if(feet.Y!=target.Y)velocity.Y*=-.55;
  velocity*=Math.Exp(-3.6*dt);
  if(velocity.Length<35){flying=false;Act("land");Settle();}
 }
 void Cancel(){
  tap=0;EndEdge();
  if(Captured)Mouse.Capture(null);
  if(flying||action=="hold"){flying=parachuting=false;Canopy=0;Act("");SaveLayout();}
 }
 internal HomeCompanion(BitmapSource skin,BitmapSource? cape,Action wardrobe,bool quiet,string initial,string path):base(skin,cape,false){
  reduced=quiet;file=path;
  try{
   if(File.Exists(file))saved=System.Text.Json.JsonSerializer.Deserialize<Layout>(File.ReadAllText(file));
   if(saved!=null){zoom=Math.Clamp(saved.Zoom,.55,1.6);yaw=saved.Yaw%48;}
  }catch(Exception ex)when(ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException){System.Diagnostics.Debug.WriteLine(ex);}
  Cursor=Cursors.Hand;
  ToolTip="我的角色 · 点击挥手 · 摸头送心 · 拖动旋转 · 长按移动，快速松手抛出 · 滚轮缩放 · 双击衣柜 · 右键移到桌面";
  System.Windows.Automation.AutomationProperties.SetName(this,"我的角色");
  timer.Tick+=(_,_)=>{
   long now=Environment.TickCount64;
   if(flying)Step(now);
   Stroll(now);
   UpdateReminder(now);
   if(outside)mirror?.InvalidateVisual();
   if(Captured&&!moved&&now-down>=380&&action!="hold"){sample=now;Act("hold");}
   if(tap!=0&&now-tap>260){tap=0;Poke(head);}
   if(!quiet||action!=""||Captured)InvalidateVisual();
  };
  Window? owner=null;
  void Deactivate(object? sender,EventArgs e){if(!outside)Cancel();}
  Loaded+=(_,_)=>{
   owner=Window.GetWindow(this);
   if(owner!=null)owner.Deactivated+=Deactivate;
   if(IsVisible)timer.Start();
   if(saved==null && initial=="wave" && Ledges.Length>0)Settle(Environment.TickCount64);
   else if(!Play(initial,Environment.TickCount64))Act(quiet?"":initial);
  };
  IsVisibleChanged+=(_,_)=>{if(IsVisible&&IsLoaded)timer.Start();else{timer.Stop();Cancel();CloseDesktop();}};
  Unloaded+=(_,_)=>{if(owner!=null)owner.Deactivated-=Deactivate;owner=null;timer.Stop();Cancel();CloseDesktop();};
  BindInput(this,wardrobe);
  MouseEnter+=(_,_)=>LookUp();
  MouseRightButtonUp+=(_,e)=>{
   if(!Captured&&IsLoaded){e.Handled=true;SendToDesktop(wardrobe);}
  };
 }
 void BindInput(FrameworkElement source,Action wardrobe){
  source.MouseWheel+=(_,e)=>{
   if(Captured||HiddenInCorner)return;
   StopWalk();Cancel();zoom=Math.Clamp(zoom*Math.Pow(1.1,e.Delta/120d),.55,1.6);
   Place(feet);if(outside)PositionDesktop();SaveLayout();e.Handled=true;
  };
  source.MouseLeftButtonDown+=(_,e)=>{
   if(outside&&CatchStar(e.GetPosition(source),Environment.TickCount64)){e.Handled=true;return;}
   reminder=null;
   heldClip=clip?.Name;
   pullingStool=(heldClip=="stool"||outside&&(IsSitting&&dock==Dock.Taskbar||heldClip is "book" or "nap" or "watch" or "cook" or "fish" or "fire"))&&e.GetPosition(source).Y>ActualHeight*.65;
   bool wasTap=tap!=0;
   e.Handled=true;Cancel();StopWalk();Act("");
   if(e.ClickCount==2&&wasTap){
    if(outside){var owner=Window.GetWindow(Home);ReturnHome();if(owner.WindowState==WindowState.Minimized)owner.WindowState=WindowState.Normal;owner.Activate();}
    else wardrobe();
    return;
   }
   start=previous=Pointer(source,e);last=start.X;
   origin=outside?DesktopFeet():feet;
   pulledFromCorner=HiddenInCorner;
   if(pulledFromCorner)Act("hold");
   head=e.GetPosition(source).Y<ActualHeight*.39;foot=e.GetPosition(source).Y>ActualHeight*.66;
   velocity=default;travel=0;moved=false;down=sample=Environment.TickCount64;source.CaptureMouse();
  };
  source.MouseMove+=(_,e)=>{
   if(!Captured)return;
   Point p=Pointer(source,e);
   if(pullingStool&&action!="hold"&&Math.Abs(p.Y-start.Y)<ActualHeight*.09&&Math.Abs(p.X-start.X)>SystemParameters.MinimumHorizontalDragDistance){
    pullingStool=false;source.ReleaseMouseCapture();Play("fall",Environment.TickCount64);return;
   }
   if(action=="hold"){
    long now=Environment.TickCount64;
    if(now>sample){velocity=(p-previous)*(1000d/(now-sample));previous=p;sample=now;}
    Drag(origin+(p-start),p,wardrobe);
   }else if(moved||Math.Abs(p.X-start.X)>SystemParameters.MinimumHorizontalDragDistance||Math.Abs(p.Y-start.Y)>SystemParameters.MinimumVerticalDragDistance){
    moved=true;travel+=Math.Abs(p.X-last);yaw+=(p.X-last)*48/ActualWidth;last=p.X;
   }
  };
  source.MouseLeftButtonUp+=(_,e)=>{
   if(!Captured)return;
   long now=Environment.TickCount64;
   if(action=="hold"){
    if(outside&&!pulledFromCorner&&(Pointer(source,e)-start).Length<5){
     Act("");source.ReleaseMouseCapture();TogglePin(now);e.Handled=true;return;
    }
    var released=source.PointToScreen(e.GetPosition(source));
    bool desktopDrop=outside&&!Inside(Pointer(source,e));
    Act("");
    source.ReleaseMouseCapture();
    if(outside){
     if(HideAtCorner(released)){e.Handled=true;return;}
     if(desktopDrop){DockDesktop();e.Handled=true;return;}
     ReturnHome();
    }
    flying=!reduced&&LauncherSettings.Active.AvatarPhysics&&now-sample<90&&velocity.Length>450;
    if(flying)BeginThrow(velocity,now);
    Act(flying||reduced||!LauncherSettings.Active.AvatarPhysics?"":"land");if(flying||TryEdge(now))SaveLayout();else Settle();
   }else if(!moved)tap=now;
   else{
    SaveLayout();
    if(travel>Math.Abs(last-start.X)+ActualWidth*.25&&travel>ActualWidth*.75&&travel>ActualWidth*.0008*(now-down))Act("dizzy");
   }
   if(source.IsMouseCaptured)source.ReleaseMouseCapture();e.Handled=true;
  };
  source.LostMouseCapture+=(_,_)=>{if(action=="hold"){Act("");SaveLayout();}};
 }
 static readonly int[] Heart={54,127,127,62,28,8},Star={8,28,127,62,28,54,34};
 static void Pixel(DrawingContext dc,double x,double y,bool heart){
  var rows=heart?Heart:Star;
  for(int i=0;i<rows.Length;i++)for(int j=0;j<7;j++)if((rows[i]&(1<<j))!=0)
   dc.DrawRectangle(heart?Brushes.DeepPink:Brushes.Gold,null,new Rect(x+(j-3)*.48,y+(i-3)*.48,.52,.52));
 }
 void Bubble(DrawingContext dc,string message){
  dc.DrawRoundedRectangle(Brushes.White,null,new Rect(-12,-40,24,5),2,2);
  var text=new FormattedText(message,System.Globalization.CultureInfo.CurrentCulture,FlowDirection.LeftToRight,
   new Typeface("Microsoft YaHei"),2.6,Brushes.MidnightBlue,VisualTreeHelper.GetDpi(this).PixelsPerDip);
  dc.DrawText(text,new Point(-text.Width/2,-37.5-text.Height/2));
 }
 protected override HitTestResult? HitTestCore(PointHitTestParameters p){
  bool sleeping=clip?.Name is "bed" or "roll";
  if(outside||p.HitPoint.Y>ActualHeight*.885||Math.Abs(p.HitPoint.X-ActualWidth/2)>ActualWidth*(sleeping?.45:.27))return null;
  if(sleeping&&p.HitPoint.Y<ActualHeight*.44)return null;
  if(Parent is Canvas canvas){
   foreach(var button in Controls){
    if(button.IsVisible&&new Rect(button.RenderSize).Contains(TranslatePoint(p.HitPoint,button)))return null;
   }
  }
  return base.HitTestCore(p);
 }
 protected override void OnRender(DrawingContext dc){
  if(outside)return;
  if(Edge==EdgeAction.None){DrawAvatar(dc);return;}
  dc.PushClip(new RectangleGeometry(new Rect(-Canvas.GetLeft(this),-Canvas.GetTop(this),w,h)));
  DrawAvatar(dc);dc.Pop();
 }
 void DrawAvatar(DrawingContext dc){
  if(ActualWidth<=0)return;
  if(reminder!=null&&CanRemind())DrawReminder(dc,reminder);
  double t=(Environment.TickCount64-began)/1000d;
  if(action is "skin" or "cape"){
   double f=Math.Min(1,t/1.25);
   yaw=-4+(action=="cape"?24:48)*(.5-.5*Math.Cos(f*Math.PI));
   if(f==1)action="";
  }
  double scale=ActualWidth/46*(1-.22*Canopy);
  if(!outside)dc.DrawRectangle(Brushes.Transparent,null,new Rect(ActualWidth*.16,ActualHeight*.12,ActualWidth*.68,ActualHeight*.8));
  dc.PushTransform(new TranslateTransform(ActualWidth/2,ActualHeight*.885));
  dc.PushTransform(new ScaleTransform(scale,scale));
  if(clip is {} current){
   RenderClip(dc,current,Math.Clamp((int)((Environment.TickCount64-clipStart)*12/1000),0,current.Count-1));
   dc.Pop();dc.Pop();return;
  }
  if(Canopy>0)DrawCanopy(dc,Canopy);
  else if(!HiddenInCorner&&Edge==EdgeAction.None&&!(outside&&dock==Dock.Taskbar&&IsSitting))dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(50,22,30,62)),null,new Point(0,1),8,1);
  int pose=10;
  Transform motion=Transform.Identity;
  if(Edge==EdgeAction.Top)pose=70+(int)Math.Round(4*Math.Sin(t*5));
  else if(Edge!=EdgeAction.None)motion=new RotateTransform(Inward*reach*(15+3*Math.Sin(t*5)));
  else if(Canopy>0)pose=35+(int)Math.Round(2*Math.Sin(t*6));
  else if(restStart!=0){
   pose=bend<1?40+(int)Math.Round(8*bend):57+(reduced?0:(int)Math.Round(8*Math.Sin(4*t)));
   // Reserve the full dangling leg length above the OS taskbar.
   if(outside&&dock==Dock.Taskbar){
    DrawStool(dc);
    motion=new TranslateTransform(0,-2*bend);
   }else motion=new TranslateTransform(0,9*bend);
  }else if(action=="hold"){
   pose=35+(int)Math.Round(4*Math.Sin(17*t));
   if(pulledFromCorner&&!HiddenInCorner&&!reduced){
    motion=new RotateTransform(12*Math.Sin(15*t),0,-27);
    if(t<1.7)Bubble(dc,"哎呀，被发现了！");
   }
  }
  else if(starUntil!=0){
   DrawStar(dc,t);pose=24+(int)Math.Round(3*Math.Sin(6*t));
  }else if(action=="pin"&&t<2){
   Bubble(dc,pinned?"在这里玩！":"去散步啦！");
  }else if(action=="dance"&&t<2.2){
   double beat=Math.Sin(t*6*Math.PI/2.2);
   pose=70+(int)Math.Round(4*beat);
   motion=new TransformGroup{Children={new RotateTransform(10*beat),new TranslateTransform(0,-3*Math.Abs(beat))}};
   for(int i=0;i<6;i++)Pixel(dc,15*Math.Cos(i*Math.PI/3+t*2),-16+11*Math.Sin(i*Math.PI/3+t*2),false);
  }
  else if(curious){
   double lean=Math.Sin(Math.PI*Math.Clamp(t/3.6,0,1));
   motion=new RotateTransform(direction*lean*(14+3*Math.Sin(t*6)));
   pose=24+(int)Math.Round(3*Math.Sin(t*5));
   if(t>.35&&t<3.2)Bubble(dc,"里面有什么呀？");
  }
  else if(action=="wave"&&t<1.65){
   pose=21+(int)Math.Round(4.5+4.5*Math.Sin(13*t));Bubble(dc,"嗨，准备好了吗？");
  }else if(action=="dizzy"&&t<2.7){
   Bubble(dc,"晕啦晕啦！");motion=new RotateTransform(12*Math.Sin(10*t)*Math.Sin(t*1.163));
   for(int i=0;i<3;i++)Pixel(dc,6*Math.Cos(t*5+2.094*i),-34+Math.Sin(t*5+2.094*i),false);
  }else if(action=="heart"&&t<1.6){
   motion=new RotateTransform(6*Math.Sin(t*1.96));
   for(int i=-1;i<=1;i++)Pixel(dc,5*i,-34-3*t+Math.Abs(i),true);
  }else if(action=="land"&&t<.4)motion=new ScaleTransform(1,1-.13*Math.Sin(t*7.854));
  else{
   if(action is not ("skin" or "cape"))action="";
   if(!reduced&&walking){
    double step=Math.Sin(outside?stride:t*7);
    pose=10+(int)Math.Round(6*step);
    motion=new TranslateTransform(0,-Math.Abs(step)*.6);
   }
  }
  dc.PushTransform(motion);dc.PushTransform(new TranslateTransform(-12,-33));
  double facing=Edge==EdgeAction.Top?0:Edge!=EdgeAction.None?Inward*3:walking?direction*8:restStart!=0?-3:yaw;
  if(HiddenInCorner)facing=-hiddenCorner*(3+(reduced?0:Math.Sin(t*2)));
  if(curious)facing=direction*6;
  if(starUntil!=0)facing=Math.Sign(star.X)*5;
  if(action=="dance"&&t<2.2){double u=t/2.2;facing=48*u*u*(3-2*u);}
  int pos=(pose*48+((int)Math.Round(facing)%48+48)%48)*27*14;
  foreach(var face in faces)for(int i=0;i<14;i++)face[i]=atlas[pos++];
  DrawFaces(dc,HiddenInCorner?faces.Where(f=>f[0]==0&&f[3]>0).ToArray():faces);
  dc.Pop();dc.Pop();dc.Pop();dc.Pop();
 }
}
