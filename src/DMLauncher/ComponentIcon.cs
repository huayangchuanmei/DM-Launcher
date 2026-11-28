using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace DMLauncher;

public partial class MainWindow
{
 static FrameworkElement ComponentIcon(string component)
 {
  var pattern = component switch
  {
   "Forge" => new[] { "00000000", "01111110", "11111111", "00111100", "00011000", "00111100", "01111110", "00000000" },
   "NeoForge" => new[] { "01000010", "01100110", "11111111", "11211211", "11111111", "01122110", "00111100", "00011000" },
   "Fabric" => new[] { "00011100", "00111110", "01111111", "11111110", "11111100", "01111000", "00110000", "00000000" },
   _ => new[] { "00111100", "01122110", "11211211", "12111121", "12111121", "11211211", "01122110", "00111100" }
  };
  var color = component switch { "Forge" => "#626F7D", "NeoForge" => "#D98646", "Fabric" => "#C7B88E", _ => "#E9BC38" };
  var brush = (Brush)new BrushConverter().ConvertFromString(color)!;
  var canvas = new Canvas { Width = 32, Height = 32, Margin = new Thickness(0, 0, 12, 0) };
  for (var y = 0; y < 8; y++)
   for (var x = 0; x < 8; x++)
   {
    if (pattern[y][x] == '0') continue;
    var pixel = new Rectangle { Width = 4, Height = 4, Fill = pattern[y][x] == '2' ? Brushes.WhiteSmoke : brush };
    Canvas.SetLeft(pixel, x * 4);
    Canvas.SetTop(pixel, y * 4);
    canvas.Children.Add(pixel);
   }
  return canvas;
 }
 static object ComponentVersionContent(string kind, string label)
 {
  var row = new StackPanel { Orientation = Orientation.Horizontal };
  row.Children.Add(ComponentIcon(kind));
  row.Children.Add(new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center });
  return row;
 }
}
