using Microsoft.EntityFrameworkCore;
using Maintenance_app.dbContext;
using Maintenance_app.models;
using Maintenance_app.orders_Windows;
using Maintenance_app.viewo_Model;
using System.Globalization;

namespace Maintenance_app.reports;

public partial class MaintenanceReportsWindow
{
    #region بيانات تقارير الفروع
    private sealed record BranchChoice(short Id, string Name);
    private sealed record BranchCompletion(string Date, string Observer, string Notes);
    private sealed record BranchFilters(List<string> Buildings, List<string> Services, List<string> Technicians);

    // يحتفظ البند بترميزه وموقعه لعرضهما في العمودين المشتركين مع التقرير المحلي.
    private sealed record BranchDetail(long Id, string Statement, string Scope, short ActionCode)
    {
        public string ActionName => maint_reports_viewomodel.GetActionName(ActionCode);
    }

    private sealed record BranchReportLine(MaintenanceReportRow Order, BranchDetail? Detail)
    {
        // رقم البند وحده لا يكفي عند استعادة تحديد الصف عبر الفروع والمواقع.
        public (MaintenanceOrderKey, long?) RowKey => (Order.Key, DetailId);
        public long? DetailId => Detail?.Id;
        public string AssignmentKey => Order.AssignmentKey;
        public short BranchId => Order.BranchId;
        public long Number => Order.Number;
        public decimal Cost => Order.Cost;
        public string Statement => Detail?.Statement ?? "لا توجد بنود صيانة مسجلة.";
        public string Scope => Detail?.Scope ?? "";
        public short? ActionCode => Detail?.ActionCode;
        public string ActionName => Detail?.ActionName ?? "";
    }

    // تُقرأ أسماء الفروع من قاعدة المنظومة نفسها، مع إبقاء الأسماء القديمة لبياناتها التاريخية.
    private static Task<List<BranchChoice>> QueryBranchesAsync(Maintenance_DabaseContext db, CancellationToken token) =>
        db.T_Branches.AsNoTracking().OrderBy(branch => branch.Branch).ThenBy(branch => branch.Branch_ID)
            .Select(branch => new BranchChoice(branch.Branch_ID, branch.Branch ?? "فرع " + branch.Branch_ID))
            .ToListAsync(token);

    // يتجاوز مرشح الفرع العام ليقرأ خيارات البحث من قاعدة المنظومة للفرع المحدد.
    private static async Task<BranchFilters> QueryBranchFiltersAsync(Maintenance_DabaseContext db, short branchId, CancellationToken token)
    {
        var buildings = await QueryNamesAsync(db.T_Builds.IgnoreQueryFilters().AsNoTracking().Where(item => item.Branch_ID == branchId)
            .Select(item => item.Build), token);
        var services = await QueryNamesAsync(db.T_Services.IgnoreQueryFilters().AsNoTracking().Where(item => item.Branch_ID == branchId)
            .Select(item => item.Serv_type), token);
        var technicians = await QueryNamesAsync(db.T_Employes.IgnoreQueryFilters().AsNoTracking().Where(item => item.Branch_ID == branchId)
            .Select(item => item.Emp_Name), token);
        return new(buildings, services, technicians);
    }

    private static Task<List<string>> QueryNamesAsync(IQueryable<string> names, CancellationToken token) =>
        names.Where(name => name != null && name != "").Distinct().OrderBy(name => name).ToListAsync(token);

    // يقرأ سجلات كل الفروع من قاعدة المنظومة متجاوزًا نطاق الجلسة، ويضيف شرطًا عند اختيار فرع.
    private static async Task<List<MaintenanceReportRow>> QueryBranchReportsAsync(
        Maintenance_DabaseContext db, short? branchId, DateOnly? from, DateOnly? to, CancellationToken token)
    {
        var query = db.T_Emergency_MaintenanceCosts.IgnoreQueryFilters().AsNoTracking().AsSplitQuery();
        if (branchId is short selectedBranch) query = query.Where(order => order.Branch_ID == selectedBranch);
        if (from is DateOnly startDate) query = query.Where(order => order.Date_com >= startDate);
        if (to is DateOnly endDate) query = query.Where(order => order.Date_com <= endDate);

        var orders = await query
            .Include(order => order.Branch)
            .Include(order => order.T_MaintenanceCosts_Parts)
            .Include(order => order.T_Build).Include(order => order.T_Service).Include(order => order.T_Employe)
            .Include(order => order.T_Emp_Maints).ThenInclude(item => item.T_Employe)
            .Include(order => order.T_Emergency_MaintenanceCosts_Services).ThenInclude(item => item.T_Manage)
            .Include(order => order.T_Emergency_MaintenanceCosts_Services).ThenInclude(item => item.T_Section)
            .Include(order => order.T_FinishedMaintenances)
            .OrderByDescending(order => order.Date_com).ThenByDescending(order => order.Emergency_MaintenanceCosts_No)
            .ToListAsync(token);

        return orders.Select(order =>
        {
            var completion = order.T_FinishedMaintenances.OrderByDescending(item => item.Date_Modify)
                .ThenByDescending(item => item.ID).FirstOrDefault();
            // نقرأ تفاصيل كل بند مرة واحدة للجدول والكشف المطبوع.
            var details = order.T_Emergency_MaintenanceCosts_Services.OrderBy(item => item.ID)
                .Select(item => new BranchDetail(item.ID, item.Statement ?? "",
                    JoinScope(item.T_Manage?.Manag, item.T_Section?.Secti), item.Maint_Type)).ToArray();
            // نفس حساب تكلفة القطع في تكليف الصيانة، مع اعتبار السعر غير المسجل صفرًا.
            var cost = order.T_MaintenanceCosts_Parts.Sum(part => part.Quantity * (part.price ?? 0m));
            return new MaintenanceReportRow(
                new(order.Location, order.Location_ID, order.Branch_ID, order.Emergency_MaintenanceCosts_No),
                order.Emergency_MaintenanceCosts_No, order.Date_com, order.Date_com.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture),
                order.T_Build?.Build ?? "", order.T_Service?.Serv_type ?? "", MaintenanceType(order.Type),
                string.Join("، ", order.T_Emp_Maints.OrderBy(item => item.id).Select(item => item.T_Employe?.Emp_Name)
                    .Where(name => !string.IsNullOrWhiteSpace(name))),
                Status(completion?.State, order.Emergency_MaintenanceCosts_ST),
                string.Join(" • ", details.Select(item => item.Statement).Where(text => !string.IsNullOrWhiteSpace(text))),
                string.Join(" • ", details.Select(item => item.Scope).Where(text => !string.IsNullOrWhiteSpace(text))),
                completion is null ? null : new(completion.DateM.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture),
                    completion.observer ?? "", completion.notes ?? ""),
                order.Branch?.Branch ?? $"فرع {order.Branch_ID}", cost, order.Serv_num,
                PrintSegments: CreatePrintSegments(details.Select(item => new PrintDetails(item.Statement, item.Scope, item.ActionName))),
                Inspector: order.T_Employe?.Emp_Name, BranchDetails: details);
        }).ToList();
    }
    #endregion
}
