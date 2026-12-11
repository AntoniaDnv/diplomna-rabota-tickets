using Microsoft.Data.SqlClient;

namespace QueuEase.Services.Common;

public static class SqlErrors
{
    // SQL Server error 2601: duplicate key in a unique index; 2627: duplicate key in a unique constraint.
    // SaveChanges wraps the SqlException in a DbUpdateException; ExecuteUpdate throws it directly.
    public static bool IsUniqueViolation(Exception exception)
    {
        var sql = exception as SqlException ?? exception.InnerException as SqlException;
        return sql != null && (sql.Number == 2601 || sql.Number == 2627);
    }
}
