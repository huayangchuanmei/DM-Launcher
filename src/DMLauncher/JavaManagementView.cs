using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Automation;
namespace DMLauncher;
public partial class MainWindow
{
 void PopulateJavaManagement(StackPanel body,string? previewInstanceId=null) => PopulateSavedJavaManagement(body, previewInstanceId);
 TextBlock JavaText(string text,double size=14,bool bold=false){var label=T(text,size,bold);label.Margin=new Thickness(0,0,0,4);return label;}
 Border JavaPreviewPanel(UIElement content,double padding,bool accent=false)=>new(){Child=content,Padding=new Thickness(padding),Margin=new Thickness(0,8,0,0),CornerRadius=new CornerRadius(10),BorderThickness=new Thickness(1),BorderBrush=new SolidColorBrush(Color.FromRgb(accent?(byte)170:(byte)211,accent?(byte)201:(byte)225,250)),Background=new SolidColorBrush(Color.FromArgb(SurfaceAlpha(accent?(byte)95:(byte)90),accent?(byte)175:(byte)255,accent?(byte)207:(byte)255,255))};
}
