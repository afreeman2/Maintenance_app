using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Maintenance_app.dbContext;

#region عزل استعلامات EF Core حسب فرع جلسة الدخول

internal static class BranchQueryFilters
{
    // يضيف شرط الفرع تلقائيًا لكل كيان مرتبط بفرع، ويترك جدول الفروع متاحًا لشاشة الدخول.
    internal static void Apply(ModelBuilder modelBuilder, DbContext context, string branchScopeProperty,
        string[] excludedTables, params string[] branchPropertyNames)
    {
        Expression sessionBranch = Expression.Property(Expression.Constant(context), branchScopeProperty);
        Expression noSession = Expression.Equal(sessionBranch, Expression.Constant((short)0));

        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            if (excludedTables.Contains(entityType.GetTableName(), StringComparer.Ordinal))
                continue;

            var branchProperty = entityType.GetProperties().FirstOrDefault(property =>
                branchPropertyNames.Contains(property.Name, StringComparer.Ordinal));
            if (branchProperty is null)
                continue;

            var row = Expression.Parameter(entityType.ClrType, "row");
            var branchValue = Expression.Call(typeof(EF), nameof(EF.Property), [branchProperty.ClrType],
                row, Expression.Constant(branchProperty.Name));
            Type valueType = Nullable.GetUnderlyingType(branchProperty.ClrType) ?? branchProperty.ClrType;
            Expression scopedBranch = valueType == typeof(short)
                ? sessionBranch
                : Expression.Convert(sessionBranch, valueType);
            if (branchProperty.ClrType != valueType)
                scopedBranch = Expression.Convert(scopedBranch, branchProperty.ClrType);

            var filter = Expression.Lambda(
                Expression.OrElse(noSession, Expression.Equal(branchValue, scopedBranch)), row);
            modelBuilder.Entity(entityType.ClrType).HasQueryFilter(filter);
        }
    }
}

#endregion
