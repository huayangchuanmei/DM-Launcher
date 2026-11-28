using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace DMLauncher;
public partial class MainWindow
{
 void PopulateLocalResourcePacks(StackPanel body,GameInstance instance) => PopulateManagedResources(body, instance, "资源包");
}
