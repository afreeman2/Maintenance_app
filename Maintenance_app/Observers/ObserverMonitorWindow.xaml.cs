#nullable enable
using DevExpress.Xpf.Core;
using Maintenance_app.DatabContext;
using Maintenance_app.Dashboard;
using Maintenance_app.dbContext;
using Maintenance_app.models;
using MahApps.Metro.Controls;
using Microsoft.EntityFrameworkCore;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Maintenance_app.Observers;

public partial class ObserverMonitorWindow : MetroWindow
{
    #region بيانات الشاشة والمرشحات

    // يربط القيمة المخزنة بالنص العربي الذي يظهر في قائمة المرشحات.
    private sealed record LookupChoice(object Id, string Name);
    // يحتفظ ببيانات السجل أثناء تجهيز العرض، بما فيها المفتاح المخفي عن الأعمدة.
    private sealed record ObserverLog(long RowId, long ActionId, DateOnly ActionDate, int UserId,
        string UserName, byte ActionType, string DataName, string FieldName,
        string? OldValue, string? NewValue, string? StoredInfo, string Location);
    // يحدد الأعمدة العربية الظاهرة ولا يتضمن Action_ID كعمود مستقل.
    private sealed record ObserverRow(string ActionDate, string UserName, string ActionType,
        string DataName, string FieldName, string? OldValue, string? NewValue, string Info, string Location);

