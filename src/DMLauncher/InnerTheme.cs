using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
namespace DMLauncher;
public partial class MainWindow {
 void ApplyInnerTheme(DependencyObject element){
  if(ReferenceEquals(element,HeaderFrame)||element is FrameworkElement marked&&Equals(marked.Tag,"ThemeColorSwatch"))return;
  if(CurrentTheme is not { } preset)return;
  var accent=((SolidColorBrush)blue).Color;
  var neutral=Color.FromRgb(32,49,60);
  bool Cool(Color c)=>c.A>0&&c.B>c.R+12&&c.B>c.G+8;
  Color Map(Color c,bool foreground){
   if(!Cool(c))return c;
   var target=foreground?neutral:Color.FromRgb((byte)(accent.R*.10+255*.90),(byte)(accent.G*.10+255*.90),(byte)(accent.B*.10+255*.90));
   target.A=c.A;return target;
  }
  Brush? ConvertBrush(Brush? b,bool foreground){
   if(b is SolidColorBrush preserved&&preserved.Color==accent)return b;
   if(b is SolidColorBrush solid&&Cool(solid.Color))return new SolidColorBrush(Map(solid.Color,foreground)){Opacity=solid.Opacity};
   if(b is LinearGradientBrush gradient&&gradient.GradientStops.Any(x=>Cool(x.Color))){var clone=gradient.CloneCurrentValue();foreach(var stop in clone.GradientStops)stop.Color=Map(stop.Color,foreground);return clone;}
   return b;
  }
  bool Semantic(Color c)=>(c.R>150&&c.R>c.G*1.35&&c.R>c.B*1.35)||(c.G>100&&c.G>c.R*1.5&&c.G>c.B*1.3);
  Brush? TextInk(Brush? brush){if(brush is SolidColorBrush b&&b.Color.A>0&&!Semantic(b.Color)&&!(b.Color.R>235&&b.Color.G>235&&b.Color.B>235))return new SolidColorBrush(neutral);return brush;}
  if(element is Button link&&link.Template==TryFindResource("SectionLink"))return;
  if(element is TextBlock text)text.Foreground=TextInk(text.Foreground);
  if(element is Control control){control.Foreground=TextInk(control.Foreground);control.Background=ConvertBrush(control.Background,false);control.BorderBrush=ConvertBrush(control.BorderBrush,false);}
  if(element is Border border){border.Background=ConvertBrush(border.Background,false);border.BorderBrush=ConvertBrush(border.BorderBrush,false);}
  if(element is Panel panel)panel.Background=ConvertBrush(panel.Background,false);
  if(element is Shape shape){shape.Stroke=ConvertBrush(shape.Stroke,true);shape.Fill=ConvertBrush(shape.Fill,true);}
  for(int i=0;i<VisualTreeHelper.GetChildrenCount(element);i++)ApplyInnerTheme(VisualTreeHelper.GetChild(element,i));
 }
}
