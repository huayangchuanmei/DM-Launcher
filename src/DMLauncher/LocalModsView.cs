using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
namespace DMLauncher;
public partial class MainWindow
{
 void PopulateLocalMods(StackPanel body,GameInstance instance) => PopulateManagedResources(body, instance, "Mod");
}
