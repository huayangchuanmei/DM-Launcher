using System.Windows;
using System.Windows.Media;
namespace DMLauncher;
public partial class MainWindow
{
 void ApplyFontScale(int percent)
 {
  var scale=Math.Clamp(percent,90,120)/100d;
  Surface.LayoutTransform=scale==1?Transform.Identity:new ScaleTransform(scale,scale);
 }
}
