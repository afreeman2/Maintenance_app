#nullable enable
using Maintenance_app.models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata;
using System.Globalization;

namespace Maintenance_app.dbContext;

public partial class Maintenance_DabaseContext
{
    #region تجهيز لقطة عمليات المنظومة

    // يمثل قيمة حقل قبل التعديل وبعده كما ستعرض في شاشة المراقبة.
    private sealed record ObserverValue(string Field, string? OldValue, string? NewValue);
    // يحتفظ ببيانات الكيان قبل أن ينفذ EF Core عملية الحفظ.
    private sealed record ObserverChange(object Entity, IEntityType EntityType, EntityState State,
        IReadOnlyList<ObserverValue> Values, IKey Key, string? RecordName);

    private bool writingObserver;

    // يجمع التغييرات الفعلية ويستثني سجل المراقبة لمنع تسجيله مرة أخرى.
    private List<ObserverChange> CaptureObserverChanges()
    {
        ChangeTracker.DetectChanges();
        var changes = new List<ObserverChange>();
        foreach (var entry in ChangeTracker.Entries().Where(item =>
                     item.State is EntityState.Added or EntityState.Modified or EntityState.Deleted))
        {
            var tableName = entry.Metadata.GetTableName();
            var key = entry.Metadata.FindPrimaryKey();
            if (tableName is null || tableName.Equals("T_Observer", StringComparison.OrdinalIgnoreCase)
                || key is null)
                continue;

            var values = new List<ObserverValue>();
            foreach (var property in entry.Metadata.GetProperties().Where(property =>
                         !property.IsShadowProperty() && property.PropertyInfo is not null
                         && !IsSensitiveAuditField(property.Name)))
            {
                if (entry.State == EntityState.Modified && !entry.Property(property.Name).IsModified)
                    continue;

                var oldValue = entry.State == EntityState.Added
                    ? null : FormatObserverValue(entry.OriginalValues[property.Name]);
                var newValue = entry.State == EntityState.Deleted
                    ? null : FormatObserverValue(entry.CurrentValues[property.Name]);
                if (entry.State == EntityState.Modified && string.Equals(oldValue, newValue, StringComparison.Ordinal))
                    continue;

                values.Add(new ObserverValue(property.GetColumnName() ?? property.Name, oldValue, newValue));
            }

            if (values.Count > 0)
                changes.Add(new ObserverChange(entry.Entity, entry.Metadata, entry.State, values, key,
                    ReadObserverRecordName(entry)));
        }
        return changes;
    }

    // يمنع حفظ كلمات المرور ويثبت شكل القيم المسجلة ويقيدها بطول الجدول.
    private static bool IsSensitiveAuditField(string fieldName) =>
        fieldName.Contains("password", StringComparison.OrdinalIgnoreCase)
        || fieldName.Contains("passwd", StringComparison.OrdinalIgnoreCase)
        || fieldName.Contains("pass_word", StringComparison.OrdinalIgnoreCase);

    private static string? FormatObserverValue(object? value)
    {
        if (value is null) return null;
        if (value is byte[]) return "[بيانات ثنائية]";
        var text = value is IFormattable formatted
            ? formatted.ToString(null, CultureInfo.InvariantCulture)
            : value.ToString();
        return LimitObserverText(text, 250);
    }

    private static string? LimitObserverText(string? value, int maxLength) =>
        string.IsNullOrEmpty(value) || value.Length <= maxLength ? value : value[..maxLength];

    #endregion

    #region حفظ التغييرات وسجل المراقبة معًا

    // يحفظ بيانات العمل وسجلها في معاملة واحدة، ويكتب صفًا واحدًا للإضافة أو الحذف.
    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        if (writingObserver || !TryGetObserverSession(out var userId, out var branchId, out var locationId, out var location)
            || !acceptAllChangesOnSuccess)
            return base.SaveChanges(acceptAllChangesOnSuccess);

        var changes = CaptureObserverChanges();
        if (changes.Count == 0) return base.SaveChanges(acceptAllChangesOnSuccess);

