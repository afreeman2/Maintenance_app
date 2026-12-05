using System.ComponentModel.DataAnnotations.Schema;

namespace Maintenance_app.models;

public partial class T_Branch
{
    #region نص عرض الفرع في شاشة الدخول

    // يعرض اسم الفرع فقط مثل شاشة الدخول في Inventory_System، مع بقاء الرقم مفتاحًا داخليًا للاختيار.
    [NotMapped]
    public string BranchDisplay => Branch;

    #endregion
}
