using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace DMLauncher;

// Windows closes this handle even if the launcher crashes; only assigned child
// processes are terminated, never another application's networking processes.
internal sealed class OwnedProcessJob : IDisposable
{
 readonly SafeFileHandle handle;
 internal OwnedProcessJob()
 {
  handle=CreateJobObject(IntPtr.Zero,null);
  if(handle.IsInvalid)throw new Win32Exception(Marshal.GetLastWin32Error());
  var limits=new ExtendedLimits{Basic=new BasicLimits{Flags=0x2000}};
  if(!SetInformationJobObject(handle,9,ref limits,Marshal.SizeOf<ExtendedLimits>())){var error=Marshal.GetLastWin32Error();handle.Dispose();throw new Win32Exception(error);}
 }
 internal void Attach(Process process){if(!AssignProcessToJobObject(handle,process.Handle))throw new Win32Exception(Marshal.GetLastWin32Error());}
 public void Dispose()=>handle.Dispose();
 [StructLayout(LayoutKind.Sequential)] struct BasicLimits{public long ProcessTime,JobTime;public uint Flags;public UIntPtr MinimumWorkingSet,MaximumWorkingSet;public uint ActiveProcesses;public UIntPtr Affinity;public uint Priority,Scheduling;}
 [StructLayout(LayoutKind.Sequential)] struct IoCounters{public ulong ReadOperations,WriteOperations,OtherOperations,ReadBytes,WriteBytes,OtherBytes;}
 [StructLayout(LayoutKind.Sequential)] struct ExtendedLimits{public BasicLimits Basic;public IoCounters Io;public UIntPtr ProcessMemory,JobMemory,PeakProcessMemory,PeakJobMemory;}
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern SafeFileHandle CreateJobObject(IntPtr attributes,string? name);
 [DllImport("kernel32.dll",SetLastError=true)] [return:MarshalAs(UnmanagedType.Bool)] static extern bool SetInformationJobObject(SafeFileHandle job,int information,ref ExtendedLimits limits,int size);
 [DllImport("kernel32.dll",SetLastError=true)] [return:MarshalAs(UnmanagedType.Bool)] static extern bool AssignProcessToJobObject(SafeFileHandle job,IntPtr process);
}
