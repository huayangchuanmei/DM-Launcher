using System.Runtime.InteropServices;
namespace DMLauncher;
internal static class AutomaticMemory {
 [StructLayout(LayoutKind.Sequential)]struct Status{public uint Length,Load;public ulong Total,Available,TotalPage,AvailablePage,TotalVirtual,AvailableVirtual,Extended;}
 [DllImport("kernel32.dll",SetLastError=true)]static extern bool GlobalMemoryStatusEx(ref Status status);
 internal static (long Total,long Available) Read(){var status=new Status{Length=(uint)Marshal.SizeOf<Status>()};if(OperatingSystem.IsWindows()&&GlobalMemoryStatusEx(ref status))return ((long)(status.Total/1048576),(long)(status.Available/1048576));var total=GC.GetGCMemoryInfo().TotalAvailableMemoryBytes/1048576;return(total,total/2);}
 internal static int Calculate(long total,long available){available=Math.Clamp(available,0,total);var reserve=Math.Max(1024,total/10);var budget=Math.Max(0,available-reserve);var result=Math.Min(16384,Math.Min(available/2,budget));return (int)Math.Max(256,result/256*256);}
 internal static int Current(){var state=Read();if(state.Available<768)throw new System.IO.InvalidDataException("当前可用内存不足，请关闭其他程序后再启动游戏。");return Calculate(state.Total,state.Available);}
}
