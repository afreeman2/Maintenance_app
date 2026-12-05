using Microsoft.Data.SqlClient;

namespace Maintenance_app.DatabContext
{
    internal static class SqlConnectionSettings
    {
        public static string Create(string connectionTemplate, string userName, string password)
        {
            var connection = new SqlConnectionStringBuilder(connectionTemplate)
            {
                UserID = userName,
                Password = password
            };

            if (string.IsNullOrWhiteSpace(connection.DataSource))
                throw new InvalidOperationException("لم يُحدّد خادم قاعدة البيانات في ملف الاتصال.");

            // نفرض تشفير النقل حتى لو كان قالب الاتصال القديم يطلب تعطيله.
            if (connection.Encrypt == SqlConnectionEncryptOption.Optional)
                connection.Encrypt = SqlConnectionEncryptOption.Mandatory;

            // لا نتجاوز التحقق من شهادة خادم بعيد؛ نسمح بالشهادة المحلية الذاتية فقط عند الحاجة.
            if (!IsLocalServer(connection.DataSource))
                connection.TrustServerCertificate = false;
            else if (!connection.ShouldSerialize("TrustServerCertificate")
                && connection.Encrypt != SqlConnectionEncryptOption.Strict)
            {
                connection.TrustServerCertificate = true;
            }

            return connection.ConnectionString;
        }

        private static bool IsLocalServer(string dataSource)
        {
            string host = dataSource.Trim();
            if (host.StartsWith("tcp:", StringComparison.OrdinalIgnoreCase))
                host = host[4..];

            host = host.Split('\\', ',')[0].Trim();
            return host.Equals(Environment.MachineName, StringComparison.OrdinalIgnoreCase)
                || host.Equals("localhost", StringComparison.OrdinalIgnoreCase)
                || host.Equals("(local)", StringComparison.OrdinalIgnoreCase)
                || host == "."
                || host == "127.0.0.1"
                || host == "::1"
                || host == "[::1]";
        }
    }
}
