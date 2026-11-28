using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;
using Microsoft.Win32;
namespace DMLauncher;
public partial class MainWindow
{
 void PopulateGlobalGameSettings(StackPanel body) => PopulateSavedLaunchSettings(body);
 Border GlobalGameField(string label,UIElement editor,UIElement? tail=null,double height=64,double labelWidth=160)
 {
  var row=new Grid{MinHeight=height};row.ColumnDefinitions.Add(new(){Width=new GridLength(labelWidth)});row.ColumnDefinitions.Add(new());row.ColumnDefinitions.Add(new(){Width=GridLength.Auto});row.Children.Add(new TextBlock{Text=label,FontSize=15,FontWeight=FontWeights.SemiBold,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,16,0)});if(editor is FrameworkElement element)element.VerticalAlignment=VerticalAlignment.Center;Grid.SetColumn(editor,1);row.Children.Add(editor);if(tail is not null){if(tail is FrameworkElement last)last.VerticalAlignment=VerticalAlignment.Center;Grid.SetColumn(tail,2);row.Children.Add(tail);}return new Border{Child=row,BorderBrush=new SolidColorBrush(Color.FromRgb(220,230,244)),BorderThickness=new Thickness(0,0,0,1)};
 }
 CheckBox PreviewSwitch(string label,bool value)
 {
  var check=new CheckBox{Content=label,IsChecked=value,FontSize=14,VerticalAlignment=VerticalAlignment.Center};
  var panel=new FrameworkElementFactory(typeof(StackPanel));panel.SetValue(StackPanel.OrientationProperty,Orientation.Horizontal);
  var track=new FrameworkElementFactory(typeof(Border),"Track");track.SetValue(FrameworkElement.WidthProperty,40d);track.SetValue(FrameworkElement.HeightProperty,22d);track.SetValue(Border.CornerRadiusProperty,new CornerRadius(11));track.SetValue(Border.BackgroundProperty,new SolidColorBrush(Color.FromRgb(165,183,209)));track.SetValue(Border.BorderThicknessProperty,new Thickness(1));track.SetValue(Border.BorderBrushProperty,Brushes.Transparent);
  var dot=new FrameworkElementFactory(typeof(Border),"Dot");dot.SetValue(FrameworkElement.WidthProperty,16d);dot.SetValue(FrameworkElement.HeightProperty,16d);dot.SetValue(Border.CornerRadiusProperty,new CornerRadius(8));dot.SetValue(Border.BackgroundProperty,Brushes.White);dot.SetValue(FrameworkElement.MarginProperty,new Thickness(2));dot.SetValue(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Left);track.AppendChild(dot);panel.AppendChild(track);
  var content=new FrameworkElementFactory(typeof(ContentPresenter));content.SetBinding(ContentPresenter.ContentProperty,new Binding("Content"){RelativeSource=new RelativeSource(RelativeSourceMode.TemplatedParent)});content.SetValue(FrameworkElement.MarginProperty,new Thickness(8,0,0,0));content.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);panel.AppendChild(content);var template=new ControlTemplate(typeof(CheckBox)){VisualTree=panel};var on=new Trigger{Property=ToggleButton.IsCheckedProperty,Value=true};on.Setters.Add(new Setter(Border.BackgroundProperty,blue,"Track"));on.Setters.Add(new Setter(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Right,"Dot"));template.Triggers.Add(on);var focus=new Trigger{Property=UIElement.IsKeyboardFocusedProperty,Value=true};focus.Setters.Add(new Setter(Border.BorderBrushProperty,new SolidColorBrush(Color.FromRgb(0,193,255)),"Track"));template.Triggers.Add(focus);check.Template=template;return check;
 }
}
