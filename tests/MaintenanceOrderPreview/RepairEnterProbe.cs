using DevExpress.Xpf.Core;
using DevExpress.Xpf.Editors;
using Maintenance_app.Models;
using Maintenance_app.orders_Windows;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using ButtonBase = System.Windows.Controls.Primitives.ButtonBase;
using Application = System.Windows.Application;
using TextBox = System.Windows.Controls.TextBox;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;

internal static class RepairEnterProbe
{
    #region أدوات فحص النص واختصار الإضافة داخل نافذة فعلية
    private static int checks;
    // كل شرط يفحص نتيجة المستخدم أو سلامة المسودة، لا تفاصيل تنفيذ الإصلاح.
    private static void Check(bool condition, string message)
    {
        checks++;
        if (!condition) throw new InvalidOperationException(message);
    }
    private static Border Frame(BaseEdit field) => (Border)((FrameworkElement)field.Parent).Parent;
    // تمرير دورة الواجهة يختبر النص المكتوب داخل المحرر، دون تعيين EditValue برمجيًا.
    private static void Pump() => Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);
    private static T Field<T>(Window window, string name) where T : class => (T)window.FindName(name);
    private static IEnumerable<DependencyObject> Visuals(DependencyObject root)
    {
        yield return root;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
            foreach (var child in Visuals(VisualTreeHelper.GetChild(root, i))) yield return child;
    }
    private static void Type(TextEdit field, string text)
    {
        field.Focus(); Pump();
        var editor = Visuals(field).OfType<TextBox>().First();
        editor.Focus(); editor.SelectAll();
        TextCompositionManager.StartComposition(new TextComposition(InputManager.Current, editor, text));
        Pump();
        // محرر السعر يضيف منازل عشرية عند العرض؛ نقارن قيمته العددية بدل التنسيق.
        Check(field is SpinEdit
            ? decimal.TryParse(editor.Text, out var displayed) && displayed == decimal.Parse(text)
            : editor.Text == text, "The live editor did not receive the typed text: " + editor.Text);
    }
    private static void Enter(TextEdit field)
    {
        var editor = Visuals(field).OfType<TextBox>().First();
        var source = PresentationSource.FromVisual(editor)!;
        editor.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, source, Environment.TickCount, Key.Enter)
            { RoutedEvent = Keyboard.PreviewKeyDownEvent });
        editor.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, source, Environment.TickCount, Key.Enter)
            { RoutedEvent = Keyboard.KeyDownEvent });
        editor.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, source, Environment.TickCount, Key.Enter)
            { RoutedEvent = Keyboard.PreviewKeyUpEvent });
        Pump();
    }
    #endregion

    #region تهيئة مسودة مصطنعة والتحقق من Enter دون قاعدة العمل
    [STAThread]
    private static int Main(string[] args)
    {
        try
        {
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
            foreach (string dictionary in new[] { "Styles/Controls.xaml", "Styles/Fonts.xaml", "Styles/Themes/Light.Steel.xaml" })
                app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("pack://application:,,,/MahApps.Metro;component/" + dictionary) });
            ApplicationThemeHelper.ApplicationThemeName = "Win11Light";
            Maintenance_app.App.ConnectionString = string.Empty;
            var window = new maintenance_Order
            {
                WindowState = WindowState.Normal, Width = 1366, Height = 768,
                WindowStartupLocation = WindowStartupLocation.Manual, Left = -30000, Top = -30000,
                ShowInTaskbar = false
            };
            window.Show(); window.Activate(); Pump();
            var state = window.State;
            var manage = new T_Manage { Manag_ID = 1, Manag = "إدارة اختبار", Location = "اختبار" };
            var section = new T_Section { Secti_ID = 1, Manag_ID = 1, Secti = "قسم اختبار", Location = "اختبار" };
            state.Managements.Add(manage); state.AllDepartments.Add(section);
            state.Services.Add(new T_Service { Serv_num = 1, Serv_type = "خدمة اختبار", Location = "اختبار" });
            Field<ComboBoxEdit>(window, "Combo_Services").EditValue = state.Services[0];
            void Prepare()
            {
                Field<ComboBoxEdit>(window, "Combo_Management").EditValue = manage;
                Field<ComboBoxEdit>(window, "Combo_Department").EditValue = section;
                Field<ComboBoxEdit>(window, "Combo_Repier_type").EditValue = "صيانة";
            }
            Prepare();
            var details = Field<TextEdit>(window, "Text_dtils");
            Check(!Validation.GetHasError(Frame(details)), "An error appeared before submitting.");
            Type(details, "تفاصيل صيانة مكتوبة قبل Enter");
            Enter(details);
            Check(state.Repairs.Count == 1 && state.Repairs[0].Details == "تفاصيل صيانة مكتوبة قبل Enter",
                "Enter rejected visible maintenance details or added the wrong text.");
            Check(string.IsNullOrEmpty(details.Text) && !Validation.GetHasError(Frame(details)),
                "Successful addition did not clear the field and its error.");

            // بعد وجود قيمة قديمة يجب اعتماد النص الجديد، لا إعادة إضافة النص السابق.
            Prepare(); details.EditValue = "قيمة قديمة";
            Type(details, "تفاصيل جديدة"); Enter(details);
            Check(state.Repairs.Count == 2 && state.Repairs[1].Details == "تفاصيل جديدة",
                "Enter added the previous committed value instead of the new text.");
            Prepare(); Type(details, "   "); Enter(details);
            Check(state.Repairs.Count == 2 && Validation.GetHasError(Frame(details)),
                "Whitespace was added as a repair line.");
            Check(details.IsKeyboardFocusWithin, "Rejected details did not retain focus.");

            Type(details, new string('س', 201));
            Check(!Validation.GetHasError(Frame(details)), "Typing did not clear the previous error immediately.");
            Enter(details);
            Check(state.Repairs.Count == 2 && Validation.GetHasError(Frame(details)),
                "Enter bypassed the 200-character limit.");
            Type(details, new string('س', 200)); Enter(details);
            Check(state.Repairs.Count == 3 && state.Repairs[2].Details.Length == 200,
                "Enter rejected the valid 200-character boundary.");
            Prepare(); Enter(details);
            Check(state.Repairs.Count == 3 && Validation.GetHasError(Frame(details)),
                "Repeated Enter duplicated a repair line or accepted empty details.");

            // النقر يحافظ على مسار الإضافة نفسه، مع إزالة المسافات المحيطة بالنص.
            Type(details, "  بيان بالنقر  ");
            var add = Field<FrameworkElement>(window, "Add_ToList");
            add.Focus(); Pump(); add.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); Pump();
            Check(state.Repairs.Count == 4 && state.Repairs[3].Details == "بيان بالنقر",
                "Mouse-button addition changed or stopped trimming details.");

            // اختصار إضافة المواد يقرأ أيضًا سعر الوحدة المكتوب قبل مغادرة محرره.
            Field<TextEdit>(window, "Text_Parts").EditValue = "مادة اختبار";
            Field<SpinEdit>(window, "Text_Quantity").EditValue = 2m;
            Field<ComboBoxEdit>(window, "Combo_Units").EditValue = "قطعة";
            var price = Field<SpinEdit>(window, "Text_Value");
            Type(price, "12"); Enter(price);
            Check(state.Parts.Count == 1 && state.Parts[0].Price == 12m,
                "Enter material addition did not commit the typed unit price.");
            Check(app.Windows.Count == 1, "Input checks opened an unexpected dialog.");
            window.Close(); app.Shutdown();
            Console.WriteLine($"PASS {checks} live WPF checks: new/replaced text, required/whitespace, length, retry, click and material Enter. No database connection or writes.");
            return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }
    #endregion
}
