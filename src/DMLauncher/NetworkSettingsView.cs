using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Media;
namespace DMLauncher;
public partial class MainWindow
{
 void PopulateNetworkSettings(StackPanel body,int previewMode=0) => PopulateSavedNetworkSettings(body);
}
