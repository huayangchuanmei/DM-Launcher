using System.IO;
namespace DMLauncher;
public static class LocalBackgroundImage
{
 // Caller decodes these exact bytes before committing. This store preserves the original encoding.
 public static void Save(string directory,byte[] decodedImageBytes)
 {
  ArgumentNullException.ThrowIfNull(decodedImageBytes);if(decodedImageBytes.Length==0||decodedImageBytes.Length>52428800)throw new ArgumentException("图片为空或超过50 MiB保存上限。",nameof(decodedImageBytes));
  Directory.CreateDirectory(directory);var temporary=Path.Combine(directory,"background-"+Guid.NewGuid().ToString("N")+".tmp");try{File.WriteAllBytes(temporary,decodedImageBytes);File.Move(temporary,Path.Combine(directory,"arctic-background"),true);}finally{if(File.Exists(temporary))File.Delete(temporary);}
 }
}
