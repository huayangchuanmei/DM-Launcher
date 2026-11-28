using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace DMLauncher;
public partial class MainWindow
{
 void PopulateLocalShaders(StackPanel body,GameInstance instance) => PopulateManagedResources(body, instance, "光影包");
}
