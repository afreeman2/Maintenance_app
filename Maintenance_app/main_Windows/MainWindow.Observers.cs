using Maintenance_app.Observers;
using Maintenance_app.Dashboard;
using System.Windows;
using System.Windows.Input;

namespace Maintenance_app;

public partial class MainWindow
{
    #region أمر مراقب المنظومة وصلاحيته

    public static readonly RoutedUICommand OpenObserverMonitorCommand =
        new("مراقب المنظومة", nameof(OpenObserverMonitorCommand), typeof(MainWindow));

    // يربط بند الإعدادات والاختصار بأمر واحد ويتحقق من صلاحية المستخدم.
    private void InitializeObserverCommands()
    {
        CommandBindings.Add(new CommandBinding(OpenObserverMonitorCommand, OpenObserverMonitor_Executed,
            (_, args) => { args.CanExecute = WorkspaceUser?.foruser == true; args.Handled = true; }));
        InputBindings.Add(new KeyBinding(OpenObserverMonitorCommand, Key.O, ModifierKeys.Control | ModifierKeys.Shift));
    }

    // يفتح سجل المراقبة ضمن النافذة الرئيسية وبعد التحقق من إذن إدارة المستخدمين.
    private void OpenObserverMonitor_Executed(object sender, ExecutedRoutedEventArgs e)
    {
        if (WorkspaceUser?.foruser != true)
        {
            UiMessages.Show(this, OpenObserverMonitorCommand.Text,
                "يتطلب فتح سجل المراقبة صلاحية إدارة المستخدمين.", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        OpenAccountWindow(OpenObserverMonitorCommand.Text, () => new ObserverMonitorWindow());
    }

    #endregion
}
