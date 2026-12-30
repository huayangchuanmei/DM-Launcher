using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Automation;
namespace DMLauncher;
public partial class MainWindow
{
 void PopulateJavaManagement(StackPanel body,string? previewInstanceId=null) => PopulateSavedJavaManagement(body, previewInstanceId);
 TextBlock JavaText(string text,double size=14,bool bold=false){var label=T(text,size,bold);label.Margin=new Thickness(0,0,0,4);return label;}
 Border JavaPreviewPanel(UIElement content,double padding,bool accent=false)=>new(){
  Child=content,Padding=new Thickness(padding),Margin=new Thickness(0,10,0,0),
  CornerRadius=new CornerRadius(12),BorderThickness=new Thickness(1),
  BorderBrush=new SolidColorBrush(accent?ThemeSurface(255,.7):Color.FromRgb(216,227,232)),
  Background=new SolidColorBrush(accent?ThemeSurface(255,.95):Colors.White)
 };
}
