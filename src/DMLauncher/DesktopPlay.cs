using System.Windows;
using System.Windows.Media;

namespace DMLauncher;

internal sealed partial class HomeCompanion
{
 static readonly string[] DesktopIdle={"stool","book","drink","fish","nap","draw","apple","compass","cook","watch","carrot",
  "scan","mine","house","camera","snow","fire","rain","mushroom","torch","bubble","paint","look","bread","repair","space"};
 static readonly string[] Games={"stars","five","photo","puzzle","stars","scratch","paint","shock","greet"};
 readonly List<string> bag=new();
 int idleNumber,gameNumber,rests,stars,bodyTaps;
 long starUntil,lastBodyTap;
 Point star;
 bool foot,pinned;
 string previousIdle="";
 internal bool IsPinned=>pinned;
 internal bool Celebrating=>action=="dance";
 internal Point? StarTarget=>starUntil==0?null:new Point(ActualWidth*(.5+star.X/46),ActualHeight*(.885+star.Y/46));
 internal void TogglePin(long now){
  StopWalk();pinned=!pinned;Act("pin");nextWalk=now+2500;
 }
 string DesktopRoutine(){
  if(idleNumber++==0)return "stool";
  if(idleNumber%5==2){
   string timed=DateTime.Now.Hour switch{
    <6 or >=23=>"bed", <9=>"bread", <12=>"fish", <14=>"cook", <16=>"nap", <19=>"camera", <21=>"fire", _=>"book"
   };
   if(previousIdle!=timed){bag.Remove(timed);return timed;}
  }
  if(bag.Count==0)bag.AddRange(DesktopIdle.OrderBy(_=>Random.Shared.Next()));
  int index=bag.Count>1&&bag[0]==previousIdle?1:0;
  var item=bag[index];bag.RemoveAt(index);return item;
 }
 void StartRoutine(long now){
  previousIdle=DesktopRoutine();rests++;Play(previousIdle,now);
 }
 internal void DesktopPoke(string? held,bool onHead,bool onFoot,long now){
  switch(held){
   case "bed":Play("roll",now);return;
   case "nap":case "roll":Play("stretch",now);return;
   case "camera":Play("photo",now);return;
   case "fish":Play("cook",now);return;
   case "angry":case "shock":onHead=true;break;
  }
  if(onHead){Act("heart");return;}
  if(onFoot){Play("kick",now);return;}
  bodyTaps=now-lastBodyTap<2600?bodyTaps+1:1;lastBodyTap=now;
  if(bodyTaps==3){bodyTaps=0;Play("angry",now);return;}
  if(bodyTaps==2){Play("shield",now);return;}
  var game=Games[gameNumber++%Games.Length];
  if(game=="stars"){stars=0;NextStar(now);}
  else Play(game,now);
 }
 void NextStar(long now){
  star=new((stars%2==0?1:-1)*Random.Shared.Next(12,16),Random.Shared.Next(-25,-9));
  starUntil=now+8000;Act("stars");
 }
 internal bool CatchStar(Point click,long now){
  if(StarTarget is not Point target||now>=starUntil||(click-target).Length>ActualWidth*6/46)return false;
  if(++stars==3){starUntil=0;Celebrate(now);}else NextStar(now);
  return true;
 }
 void Celebrate(long now){Act("dance");nextWalk=now+5100;}
 void DrawStar(DrawingContext dc,double t){
  Bubble(dc,$"点星星  {stars} / 3");
  double r=4.2+.35*Math.Sin(8*t);
  dc.DrawEllipse(Brushes.Indigo,new Pen(Brushes.White,.22),star,r,r);
  dc.DrawRectangle(Brushes.Gold,null,new Rect(star.X-2.8,star.Y-.8,5.6,1.6));
  dc.DrawRectangle(Brushes.Gold,null,new Rect(star.X-.8,star.Y-2.8,1.6,5.6));
  dc.DrawRectangle(Brushes.White,null,new Rect(star.X-.8,star.Y-.8,1.6,1.6));
 }
 void DrawStool(DrawingContext dc){
  dc.PushTransform(new ScaleTransform(bend,1,0,0));
  foreach(int x in new[]{-5,3})dc.DrawRectangle(Brushes.SaddleBrown,null,new Rect(x,-11,2,11));
  dc.DrawRectangle(Brushes.Sienna,null,new Rect(-7,-13,14,3));
  dc.DrawRectangle(Brushes.SandyBrown,null,new Rect(-7,-13,14,1));
  dc.Pop();
 }
}
