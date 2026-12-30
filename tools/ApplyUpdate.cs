using System;
using System.IO;
using System.Diagnostics;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Threading;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Reflection;
[assembly: AssemblyVersion("1.0.1.2")]
[assembly: AssemblyInformationalVersion("1.0.1")]
[assembly: AssemblyProduct("DM Launcher")]
[assembly: AssemblyTitle("DM Launcher Update")]
class ApplyUpdate {
 [STAThread] static int Main(string[] args){
  if(args.Length!=4)return 2;
  var root=Path.GetFullPath(args[1]).TrimEnd('\\')+"\\";
  var entry=root+"DMLauncher.exe";
  if(!File.Exists(entry)||!File.Exists(root+"DMDesktop.exe"))return 3;
  var work=root+".dm-update-"+Guid.NewGuid().ToString("N");
  var undo=new Stack<Action>();
  try{
   try{using(var p=Process.GetProcessById(int.Parse(args[0])))if(!p.WaitForExit(30000))throw new IOException("请退出启动器后重试。");}
   catch(ArgumentException){}
   Thread.Sleep(400);
   using(var f=File.OpenRead(args[2])){
    using(var sha=SHA256.Create())if(BitConverter.ToString(sha.ComputeHash(f)).Replace("-","").ToLowerInvariant()!=args[3])throw new InvalidDataException();
    f.Position=0;
    using(var zip=new ZipArchive(f,ZipArchiveMode.Read)){
     var files=new List<string>();string prefix=null;
     foreach(var e in zip.Entries){
      var parts=e.FullName.Split('/');
      if(parts.Length<2||!parts[0].StartsWith("DM-Launcher-")||(prefix!=null&&prefix!=parts[0]))throw new InvalidDataException();
      prefix=parts[0];
      var path=root;
      for(int i=1;i<parts.Length;i++){
       string part=parts[i];
       if(part.Length==0||part.TrimEnd(' ','.')!=part||part.IndexOfAny(Path.GetInvalidFileNameChars())>=0)throw new InvalidDataException();
       path=Path.Combine(path,part);
       if((File.Exists(path)||Directory.Exists(path))&&(File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException();
      }
      var name=path.Substring(root.Length);
      var staged=Path.Combine(work,"new",name);
      Directory.CreateDirectory(Path.GetDirectoryName(staged));
      using(var src=e.Open())using(var dst=File.Create(staged))src.CopyTo(dst);
      files.Add(name);
     }
     if(!files.Contains("DMLauncher.exe")||!files.Contains("DMDesktop.exe")||!files.Contains("DMLauncher.dll"))throw new InvalidDataException();
     foreach(var n in files){
      string dest=root+n,old=Path.Combine(work,"old",n);
      Directory.CreateDirectory(Path.GetDirectoryName(dest));
      if(File.Exists(dest)){
       Directory.CreateDirectory(Path.GetDirectoryName(old));
       File.Move(dest,old);
       undo.Push(delegate{File.Move(old,dest);});
      }
      File.Move(Path.Combine(work,"new",n),dest);
      undo.Push(delegate{File.Delete(dest);});
     }
    }
   }
   Process.Start(entry);
  }catch(Exception e){
   bool restored=true;while(undo.Count>0)try{undo.Pop()();}catch{restored=false;}
   MessageBox.Show("升级失败："+e.Message+(restored?"\n请重新打开启动器。":"\n请保留备份："+work));return 1;
  }
  try{Directory.Delete(work,true);File.Delete(args[2]);}catch(IOException){}catch(UnauthorizedAccessException){}
  return 0;
 }
}
