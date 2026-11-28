using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace DMLauncher;
public partial class MainWindow
{
 void PopulateLocalWorlds(StackPanel body,GameInstance instance) => PopulateManagedWorlds(body, instance);
}
