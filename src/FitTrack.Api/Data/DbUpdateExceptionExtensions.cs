using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace FitTrack.Api.Data;

public static class DbUpdateExceptionExtensions
{
    private const int SqlDuplicateIndexRow = 2601;
    private const int SqlDuplicateKey = 2627;

    // True when SQL Server refused the save because a unique index or key already holds the value.
    public static bool IsUniqueViolation(this DbUpdateException exception) =>
        exception.InnerException is SqlException { Number: SqlDuplicateIndexRow or SqlDuplicateKey };
}
