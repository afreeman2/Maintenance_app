using Microsoft.EntityFrameworkCore;
using Maintenance_app.dbContext;

namespace Maintenance_app.dbContext_Aggregated;

public partial class Maintenance_Aggregated_DabaseContext
{
    #region نطاق الفرع الحالي في الاستعلامات المجمعة

    // يستخدم سياق التقارير فرع الجلسة نفسه المستخدم في شاشات الإدخال والتعديل.
    private short CurrentBranchScopeId => Maintenance_app.App.Branch_ID;

    // يغطي خصائص BranchId في النماذج المجمعة مع ترك جدول الفروع ظاهرًا لشاشة الدخول.
    partial void OnModelCreatingPartial(ModelBuilder modelBuilder)
    {
        BranchQueryFilters.Apply(modelBuilder, this, nameof(CurrentBranchScopeId), ["T_Branch"], "BranchId", "Branch_ID");
    }

    #endregion
}