    private static readonly IReadOnlyDictionary<string, string> DataNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["T_Branch"] = "الفروع", ["T_Build"] = "المباني", ["T_Emergency_MaintenanceCost"] = "تكاليف الصيانة",
        ["T_Emergency_MaintenanceCosts_Service"] = "بيانات الصيانة", ["T_Emp_Maint"] = "الفنيون بالتكليف",
        ["T_Employe"] = "الفنيون", ["T_FinishedMaintenance"] = "إنهاء الصيانة",
        ["T_Location"] = "المواقع", ["T_MaintenanceCosts_Part"] = "مواد وتكاليف الصيانة",
        ["T_Maintenance_Request"] = "طلبات الصيانة", ["T_Maintenance_request_User"] = "مستخدمي الطلبات",
        ["T_ManNofiuser"] = "مستلمو الإشعارات", ["T_ManNotif"] = "إشعارات الإدارة",
        ["T_Manage"] = "الإدارات", ["T_Mangment_Request"] = "طلبات الإدارة",
        ["T_Notif_Action"] = "إجراءات الطلبات", ["T_Notif_Action_User"] = "مستخدمو الطلبات",
        ["T_Notifi"] = "إشعارات المنظومة", ["T_Observer"] = "مراقبة المنظومة",
        ["T_Section"] = "الأقسام والوحدات", ["T_Service"] = "أنواع الخدمات", ["T_SystemUser"] = "مستخدمو المنظومة"
    };

    // يعرض أسماء الحقول المعروفة بالعربية مع إبقاء قيمتها الأصلية لاستخدام المرشح.
    private static readonly IReadOnlyDictionary<string, string> FieldNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["Build"] = "اسم المبنى", ["Build_ID"] = "رقم المبنى", ["Emergency_MaintenanceCosts_No"] = "رقم التكليف",
        ["Emergency_MaintenanceCosts_Date"] = "تاريخ التكليف", ["Serv_num"] = "رقم الخدمة",
        ["Employe_ID"] = "رقم الفني", ["Emp_Name"] = "اسم الفني", ["Manag_ID"] = "رقم الإدارة",
        ["Secti_ID"] = "رقم القسم", ["User_ID"] = "رقم المستخدم", ["User_Name"] = "اسم المستخدم",
        ["Branch_ID"] = "رقم الفرع", ["Location_ID"] = "رقم الموقع", ["Location"] = "الموقع",
        ["Date_Modify"] = "تاريخ التعديل", ["st"] = "حالة الحساب"
    };

    private readonly short branchId = App.Branch_ID;
    private readonly short locationId = App.location?.Location_ID ?? 0;
    private readonly string locationName = App.location?.Location ?? string.Empty;
    private bool loading;

    public ObserverMonitorWindow()
    {
        InitializeComponent();
        ScopeText.Text = $"الفرع {branchId} | {locationName}";
    }

    // يفتح اتصال EF Core من إعدادات قاعدة المنظومة التي سجل بها المستخدم دخوله.
    private static Maintenance_DabaseContext OpenContext()
    {
        DbContextHelper.InitOptions(App.ConnectionString);
        return new Maintenance_DabaseContext(DbContextHelper.Options
            ?? throw new InvalidOperationException("إعداد الاتصال بقاعدة البيانات غير جاهز."));
    }

    #endregion

    #region تحميل المرشحات وسجل الفرع الحالي

    // يتحقق من الصلاحية وسياق الدخول ثم يملأ المرشحات ويعرض أحدث العمليات.
    private async void Window_Loaded(object sender, RoutedEventArgs e)
    {
        if ((App.appuser ?? App.login_user)?.foruser != true)
        {
            UiMessages.Show(this, "مراقب المنظومة", "يتطلب فتح سجل المراقبة صلاحية إدارة المستخدمين.",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            Close();
            return;
        }
        if (branchId <= 0 || locationId <= 0 || string.IsNullOrWhiteSpace(locationName))
        {
            StatusText.Text = "تعذّر تحديد الفرع والموقع لجلسة الدخول الحالية.";
            return;
        }

        loading = true;
        try
        {
            await LoadChoicesAsync();
            await SearchAsync();
        }
        catch (Exception ex)
        {
            StatusText.Text = "تعذّر تحميل سجل المراقبة.";
            UiMessages.Show(this, "تعذّر تحميل مراقب المنظومة", ex.GetBaseException().Message,
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally { loading = false; }
    }

    // يعرض المستخدمين ونوع البيانات الموجودين في نطاق الموقع الحالي فقط.
    private async Task LoadChoicesAsync()
    {
        await using var db = OpenContext();
        var users = await db.T_SystemUsers.AsNoTracking()
            .Where(user => user.Branch_ID == branchId)
            .OrderBy(user => user.User_Name)
            .Select(user => new LookupChoice(user.User_ID, user.User_Name)).ToListAsync();
        UserChoice.ItemsSource = new[] { new LookupChoice(0, "كل المستخدمين") }.Concat(users).ToList();
        UserChoice.SelectedIndex = 0;

        var names = await ObserverQuery(db).Select(log => log.Date_Name).Distinct()
            .OrderBy(name => name).ToListAsync();
        DataChoice.ItemsSource = new[] { new LookupChoice(string.Empty, "كل أنواع البيانات") }
            .Concat(names.Select(name => new LookupChoice(name, DisplayDataName(name)))).ToList();
        DataChoice.SelectedIndex = 0;
        await LoadFieldChoicesAsync(db, null);
    }

    // يقصر قراءة المراقبة على الفرع والموقع اللذين دخلهما المستخدم.
    private IQueryable<T_Observer> ObserverQuery(Maintenance_DabaseContext db) => db.T_Observers.AsNoTracking()
        .Where(log => log.Branch_ID == branchId && log.Location_ID == locationId && log.Location == locationName);

    // يعيد خيارات الحقول بعد اختيار نوع البيانات لتضييق نتائج البحث.
    private async Task LoadFieldChoicesAsync(Maintenance_DabaseContext db, string? dataName)
    {
        var query = ObserverQuery(db);
        if (!string.IsNullOrWhiteSpace(dataName)) query = query.Where(log => log.Date_Name == dataName);
        var fields = await query.Select(log => log.Filed_Name).Distinct().OrderBy(field => field).ToListAsync();
        FieldChoice.ItemsSource = new[] { new LookupChoice(string.Empty, "كل الحقول") }
            .Concat(fields.Select(field => new LookupChoice(field, DisplayFieldName(field)))).ToList();
        FieldChoice.SelectedIndex = 0;
    }

    // يحدث قائمة الحقول عند تغيير نوع البيانات المختار.
    private async void DataChoice_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded || loading) return;
        loading = true;
        try
        {
            await using var db = OpenContext();
            await LoadFieldChoicesAsync(db, DataChoice.SelectedValue as string);
        }
        catch (Exception ex)
        {
            StatusText.Text = "تعذّر تحميل حقول نوع البيانات المحدد.";
            UiMessages.Show(this, "تعذّر تحميل المرشحات", ex.GetBaseException().Message,
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally { loading = false; }
    }

    #endregion

    #region تنفيذ البحث وعرض العمليات

    // يطبق فلاتر المستخدم والفترة ونوع البيانات والعملية والحقل على T_Observer.
    private async Task SearchAsync()
    {
        if (loading && !IsLoaded) return;
        loading = true;
        try
        {
            await using var db = OpenContext();
            var query = ObserverQuery(db);
            if (UserChoice.SelectedValue is int userId && userId != 0)
                query = query.Where(log => log.User_Nam == userId);
            if (FromDate.EditValue is DateTime from)
            {
                var date = DateOnly.FromDateTime(from);
                query = query.Where(log => log.Action_Date >= date);
            }
            if (ToDate.EditValue is DateTime to)
            {
                var date = DateOnly.FromDateTime(to);
                query = query.Where(log => log.Action_Date <= date);
            }
            if (DataChoice.SelectedValue is string { Length: > 0 } dataName)
                query = query.Where(log => log.Date_Name == dataName);
            if (ActionChoice.SelectedIndex is >= 1 and <= 3)
            {
                var actionType = (byte)ActionChoice.SelectedIndex;
                query = query.Where(log => log.Action_Type == actionType);
            }
            if (FieldChoice.SelectedValue is string { Length: > 0 } fieldName)
                query = query.Where(log => log.Filed_Name == fieldName);

            var records = await (from audit in query
                                 join user in db.T_SystemUsers.AsNoTracking()
                                     on new { UserId = audit.User_Nam, audit.Branch_ID }
                                     equals new { UserId = user.User_ID, user.Branch_ID } into matches
                                 from user in matches.DefaultIfEmpty()
                                 orderby audit.Action_Date descending, audit.ID descending
                                 select new
                                 {
                                     audit.ID, audit.Action_ID, audit.Action_Date, audit.User_Nam,
                                     UserName = user == null ? null : user.User_Name,
                                     audit.Action_Type, audit.Date_Name, audit.Filed_Name,
                                     audit.Old_Value, audit.New_Value, audit.Info
                                 }).Take(5000).ToListAsync();

            var logs = CollapseWholeRecordOperations(records.Select(record => new ObserverLog(
                record.ID, record.Action_ID, record.Action_Date, record.User_Nam,
                string.IsNullOrWhiteSpace(record.UserName) ? $"مستخدم {record.User_Nam}" : record.UserName,
                record.Action_Type, record.Date_Name, record.Filed_Name, record.Old_Value,
                record.New_Value, record.Info, locationName)).ToList());

            AuditGrid.ItemsSource = logs.Select(log => new ObserverRow(
                log.ActionDate.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture), log.UserName,
                ActionName(log.ActionType), DisplayDataName(log.DataName),
                log.ActionType is 1 or 3 ? "السجل كاملًا" : DisplayFieldName(log.FieldName),
                log.ActionType is 1 or 3 ? null : log.OldValue,
                log.ActionType is 1 or 3 ? null : log.NewValue,
                OperationDetails(log.ActionType, log.ActionId, log.StoredInfo), log.Location)).ToList();
            CountText.Text = $"{logs.Count:N0} سجل";
            StatusText.Text = records.Count == 5000
                ? "عُرض أول 5000 سجل؛ أضف مرشحات لتحديد النتائج."
                : "تم تحديث نتائج مراقبة المنظومة.";
        }
        finally { loading = false; }
    }

    private async void Search_Click(object sender, RoutedEventArgs e)
    {
        try { await SearchAsync(); }
        catch (Exception ex)
        {
            StatusText.Text = "تعذّر تنفيذ البحث في سجل المنظومة.";
            UiMessages.Show(this, "تعذّر البحث في سجل المنظومة", ex.GetBaseException().Message,
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    // يمسح كل مرشحات البحث ويعيد عرض السجل ضمن الفرع الحالي.
    private async void Reset_Click(object sender, RoutedEventArgs e)
    {
        loading = true;
        try
        {
            UserChoice.SelectedIndex = 0;
            FromDate.EditValue = null;
            ToDate.EditValue = null;
            DataChoice.SelectedIndex = 0;
            ActionChoice.SelectedIndex = 0;
            await using var db = OpenContext();
            await LoadFieldChoicesAsync(db, null);
            await SearchAsync();
        }
        catch (Exception ex)
        {
            UiMessages.Show(this, "تعذّر مسح المرشحات", ex.GetBaseException().Message,
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally { loading = false; }
    }

    // يجمع السجلات التاريخية ذات الحقول المختلفة إذا ميّزت عملية واحدة بوضوح.
    private static List<ObserverLog> CollapseWholeRecordOperations(List<ObserverLog> logs)
    {
        var visible = logs.Where(log => log.ActionType is not (1 or 3)).ToList();
        var wholeRecord = logs.Where(log => log.ActionType is 1 or 3)
            .GroupBy(log => new { log.ActionDate, log.UserId, log.ActionType, log.DataName, log.ActionId, log.StoredInfo });
        foreach (var group in wholeRecord)
        {
            var items = group.OrderBy(log => log.RowId).ToList();
            bool oneOperation = items.Count == 1
                || items.Select(log => log.FieldName).Distinct(StringComparer.OrdinalIgnoreCase).Count() == items.Count;
            if (oneOperation)
                visible.Add(items[0] with { FieldName = "السجل كاملًا", OldValue = null, NewValue = null });
            else
                visible.AddRange(items.Select(log => log with { FieldName = "السجل كاملًا", OldValue = null, NewValue = null }));
        }
        return visible.OrderByDescending(log => log.ActionDate).ThenByDescending(log => log.RowId).ToList();
    }

    // يمنع عرض تفاصيل قديمة تسرد الحقول، ويظهر الاسم المسجل ورقم السجل عند توفرهما.
    private static string OperationDetails(byte type, long actionId, string? storedInfo)
    {
        if (type is 1 or 3)
        {
            var prefix = type == 1 ? "تم إدخال سجل" : "تم حذف سجل";
            if (!string.IsNullOrWhiteSpace(storedInfo)
                && storedInfo.StartsWith(prefix, StringComparison.Ordinal)
                && storedInfo.EndsWith($"برقم {actionId}.", StringComparison.Ordinal)
                && !storedInfo.Contains("T_", StringComparison.OrdinalIgnoreCase)
                && !storedInfo.Contains("_ID", StringComparison.OrdinalIgnoreCase))
                return storedInfo;
            return $"{prefix} برقم {actionId}.";
        }
        return type == 2 ? $"تم تعديل بيانات السجل رقم {actionId}." : $"عملية على سجل برقم {actionId}.";
    }

    private static string ActionName(byte type) => type switch
    {
        1 => "إدراج", 2 => "تعديل", 3 => "حذف", _ => $"عملية {type}"
    };

    private static string DisplayDataName(string? name) => string.IsNullOrWhiteSpace(name)
        ? "غير محدد" : DataNames.TryGetValue(name, out var arabic) ? arabic : name;

    private static string DisplayFieldName(string? name) => string.IsNullOrWhiteSpace(name)
        ? "غير محدد" : FieldNames.TryGetValue(name, out var arabic) ? arabic : name;

    #endregion

    #region إغلاق الشاشة والاختصارات الداخلية

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape) { Close(); e.Handled = true; }
        else if (e.Key == Key.Enter && (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
        {
            Search_Click(this, new RoutedEventArgs());
            e.Handled = true;
        }
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    #endregion
}
