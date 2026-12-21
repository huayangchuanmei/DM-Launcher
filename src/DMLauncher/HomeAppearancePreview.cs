using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace DMLauncher;
public partial class MainWindow {
 MainWindow? appearancePreviewOwner;
 // Render the actual home, including the selected instance and real viewport proportions.
 // Isolated settings prevent a draft from changing the user's persisted preferences.
 sealed class HomeAppearancePreview : IDisposable {
  readonly MainWindow owner;
  readonly string directory=Path.Combine(Path.GetTempPath(),"dm-appearance-preview-"+Guid.NewGuid().ToString("N"));
  MainWindow? window;
  internal HomeAppearancePreview(MainWindow owner){this.owner=owner;}
  internal BitmapSource Render(LauncherOptions draft){
   try {
    LauncherSettings.Save(directory,draft with{GameWelcomeSeen=true,InterfaceAnimation=false});
    if(window is null){window=new MainWindow(directory){ShowInTaskbar=false,ShowActivated=false,WindowStartupLocation=WindowStartupLocation.Manual};}
    window.library=owner.library;window.microsoftSession=owner.microsoftSession;window.offlineHomeMode=owner.offlineHomeMode;window.appearancePreviewOwner=owner;
    window.Width=Math.Max(960,owner.ActualWidth);window.Height=Math.Max(640,owner.ActualHeight);
    window.ApplyAccent(draft.Accent);window.LoadBackground();
    if(draft.ThemePreset.Length==0)window.Scenery.Background=owner.Scenery.Background?.CloneCurrentValue();
    window.Scenery.Opacity=draft.BackgroundOpacity;
    window.Show("启动");
    window.Surface.BeginAnimation(OpacityProperty,null);
    var root=(FrameworkElement)window.Content;
    // Never show the renderer: even an offscreen Window can intercept input when
    // its inherited WindowStartupLocation is CenterScreen. Layout the visual tree
    // directly, without creating or displaying a native window.
    var size=new Size(window.Width,window.Height);root.Measure(size);root.Arrange(new Rect(size));root.UpdateLayout();
    var bitmap=new RenderTargetBitmap(Math.Max(1,(int)root.ActualWidth),Math.Max(1,(int)root.ActualHeight),96,96,PixelFormats.Pbgra32);bitmap.Render(root);bitmap.Freeze();return bitmap;
   } finally {LauncherSettings.Load(owner.data);}
  }
  public void Dispose(){
   window?.Close();window=null;
   // Only remove the known draft files, never recurse into an unexpected directory.
   foreach(var name in new[]{"launcher-settings.json","launcher-settings.json.tmp"}){var file=Path.Combine(directory,name);if(File.Exists(file))File.Delete(file);}
   if(Directory.Exists(directory)&&!Directory.EnumerateFileSystemEntries(directory).Any())Directory.Delete(directory);
  }
 }
}
