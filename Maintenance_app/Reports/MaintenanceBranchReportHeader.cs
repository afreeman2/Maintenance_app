using DevExpress.XtraReports.UI;
using DevExpress.Drawing;

namespace Maintenance_app.Reports;

/// <summary>يوحّد مسميات ترويسة وتقايع التقارير بحسب الفرع الذي سجّل دخوله.</summary>
internal static class MaintenanceBranchReportHeader
{
    #region مسميات الترويسة والتوقيعات بحسب الفرع

    /// <summary>يحدد فرعي الإدارة العامة ذوي المسميات الخاصة في نماذج المستخدم.</summary>
    public static bool IsGeneralAdministration(short branchId) => branchId is 21 or 26;

    /// <summary>يعيد مسميات الإدارة والوحدة والتوقيعات المعتمدة لهذا الفرع.</summary>
    public static (string Department, string Unit, string DepartmentSignature, string UnitSignature) ForBranch(short branchId)
    {
        // الفرعان 21 و26 يتبعان صيغة الإدارة العامة الظاهرة في النماذج المعتمدة.
        if (IsGeneralAdministration(branchId))
        {
            return (
                "إدارة الشؤون الإدارية والخدمات",
                "قسم الصيانة والخدمات / وحدة شؤون الخدمات",
                "رئيس قسم الصيانة والخدمات",
                "رئيس وحدة شؤون الخدمات");
        }

        // بقية الفروع تستخدم مسميات القسم والوحدة المحلية.
        return (
            "قسم الشؤون الإدارية والخدمات",
            "وحدة الخدمات والعلاقات",
            "رئيس قسم الشؤون الإدارية والخدمات",
            "رئيس وحدة الخدمات والعلاقات");
    }

    /// <summary>يعيد عبارة الانتساب التي تظهر مع أسماء الفنيين في نموذج التكليف.</summary>
    public static string TechnicianAffiliation(short branchId) => IsGeneralAdministration(branchId)
        ? "لوحدة شؤون الخدمات بقسم الصيانة والخدمات / بإدارة الشؤون الإدارية والخدمات"
        : "لوحدة الخدمات والعلاقات / بقسم الشؤون الإدارية والخدمات";

    #endregion

    #region تطبيق المسميات على تقارير DevExpress

    /// <summary>يغيّر عناوين الأقسام والتوقيعات في القالب المحمّل مع إبقاء الربط ببقية بياناته.</summary>
    public static void Apply(XtraReport report, short branchId)
    {
        var titles = ForBranch(branchId);
        SetLabelText(report, "Textbox2", titles.Unit);
        SetLabelText(report, "Textbox4", titles.Department);
        SetLabelText(report, "Textbox22", titles.DepartmentSignature);
        SetLabelText(report, "Textbox24", titles.UnitSignature);

        // يترك العنوان الطويل للفرعين الخاصين في سطر واحد داخل مساحة الترويسة.
        if (IsGeneralAdministration(branchId) && report.FindControl("Textbox2", true) is XRLabel unitLabel)
        {
            unitLabel.Font = new DXFont("Arial", 12F, DXFontStyle.Bold);
        }
    }

    /// <summary>يحدّث نص عنصر موجود فقط، حتى تظل القوالب التي لا تحتويه دون تغيير.</summary>
    private static void SetLabelText(XtraReport report, string controlName, string text)
    {
        if (report.FindControl(controlName, true) is XRLabel label)
        {
            label.ExpressionBindings.Clear();
            label.Text = text;
        }
    }

    #endregion
}
