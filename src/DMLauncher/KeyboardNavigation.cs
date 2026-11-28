using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace DMLauncher;

public partial class MainWindow
{
 readonly Stack<Action> pageHistory=new();
 Action? currentRoute;
 bool navigatingBack;
 void RememberRoute(string page,string? initial,Action<StackPanel>? content)
 {
  if(!navigatingBack && currentRoute is not null)pageHistory.Push(currentRoute);
  currentRoute=()=>ShowWorkspace(page,initial,content);
 }
 void HandleEscape(object sender,KeyEventArgs e)
 {
  if(e.Key!=Key.Escape)return;
  if(Keyboard.FocusedElement is ComboBox {IsDropDownOpen:true})return;
  Button? FindBack(DependencyObject parent)
  {
   for(var index=0;index<VisualTreeHelper.GetChildrenCount(parent);index++)
   {
    var child=VisualTreeHelper.GetChild(parent,index);
    if(child is FrameworkElement element && !element.IsVisible)continue;
    if(child is Button button && button.IsEnabled && button.Content is string label && (label.StartsWith("← 返回")||label.StartsWith("返回搜索")||label.StartsWith("返回上")))return button;
    if(FindBack(child) is {} found)return found;
   }
   return null;
  }
  if(FindBack(Surface) is {} back){back.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));e.Handled=true;return;}
  if(pageHistory.TryPop(out var route))
  {
   navigatingBack=true;try{route();}finally{navigatingBack=false;}
   e.Handled=true;
  }
 }
}
