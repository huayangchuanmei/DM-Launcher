using System.Windows;
using System.Windows.Media;

namespace DMLauncher;

// Keep the schedule when the launcher recreates its home page.
internal sealed class AvatarReminders
{
 static readonly string[][] Lines=[
  ["起来走两步吧，我陪你！","坐久啦，去窗边站一会儿？","去接杯水，顺便散个步吧。","换个姿势，让肩膀放松一下。","趁我守着，起来活动活动吧。","站起来伸个大大的懒腰吧！"],
  ["我举杯啦，你也喝口水吧！","水杯空了吗？去续一杯吧。","先喝两口水，回来接着玩。","忙了这么久，别忘了喝水呀。","给水杯一个上场的机会吧！","碰个杯吧，我这杯是白开水。"],
  ["一起慢慢转两圈肩膀吧。","张开手，再握拳，跟我来！","下一局之前，先活动下手腕？","脚尖点点地，跟我打个拍子！","今天想不想出去散个步？","抬头看会儿远处的风景吧。"],
  ["出门前，记得看一眼天气。","如果预报有雨，带把伞呀。","早晚出门，先看看温差吧。","风大的话，记得拉好外套。","要是外面晒，别忘了遮阳。","准备出门？看看窗外再选衣服。"],
  ["今天的小进步，我可看见啦。","给你一颗星，今天辛苦了！","这一局没关系，慢慢来。","你歇一会儿，我负责站岗。","不用满分，也值得庆祝呀！","今天的快乐，分你一大半！","有你在，方块世界热闹多了。","先抱抱你，再想下一步。"]
 ];
 readonly Queue<int> categories=new();
 readonly Queue<string>[] messages=Lines.Select(_=>new Queue<string>()).ToArray();
 int interval=-1,lastCategory=-1;
 long due;
 internal void Configure(int minutes,long now){
  if(interval==minutes)return;
  interval=minutes;due=now+minutes*60000L;
 }
 internal string? Take(long now){
  if(interval<=0||now<due)return null;
  due=now+interval*60000L;
  if(categories.Count==0){
   var order=Enumerable.Range(0,Lines.Length).ToArray();
   Random.Shared.Shuffle(order);
   if(order[0]==lastCategory)(order[0],order[1])=(order[1],order[0]);
   foreach(int index in order)categories.Enqueue(index);
  }
  lastCategory=categories.Dequeue();
  var queue=messages[lastCategory];
  if(queue.Count==0)foreach(var line in Lines[lastCategory].OrderBy(_=>Random.Shared.Next()))queue.Enqueue(line);
  return queue.Dequeue();
 }
}

internal sealed partial class HomeCompanion
{
 internal AvatarReminders? Reminders;
 string? reminder;
 long reminderUntil;
 bool CanRemind()=>!Captured&&!HiddenInCorner&&!walking&&!flying&&!curious&&tap==0&&clip==null&&
  Edge==EdgeAction.None&&action is "" or "rest" or "walk";
 internal void UpdateReminder(long now){
  if(Reminders==null)return;
  if(reminder!=null){
   if(now<reminderUntil&&CanRemind())return;
   reminder=null;InvalidateVisual();return;
  }
  if(!CanRemind()||(!outside&&Window.GetWindow(this)?.WindowState==WindowState.Minimized))return;
  if(Reminders.Take(now) is not string line)return;
  reminder=line;reminderUntil=now+8000;
  if(!reduced||!IsSitting)nextWalk=Math.Max(nextWalk,reminderUntil+500);
  InvalidateVisual();
 }
 void DrawReminder(DrawingContext dc,string message){
  double font=Math.Clamp(ActualWidth*.052,10,16);
  var text=new FormattedText(message,System.Globalization.CultureInfo.CurrentUICulture,
   FlowDirection.LeftToRight,new Typeface("Microsoft YaHei UI"),font,Brushes.MidnightBlue,
   VisualTreeHelper.GetDpi(mirror??(Visual)this).PixelsPerDip);
  double width=Math.Min(Math.Max(48,ActualWidth-16),text.Width+font*1.6);
  text.MaxTextWidth=width;text.TextAlignment=TextAlignment.Center;
  double height=text.Height+font*.72;
  double center=ActualWidth/2;
  double top=Math.Max(1,ActualHeight*(IsSitting&&dock!=Dock.Taskbar?.30:.145)-height-5);
  dc.DrawRoundedRectangle(Brushes.White,new Pen(Brushes.Lavender,1),
   new Rect(center-width/2-6,top,width+12,height),height*.4,height*.4);
  dc.DrawText(text,new Point(center-width/2,top+font*.36));
 }
}
