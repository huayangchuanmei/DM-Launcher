using System.ComponentModel;
using System.Net;
using System.Runtime.InteropServices;

namespace DMLauncher;

internal static class GameListenerOwner
{
 [DllImport("iphlpapi.dll",SetLastError=true)]
 static extern uint GetExtendedTcpTable(IntPtr table,ref int size,bool order,int family,int tableClass,uint reserved);
 internal static bool Owns(int processId,int port)
 =>Owns(processId,port,2)||Owns(processId,port,23);
 static bool Owns(int processId,int port,int family)
 {
  int size=0;
  var result=GetExtendedTcpTable(IntPtr.Zero,ref size,false,family,3,0);
  if(result!=122 && result!=0)throw new Win32Exception((int)result);
  var buffer=Marshal.AllocHGlobal(size);
  try
  {
   result=GetExtendedTcpTable(buffer,ref size,false,family,3,0);
   if(result!=0)throw new Win32Exception((int)result);
   var count=Marshal.ReadInt32(buffer);
   for(var index=0;index<count;index++)
   {
    var row=IntPtr.Add(buffer,4+index*(family==2?24:56));
    var encodedPort=(ushort)Marshal.ReadInt32(row,family==2?8:20);
    var localPort=(ushort)IPAddress.NetworkToHostOrder((short)encodedPort);
    if(localPort==port && Marshal.ReadInt32(row,family==2?20:52)==processId)return true;
   }
   return false;
  }
  finally{Marshal.FreeHGlobal(buffer);}
 }
}
