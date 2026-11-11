using Xunit;

namespace EduCore.Infrastructure.Tests;

/// <summary>
/// Shares one <see cref="PostgresFixture"/> across all PostgreSQL integration
/// tests so schema bootstrap (roles, EF migrations, RLS) runs once. Parallel
/// <c>IClassFixture</c> instances against the shared CI database race on the
/// same objects and fail with duplicate-relation / deadlock errors.
/// </summary>
[CollectionDefinition(Name)]
public sealed class PostgresCollection : ICollectionFixture<PostgresFixture>
{
    public const string Name = "Postgres";
}
