using System.IO;
using System.Windows;
using System.Windows.Media;

namespace DMLauncher;

// Shared little-endian timeline. Only the player geometry has UVs. Props use pixel rectangles.
internal sealed class AvatarClip(string name,string title,int[] offsets)
{
 public string Name=>name;
 public string Title=>title;
 internal int Count=>offsets.Length;
 internal int Offset(int frame)=>offsets[frame];
 static readonly Lazy<byte[]> Data=new(()=>File.ReadAllBytes(Path.Combine(OutfitView.Assets,"activities.bin")));
 internal static byte[] Bytes=>Data.Value;
 static readonly Lazy<Dictionary<string,AvatarClip>> Clips=new(ReadIndex);
 internal static Dictionary<string,AvatarClip> All=>Clips.Value;
 static Dictionary<string,AvatarClip> ReadIndex(){
  var clips=new Dictionary<string,AvatarClip>();
  foreach(string line in File.ReadLines(Path.Combine(OutfitView.Assets,"activities.tsv"))){
   var parts=line.Split('	');
   int pos=int.Parse(parts[2]);var offsets=new int[int.Parse(parts[3])];
   for(int i=0;i<offsets.Length;i++){
    offsets[i]=pos;
    pos+=20+27*56+12*(BitConverter.ToUInt16(Bytes,pos+16)+BitConverter.ToUInt16(Bytes,pos+18));
    if(pos>Bytes.Length)throw new InvalidDataException();
   }
   clips.Add(parts[0],new(parts[0],parts[1],offsets));
  }
  return clips;
 }
 static readonly Dictionary<uint,Brush> Palette=new();
 internal static int Props(DrawingContext dc,int pos,int n){
  for(int j=0;j<n;j++,pos+=12){
   uint rgb=BitConverter.ToUInt32(Bytes,pos+8);
   if(!Palette.TryGetValue(rgb,out var brush)){
    brush=new SolidColorBrush(Color.FromRgb((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb));
    brush.Freeze();Palette.Add(rgb,brush);
   }
   dc.DrawRectangle(brush,null,new Rect(BitConverter.ToInt16(Bytes,pos)/32d,BitConverter.ToInt16(Bytes,pos+2)/32d,
    BitConverter.ToInt16(Bytes,pos+4)/32d,BitConverter.ToInt16(Bytes,pos+6)/32d));
  }
  return pos;
 }
}

internal static class AvatarEvents
{
 static readonly object Gate=new();
 static string? pending;
 static long until;
 internal static void Signal(string name){
  lock(Gate){pending=name;until=Environment.TickCount64+120000;}
 }
 internal static string? Take(){
  lock(Gate){var value=pending;pending=null;return Environment.TickCount64<until?value:null;}
 }
}

internal sealed partial class HomeCompanion
{
 AvatarClip? clip;
 long clipStart,lastPoke;
 int pokeCount,idleIndex,idleCursor;
 string? followUp;
 internal string Theme="";
 internal bool Routine=true;
 static readonly string[] Idle={"stool","drink","book","compass","kick","draw","fish","nap","look","chase","explore","cook","bread","carrot","meat"};
 static string ThemeAction(string theme)=>theme switch{
  "cream-cloud-island" or "seaside-holiday"=>"shore",
  "deep-space-station"=>"space","undersea-post-office"=>"bubble",
  "rainy-night-station"=>"rain","polar-cabin"=>"snow",
  "spring" or "spring-garden-expedition" or "meadow"=>"butterfly",
  "ember-oath" or "first-night-camp"=>"fire",_=>"mushroom"
 };
 string NextIdle(){
  int n=idleIndex++;
  if(n%5==0)return ThemeAction(Theme);
  int hour=DateTime.Now.Hour;
  if(n%5==2)return hour switch{<6 or >=23=>"bed",<9=>"apple",<12=>"explore",<15=>"nap",<18=>"fish",<20=>"cook",<22=>"book",_=>"torch"};
  return Idle[idleCursor++%Idle.Length];
 }
 internal string? CurrentClip=>clip?.Name;
 internal bool Play(string name,long now){
  if(name is "wave" or "skin" or "cape"||!AvatarClip.All.TryGetValue(name,out var value))return false;
  StopWalk();clip=value;clipStart=now;Act("activity");
  followUp=name is "bed" or "roll"?"stretch":name=="house"?"watch":name=="greet"?"five":null;
  if(outside)followUp=name switch{
   "kick"=>"dance","camera"=>"photo","mine"=>"soot","cook"=>"meat","fall"=>"scratch",
   "puzzle"=>"idea","nap"=>"stretch","scan"=>"repair",_=>followUp
  };
  return true;
 }
 void StopClip(){clip=null;followUp=null;}
 string? heldClip;
 bool pullingStool;
 long lastLook;
 void LookUp(){
  long now=Environment.TickCount64;
  if(!reduced&&Routine&&!Captured&&!outside&&!flying&&clip==null&&Edge==EdgeAction.None&&
     !walking&&restStart==0&&tap==0&&now-began>2800&&now-lastLook>20000){
   lastLook=now;Play("look",now);
  }
 }
 void Poke(bool head){
  long now=Environment.TickCount64;
  if(outside){DesktopPoke(heldClip,head,foot,now);return;}
  if(heldClip is "bed" or "roll"){Play(heldClip=="bed"?"roll":"stretch",now);heldClip=null;return;}
  if(head){Act("heart");return;}

  pokeCount=now-lastPoke<1800?pokeCount+1:1;lastPoke=now;
  if(pokeCount==1)Act("wave");
  else Play(pokeCount switch{2=>"back",3=>"shield",4=>"angry",5=>"puzzle",6=>"shock",_=>"idea"},now);
  if(pokeCount>=7)pokeCount=0;
 }
 bool UpdateClip(long now){
  if(clip!=null){
   if((now-clipStart)*12<clip.Count*1000L)return true;
   string? next=followUp;StopClip();
   if(next=="dance"){Celebrate(now);return true;}
   if(next!=null)return Play(next,now);
   Act("");nextWalk=now+(outside?Random.Shared.Next(3000,7001):1800);return false;
  }
  if(!outside&&!reduced&&tap==0&&Edge==EdgeAction.None&&now-began>1600&&AvatarEvents.Take() is string signal)
    return Play(signal,now);
  return false;
 }
 internal void RenderClip(DrawingContext dc,AvatarClip value,int index){
  byte[] data=AvatarClip.Bytes;int p=value.Offset(index);
  int back=BitConverter.ToUInt16(data,p+16),front=BitConverter.ToUInt16(data,p+18);
  double scale=BitConverter.ToSingle(data,p+12);
  int pos=p+20;
  foreach(var face in faces)for(int i=0;i<14;i++,pos+=4)face[i]=BitConverter.ToSingle(data,pos);
  pos=AvatarClip.Props(dc,pos,back);
  dc.PushTransform(new TranslateTransform(BitConverter.ToSingle(data,p),BitConverter.ToSingle(data,p+4)));
  dc.PushTransform(new RotateTransform(BitConverter.ToSingle(data,p+8)));
  dc.PushTransform(new ScaleTransform(scale,scale));
  dc.PushTransform(new TranslateTransform(-12,-33));
  DrawFaces(dc,faces);
  dc.Pop();dc.Pop();dc.Pop();dc.Pop();
  AvatarClip.Props(dc,pos,front);
 }
}
