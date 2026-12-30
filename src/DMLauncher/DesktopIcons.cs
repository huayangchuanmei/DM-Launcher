using System.IO;
using System.Runtime.InteropServices;
using System.Windows;


namespace DMLauncher;

internal record DesktopIcon(Point Center,string Kind);
internal static class DesktopIcons
{
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]
 static extern IntPtr FindWindowEx(IntPtr parent,IntPtr after,string cls,string? title);
 [DllImport("user32.dll")]
 static extern bool IsWindowVisible(IntPtr hwnd);
 [DllImport("user32.dll")]
 static extern IntPtr WindowFromPoint(System.Drawing.Point pt);
 [DllImport("oleacc.dll")]
 static extern int AccessibleObjectFromWindow(IntPtr hwnd,uint id,ref Guid iid,[MarshalAs(UnmanagedType.Interface)] out object value);
 [DllImport("oleacc.dll")]
 static extern int AccessibleChildren([MarshalAs(UnmanagedType.Interface)] object parent,int start,int count,
  [Out,MarshalAs(UnmanagedType.LPArray,SizeParamIndex=2)]object[] children,out int obtained);
 static IntPtr ListHandle(){
  var host=FindWindowEx(0,0,"Progman",null);
  var worker=IntPtr.Zero;
  do{
   var view=FindWindowEx(host,0,"SHELLDLL_DefView",null);
   if(view!=0)return FindWindowEx(view,0,"SysListView32",null);
   host=worker=FindWindowEx(0,worker,"WorkerW",null);
  }while(host!=0);
  return 0;
 }
 internal static bool Visible(Point p)=>WindowFromPoint(new((int)p.X,(int)p.Y)) is var hwnd && hwnd!=0 && hwnd==ListHandle();
 internal static DesktopIcon[] Read(){
  try{
   var list=ListHandle();
   if(list==0||!IsWindowVisible(list))return [];
   var folders=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
   foreach(var root in new[]{Environment.SpecialFolder.DesktopDirectory,Environment.SpecialFolder.CommonDesktopDirectory}){
    var path=Environment.GetFolderPath(root);
    if(Directory.Exists(path))foreach(var dir in Directory.EnumerateDirectories(path))folders.Add(Path.GetFileName(dir));
   }
   var iid=new Guid("618736E0-3C3D-11CF-810C-00AA00389B71");
   if(AccessibleObjectFromWindow(list,0xfffffffc,ref iid,out object value)!=0)return [];
   dynamic accessible=value;
   var result=new List<DesktopIcon>();
   try{
    int count=accessible.accChildCount;
    var children=new object[count];
    if(AccessibleChildren(value,0,count,children,out int obtained)<0)return [];
    for(int j=0;j<obtained;j++){
     if(children[j]==null)continue;
     dynamic node=children[j] is int?value:children[j];
     int i=children[j] is int id?id:0;
     try{
     int x=0,y=0,w=0,h=0;
     node.accLocation(out x,out y,out w,out h,i);
     if(w<=0||h<=0)continue;
     var r=new Rect(x,y,w,h);
     string name=node.accName[i]??"";
     var kind=folders.Contains(name)?"folder":Path.GetExtension(name).ToLowerInvariant() switch{
      ".jpg" or ".png" or ".jpeg" or ".webp" or ".svg"=>"photo",
      ".txt" or ".docx" or ".pdf" or ".md"=>"book",
      ".zip" or ".7z" or ".rar"=>"puzzle",
      ".exe" or ".lnk"=>"repair",
      ".mp4" or ".mp3" or ".wav"=>"five",
      _=>"look"
     };
     result.Add(new(new(r.Left+r.Width/2,r.Top+r.Height*.32),kind));
     }catch(ArgumentException){continue;}
     finally{if(children[j] is not int&&Marshal.IsComObject(children[j]))Marshal.ReleaseComObject(children[j]);}
    }
   }finally{Marshal.ReleaseComObject(value);}
   return result.ToArray();
  }catch(Exception ex){
   // Explorer can restart between discovery and enumeration. Keep roaming.
   System.Diagnostics.Debug.WriteLine(ex.GetType().Name);
   return [];
  }
 }
}
