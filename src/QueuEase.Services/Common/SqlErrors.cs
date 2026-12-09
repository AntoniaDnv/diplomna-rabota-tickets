using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace QueuEase.Services.Common;

public static class SqlErrors
{
    // SQL Server error 2601: duplicate key in a unique index; 2627: duplicate key in a unique constraint.
    // EF Core wraps the SqlException inside a DbUpdateException.
    public static bool IsUniqueViolation(DbUpdateException exception)
    {
        return exception.InnerException is SqlException sql && (sql.Number == 2601 || sql.Number == 2627);
    }
}
