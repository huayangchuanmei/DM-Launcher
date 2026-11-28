using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;

namespace DMLauncher;

internal sealed class VersionBlockIconConverter : IValueConverter
{
 static readonly Dictionary<string, ImageSource> Icons = new();
 public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
 {
  var category = value as string ?? "";
  if (Icons.TryGetValue(category, out var cached)) return cached;
  var top = category switch
  {
   "正式版" => Color.FromRgb(91, 153, 58),
   "预览版" => Color.FromRgb(191, 129, 70),
   "愚人节版" => Color.FromRgb(244, 197, 48),
   _ => Color.FromRgb(142, 147, 142)
  };
  var side = category == "正式版" ? Color.FromRgb(125, 91, 59) : top;
  var drawing = new DrawingGroup();
  using (var context = drawing.Open())
  {
   Face(context, new Point(16, 1), new Vector(16, 8), new Vector(-16, 8), top, 1);
   Face(context, new Point(0, 9), new Vector(16, 8), new Vector(0, 20), side, .85);
   Face(context, new Point(16, 17), new Vector(16, -8), new Vector(0, 20), side, .63);
  }
  drawing.Freeze();
  var source = new DrawingImage(drawing);
  source.Freeze();
  Icons.Add(category, source);
  return source;
 }

 static void Face(DrawingContext context, Point origin, Vector horizontal, Vector vertical, Color color, double shade)
 {
  for (var y = 0; y < 8; y++)
   for (var x = 0; x < 8; x++)
   {
    var light = shade * (.85 + ((x * 17 + y * 31 + x * y) % 11) * .025);
    var brush = new SolidColorBrush(Color.FromRgb((byte)Math.Min(255, color.R * light),
     (byte)Math.Min(255, color.G * light), (byte)Math.Min(255, color.B * light)));
    var a = origin + horizontal * (x / 8d) + vertical * (y / 8d);
    var geometry = new StreamGeometry();
    using (var shape = geometry.Open())
    {
     shape.BeginFigure(a, true, true);
     shape.LineTo(a + horizontal / 8, true, false);
     shape.LineTo(a + horizontal / 8 + vertical / 8, true, false);
     shape.LineTo(a + vertical / 8, true, false);
    }
    context.DrawGeometry(brush, null, geometry);
   }
 }
 public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;
}
