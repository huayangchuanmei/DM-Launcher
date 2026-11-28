using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace DMLauncher;
public partial class MainWindow
{
 void PopulateInstanceSettings(StackPanel body,GameInstance instance) => PopulateSavedLaunchSettings(body, instance);
 Grid SettingColumns(){var grid=new Grid();grid.ColumnDefinitions.Add(new(){Width=new GridLength(170)});grid.ColumnDefinitions.Add(new(){Width=new GridLength(122)});grid.ColumnDefinitions.Add(new());grid.ColumnDefinitions.Add(new(){Width=new GridLength(112)});return grid;}
}
