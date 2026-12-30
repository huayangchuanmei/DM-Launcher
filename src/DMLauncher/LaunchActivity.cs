namespace DMLauncher;

internal sealed class LaunchActivity
{
 readonly Queue<string> lines=new();
 int stage;
 long last=Environment.TickCount64;
 static readonly string[] Labels=["正在初始化 Java 游戏进程","正在加载模组","正在初始化游戏数据","正在初始化图形窗口","正在加载游戏资源"];
 internal void Observe(string line)
 {
  if(string.IsNullOrWhiteSpace(line))return;
  bool Has(string text)=>line.Contains(text,StringComparison.OrdinalIgnoreCase);
  var next=Has("Reloading ResourceManager")?4:Has("Backend library")||Has("LWJGL version")?3:
   Has("Datafixer Bootstrap")||Has("Setting user:")?2:Has("Loading mod")||Has(" mods:")||Has("ModLauncher running")||Has("Fabric Loader")?1:0;
  lock(lines)
  {
   stage=Math.Max(stage,next);
   last=Environment.TickCount64;
   if(lines.Count>=32)lines.Dequeue();
   lines.Enqueue(line.Length>320?line[..320]+"…":line);
  }
 }
 internal (string Stage,long Silent,string? Text) Snapshot(bool expanded)
 {
  lock(lines)return (Labels[stage],(Environment.TickCount64-last)/1000,expanded?string.Join(Environment.NewLine,lines):null);
 }
}
