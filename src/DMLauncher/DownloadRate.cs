namespace DMLauncher;
internal static class DownloadRate
{
 static readonly object Gate=new();
 static long second=-1, bytes, previous;
 public static void Add(int n)
 {
  lock(Gate){
   long now=Environment.TickCount64/1000;
   if(now!=second){previous=now==second+1?bytes:0;bytes=0;second=now;}
   bytes+=n;
  }
 }
 public static string Current {
  get {lock(Gate){Add(0);return previous>=1048576?$"{previous/1048576d:F2} MB/s":$"{previous/1024d:F1} KB/s";}}
 }
}
