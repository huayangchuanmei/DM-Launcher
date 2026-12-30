using System.IO;
using System.Windows.Controls;
namespace DMLauncher;
internal static class LauncherDataRoot
{
#if DM_STORE
    internal static string Default => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "DM Launcher Store");
#else
    internal static string Default => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DMLauncher");
#endif
}
#if DM_STORE
public partial class MainWindow
{
    int gamesActive;
    void BeginUpdates() { }
    void UpdatePanel(StackPanel p)
    {
        var panel = new StackPanel();
        panel.Children.Add(JavaText("DM Launcher  V1.0.1 · Microsoft Store",20,true));
        panel.Children.Add(JavaText("由 Microsoft Store 管理更新。请在商店的下载页面检查更新。",15));
        panel.Children.Add(JavaText("卸载后保留游戏和存档。默认数据目录为 " + data,14));
        p.Children.Add(JavaPreviewPanel(panel,16));
    }
}
#endif
