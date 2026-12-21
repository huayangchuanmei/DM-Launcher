using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace DMLauncher;
public partial class MainWindow
{
 void InitializePopupUsability()
 {
  var resources=Application.Current.Resources;
  var item=new Style(typeof(MenuItem));
  item.Setters.Add(new Setter(Control.FontSizeProperty,14d));
  item.Setters.Add(new Setter(Control.FontFamilyProperty,FontFamily));
  item.Setters.Add(new Setter(FrameworkElement.MinHeightProperty,34d));
  item.Setters.Add(new Setter(FrameworkElement.MinWidthProperty,128d));
  item.Setters.Add(new Setter(Control.PaddingProperty,new Thickness(8,4,8,4)));
  item.Setters.Add(new Setter(Control.ForegroundProperty,new SolidColorBrush(Color.FromRgb(32,49,60))));
  resources[typeof(MenuItem)]=item;
  var menu=new Style(typeof(ContextMenu));
  menu.Setters.Add(new Setter(Control.FontSizeProperty,14d));
  menu.Setters.Add(new Setter(Control.FontFamilyProperty,FontFamily));
  menu.Setters.Add(new Setter(Control.PaddingProperty,new Thickness(5)));
  menu.Setters.Add(new Setter(Control.BackgroundProperty,Brushes.White));
  menu.Setters.Add(new Setter(Control.ForegroundProperty,new SolidColorBrush(Color.FromRgb(32,49,60))));
  resources[typeof(ContextMenu)]=menu;
  var tip=new Style(typeof(ToolTip));
  tip.Setters.Add(new Setter(Control.FontSizeProperty,14d));
  tip.Setters.Add(new Setter(Control.PaddingProperty,new Thickness(12,8,12,8)));
  resources[typeof(ToolTip)]=tip;
 }
 void SizePopupControls(Window window,bool normalizeText=true)
 {
  window.FontSize=16;window.Foreground=new SolidColorBrush(Color.FromRgb(32,49,60));
  var buttons=new Style(typeof(Button),(Style)FindResource(typeof(Button)));
  buttons.Setters.Add(new Setter(Control.FontSizeProperty,16d));
  buttons.Setters.Add(new Setter(FrameworkElement.MinHeightProperty,44d));
  buttons.Setters.Add(new Setter(Control.ForegroundProperty,new SolidColorBrush(Color.FromRgb(32,49,60))));
  window.Resources[typeof(Button)]=buttons;
  window.Resources[typeof(TextBox)]=FindResource(typeof(TextBox));
  if(normalizeText)window.Loaded+=(_,_)=>Normalize(window);
  static void Normalize(DependencyObject node)
  {
   if(node is TextBlock text && text.FontSize<14 && !text.FontFamily.Source.Contains("MDL2"))text.FontSize=14;
   if(node is TextBox input){input.FontSize=16;input.MinHeight=44;}
   for(int i=0;i<VisualTreeHelper.GetChildrenCount(node);i++)Normalize(VisualTreeHelper.GetChild(node,i));
  }
 }
}