        using var transaction = Database.CurrentTransaction is null ? Database.BeginTransaction() : null;
        var result = base.SaveChanges(acceptAllChangesOnSuccess);
        try
        {
            var logs = BuildObserverRows(changes, userId, branchId, locationId, location);
            if (logs.Count > 0)
            {
                writingObserver = true;
                T_Observers.AddRange(logs);
                base.SaveChanges();
            }
            transaction?.Commit();
            return result;
        }
        catch
        {
            transaction?.Rollback();
            throw;
        }
        finally { writingObserver = false; }
    }

    // يطبق التسجيل نفسه على الحفظ غير المتزامن دون فصل سجل المراقبة عن المعاملة.
    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken = default)
    {
        if (writingObserver || !TryGetObserverSession(out var userId, out var branchId, out var locationId, out var location)
            || !acceptAllChangesOnSuccess)
            return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);

        var changes = CaptureObserverChanges();
        if (changes.Count == 0)
            return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);

        await using var transaction = Database.CurrentTransaction is null
            ? await Database.BeginTransactionAsync(cancellationToken) : null;
        var result = await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        try
        {
            var logs = BuildObserverRows(changes, userId, branchId, locationId, location);
            if (logs.Count > 0)
            {
                writingObserver = true;
                T_Observers.AddRange(logs);
                await base.SaveChangesAsync(cancellationToken);
            }
            if (transaction is not null) await transaction.CommitAsync(cancellationToken);
            return result;
        }
        catch
        {
            if (transaction is not null) await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
        finally { writingObserver = false; }
    }

    // يربط الحدث بمستخدم وفرع وموقع جلسة الدخول الحالية.
    private static bool TryGetObserverSession(out int userId, out short branchId, out short locationId,
        out string location)
    {
        var user = App.appuser ?? App.login_user;
        var activeLocation = App.location;
        userId = user?.User_ID ?? 0;
        branchId = App.Branch_ID;
        locationId = activeLocation?.Location_ID ?? 0;
        location = activeLocation?.Location ?? string.Empty;
        return user is not null && userId > 0 && branchId > 0 && locationId > 0
            && activeLocation?.Branch_ID == branchId && !string.IsNullOrWhiteSpace(location);
    }

    // يتيح تسجيل مسار SQL مباشر بصف آمن من أسماء الحقول والمفاتيح.
    internal static T_Observer CreateManualObserverRecord(byte actionType, string tableName, long actionId,
        string fieldName, string? oldValue, string? newValue, string? recordName = null)
    {
        if (!TryGetObserverSession(out var userId, out var branchId, out var locationId, out var location))
            throw new InvalidOperationException("لا يمكن تسجيل العملية دون مستخدم وفرع وموقع دخول صالحين.");

        return new T_Observer
        {
            Action_ID = actionId,
            Action_Date = DateOnly.FromDateTime(DateTime.Today),
            User_Nam = userId,
            Action_Type = actionType,
            Date_Name = LimitObserverText(tableName, 50) ?? "غير محدد",
            Filed_Name = actionType is 1 or 3 ? "السجل كاملًا" : LimitObserverText(fieldName, 50) ?? "غير محدد",
            Old_Value = actionType is 1 or 3 ? null : LimitObserverText(oldValue, 250),
            New_Value = actionType is 1 or 3 ? null : LimitObserverText(newValue, 250),
            Info = BuildObserverInfo(actionType, actionId, recordName),
            Branch_ID = branchId,
            Location_ID = locationId,
            Location = LimitObserverText(location, 200) ?? string.Empty
        };
    }

    // يحول الإدراج والحذف إلى حدث واحد، والتعديل إلى حدث لكل حقل تغير.
    private static List<T_Observer> BuildObserverRows(IEnumerable<ObserverChange> changes, int userId,
        short branchId, short locationId, string location)
    {
        var rows = new List<T_Observer>();
        foreach (var change in changes)
        {
            byte actionType = change.State switch
            {
                EntityState.Added => 1,
                EntityState.Modified => 2,
                EntityState.Deleted => 3,
                _ => 0
            };
            if (actionType == 0) continue;

            var keyProperty = change.Key.Properties
                .Where(property => !property.Name.Equals("Branch_ID", StringComparison.OrdinalIgnoreCase)
                    && !property.Name.Equals("Location_ID", StringComparison.OrdinalIgnoreCase)
                    && !property.Name.Equals("Location", StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(property => property.Name.Equals("ID", StringComparison.OrdinalIgnoreCase)
                    || property.Name.EndsWith("_ID", StringComparison.OrdinalIgnoreCase))
                .ThenByDescending(property => property.Name.EndsWith("_No", StringComparison.OrdinalIgnoreCase))
                .FirstOrDefault();
            object? keyValue = keyProperty?.PropertyInfo?.GetValue(change.Entity);
            _ = long.TryParse(Convert.ToString(keyValue, CultureInfo.InvariantCulture), NumberStyles.Integer,
                CultureInfo.InvariantCulture, out var actionId);
            var tableName = LimitObserverText(change.EntityType.GetTableName(), 50) ?? "غير محدد";

            if (actionType is 1 or 3)
            {
                rows.Add(new T_Observer
                {
                    Action_ID = actionId, Action_Date = DateOnly.FromDateTime(DateTime.Today),
                    User_Nam = userId, Action_Type = actionType, Date_Name = tableName,
                    Filed_Name = "السجل كاملًا", Info = BuildObserverInfo(actionType, actionId, change.RecordName),
                    Branch_ID = branchId, Location_ID = locationId,
                    Location = LimitObserverText(location, 200) ?? string.Empty
                });
                continue;
            }

            foreach (var value in change.Values)
                rows.Add(new T_Observer
                {
                    Action_ID = actionId, Action_Date = DateOnly.FromDateTime(DateTime.Today),
                    User_Nam = userId, Action_Type = actionType, Date_Name = tableName,
                    Filed_Name = LimitObserverText(value.Field, 50) ?? "غير محدد",
                    Old_Value = LimitObserverText(value.OldValue, 250),
                    New_Value = LimitObserverText(value.NewValue, 250),
                    Info = BuildObserverInfo(actionType, actionId),
                    Branch_ID = branchId, Location_ID = locationId,
                    Location = LimitObserverText(location, 200) ?? string.Empty
                });
        }
        return rows;
    }

    // يقرأ الاسم الفعلي من سجل العمل كي تكون تفاصيل الإدراج والحذف مفهومة.
    private static string? ReadObserverRecordName(EntityEntry entry)
    {
        string[] preferred = (entry.Metadata.GetTableName() ?? string.Empty).ToUpperInvariant() switch
        {
            "T_BUILD" => ["Build"],
            "T_EMPLOYE" => ["Emp_Name"],
            "T_SYSTEMUSER" => ["User_Name"],
            "T_SERVICE" => ["Service"],
            "T_MANAGE" => ["Manag"],
            "T_SECTION" => ["Secti"],
            "T_LOCATION" => ["Location"],
            "T_BRANCH" => ["Branch_Name"],
            _ => []
        };
        var names = preferred.Concat(entry.Metadata.GetProperties()
            .Where(property => property.ClrType == typeof(string)
                && (property.Name.Equals("Name", StringComparison.OrdinalIgnoreCase)
                    || property.Name.EndsWith("_Name", StringComparison.OrdinalIgnoreCase)
                    || property.Name.EndsWith("Name", StringComparison.OrdinalIgnoreCase))
                && !IsSensitiveAuditField(property.Name))
            .Select(property => property.Name));

        foreach (var name in names.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var property = entry.Metadata.FindProperty(name);
            if (property is null) continue;
            var value = entry.State == EntityState.Deleted
                ? entry.OriginalValues[property.Name] : entry.CurrentValues[property.Name];
            if (value is string text && !string.IsNullOrWhiteSpace(text))
                return LimitObserverText(text.Trim(), 100);
        }
        return null;
    }

    // يكتب وصفًا عامًا للعملية ويضم الاسم ورقم السجل للإدراج والحذف فقط.
    private static string BuildObserverInfo(byte actionType, long actionId, string? recordName = null)
    {
        var name = string.IsNullOrWhiteSpace(recordName) ? string.Empty : $" {recordName.Trim()}";
        return LimitObserverText(actionType switch
        {
            1 => $"تم إدخال سجل{name} برقم {actionId}.",
            2 => $"تم تعديل بيانات السجل رقم {actionId}.",
            3 => $"تم حذف سجل{name} برقم {actionId}.",
            _ => $"عملية على سجل برقم {actionId}."
        }, 250) ?? string.Empty;
    }

    #endregion
}
