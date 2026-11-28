using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace DMLauncher;

public partial class MainWindow
{
 void ShowAccountAuthorizationPreview()
 {
  var overlay = new Grid { Background = new SolidColorBrush(Color.FromArgb(108, 28, 42, 70)) };
  Panel.SetZIndex(overlay, 20);
  KeyboardNavigation.SetTabNavigation(overlay, KeyboardNavigationMode.Cycle);
  var body = S();
  body.Children.Add(T("在浏览器中完成登录", 24, true));
  body.Children.Add(T("流程预览 · 浏览器授权待接入。", 14));
  var steps = new[] { "在微软官方页面选择账号", "完成授权后返回启动器", "检查游戏资格与多人权限" };
  for (var i = 0; i < steps.Length; i++)
   body.Children.Add(GlobalGameField($"{i + 1}", new TextBlock { Text = steps[i], FontSize = 14 }, null, 34, 32));
  body.Children.Add(JavaPreviewPanel(T("当前状态：授权流程预览", 14, true), 10, true));
  var actions = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
  var browser = B("重新打开登录页", () => { }, true);
  browser.IsEnabled = false;
  actions.Children.Add(browser);
  void Close() => Surface.Children.Remove(overlay);
  var close = B("关闭预览", Close);
  actions.Children.Add(close);
  body.Children.Add(actions);
  var card = new Border { Child = body, Width = 440, Padding = new Thickness(22), CornerRadius = new CornerRadius(14),
   Background = new SolidColorBrush(Color.FromRgb(244, 248, 255)), BorderBrush = Brushes.White, BorderThickness = new Thickness(1),
   HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
  AutomationProperties.SetAutomationId(card, "AccountAuthorizationPreview");
  overlay.Children.Add(card);
  overlay.PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) { Close(); e.Handled = true; } };
  Surface.Children.Add(overlay);
  close.Focus();
 }

 void PopulateAccountEntitlementPreview(StackPanel body)
 {
  body.Children.Clear();
  body.Children.Add(T("设置  /  账号  /  游戏资格", 13));
  body.Children.Add(T("账号与游戏身份", 28, true));
  body.Children.Add(JavaPreviewPanel(T("微软账号 · 资格缺失状态预览", 18, true), 12));
  AccountStateRow(body, "登录会话", "未读取实际账号");
  AccountStateRow(body, "Java版游戏资格", "未检测到 · 预览", true);
  AccountStateRow(body, "多人游戏权限", "未检查");
  var warning = T("未检测到 Java 版游戏资格", 16, true);
  warning.Margin = new Thickness(0);
  warning.Foreground = Brushes.SaddleBrown;
  body.Children.Add(new Border { Child = warning, Padding = new Thickness(12), CornerRadius = new CornerRadius(8),
   Margin = new Thickness(0, 12, 0, 8), Background = new SolidColorBrush(Color.FromRgb(255, 240, 216)) });
  body.Children.Add(T("这是资格缺失的界面预览。实际资格将由授权后的账号检查确定。", 13));
  var actions = new WrapPanel();
  var check = B("重新检查资格", () => { }, true);
  check.IsEnabled = false;
  actions.Children.Add(check);
  var join = B("加入已验证房间", () => { });
  join.IsEnabled = false;
  actions.Children.Add(join);
  actions.Children.Add(B("返回账号概览", () => PopulateAccountStatus(body)));
  body.Children.Add(actions);
 }
}
