using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace LeavenOps.Api.Shared.Persistence;

public static class DbErrors
{
    // True when the save failed because another request inserted the same unique value first.
    public static bool IsUniqueViolation(this DbUpdateException ex, string? indexName = null) =>
        ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } pg
        && (indexName is null || pg.ConstraintName == indexName);
}
