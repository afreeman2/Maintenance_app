using Microsoft.EntityFrameworkCore;

namespace Maintenance_app.dbContext;

public partial class Maintenance_DabaseContext
{
    #region نطاق الفرع الحالي في الاستعلامات

    // يحتفظ نطاق EF بقراءة قيمة الجلسة الحالية وقت تنفيذ الاستعلام، لا عند إنشاء النموذج.
    private short CurrentBranchScopeId => Maintenance_app.App.Branch_ID;

    // يمرر فرع الدخول إلى كل كيان تابع له؛ ويبقى جدول الفروع وسجل أحداث الطلبات خارج هذا الفلتر.
    partial void OnModelCreatingPartial(ModelBuilder modelBuilder)
    {
        BranchQueryFilters.Apply(modelBuilder, this, nameof(CurrentBranchScopeId),
            ["T_Branch", "T_Notif_Action"], "Branch_ID");
    }

    #endregion
}
