using EduCore.Domain.Academic;
using EduCore.Domain.Common;
using EduCore.Infrastructure.Authentication;
using EduCore.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace EduCore.Infrastructure.Tests;

public sealed class UnitOfWorkRetryTests
{
    [Fact]
    public async Task Deadlock_is_retried_with_a_fresh_transaction_and_succeeds_on_the_third_attempt()
    {
        await using var db = CreateContext();
        var unitOfWork = new EfUnitOfWork(db);
        var attempts = 0;

        var result = await unitOfWork.ExecuteWithRetryAsync(_ =>
        {
            attempts++;
            if (attempts < 3)
            {
                throw Deadlock();
            }

            return Task.FromResult("committed");
        }, CancellationToken.None);

        Assert.Equal("committed", result);
        Assert.Equal(3, attempts);
    }

    [Fact]
    public async Task A_fourth_deadlock_is_not_retried()
    {
        await using var db = CreateContext();
        var unitOfWork = new EfUnitOfWork(db);
        var attempts = 0;

        var exception = await Assert.ThrowsAsync<PostgresException>(() =>
            unitOfWork.ExecuteWithRetryAsync<string>(_ =>
            {
                attempts++;
                throw Deadlock();
            }, CancellationToken.None));

        Assert.Equal(PostgresErrorCodes.DeadlockDetected, exception.SqlState);
        Assert.Equal(3, attempts);
    }

    [Fact]
    public async Task Wrapped_deadlock_from_SaveChanges_is_retried()
    {
        await using var db = CreateContext();
        var unitOfWork = new EfUnitOfWork(db);
        var attempts = 0;

        var result = await unitOfWork.ExecuteWithRetryAsync(_ =>
        {
            attempts++;
            if (attempts < 3)
            {
                throw new DbUpdateException("deadlock detected", Deadlock());
            }

            return Task.FromResult("committed");
        }, CancellationToken.None);

        Assert.Equal("committed", result);
        Assert.Equal(3, attempts);
    }

    [Fact]
    public async Task Wrapped_deadlock_clears_tracked_state_before_retrying()
    {
        await using var db = CreateContext();
        var unitOfWork = new EfUnitOfWork(db);
        var attempts = 0;
        db.Students.Attach(new Student
        {
            Id = Guid.NewGuid(),
            TenantId = Guid.NewGuid(),
            StudentCode = "STU-000001",
            FullName = "Tracked Student",
            Status = StudentStatus.Active
        });

        await unitOfWork.ExecuteWithRetryAsync(_ =>
        {
            attempts++;
            if (attempts == 1)
            {
                throw new DbUpdateException("deadlock detected", Deadlock());
            }

            return Task.CompletedTask;
        }, CancellationToken.None);

        Assert.Equal(2, attempts);
        Assert.Empty(db.ChangeTracker.Entries());
    }

    [Fact]
    public async Task Wrapped_unique_violation_is_not_retried()
    {
        await using var db = CreateContext();
        var unitOfWork = new EfUnitOfWork(db);
        var attempts = 0;

        var exception = await Assert.ThrowsAsync<DbUpdateException>(() =>
            unitOfWork.ExecuteWithRetryAsync<string>(_ =>
            {
                attempts++;
                throw new DbUpdateException("unique violation",
                    new PostgresException("unique violation", "ERROR", "ERROR",
                        PostgresErrorCodes.UniqueViolation));
            }, CancellationToken.None));

        Assert.IsType<DbUpdateException>(exception);
        Assert.Equal(1, attempts);
    }

    [Fact]
    public async Task Non_deadlock_postgres_errors_are_not_retried()
    {
        await using var db = CreateContext();
        var unitOfWork = new EfUnitOfWork(db);
        var attempts = 0;

        var exception = await Assert.ThrowsAsync<PostgresException>(() =>
            unitOfWork.ExecuteWithRetryAsync<string>(_ =>
            {
                attempts++;
                throw new PostgresException("unique violation", "ERROR", "ERROR",
                    PostgresErrorCodes.UniqueViolation);
            }, CancellationToken.None));

        Assert.Equal(PostgresErrorCodes.UniqueViolation, exception.SqlState);
        Assert.Equal(1, attempts);
    }

    private static EduCoreDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<EduCoreDbContext>()
            .UseNpgsql("Host=127.0.0.1;Port=1;Database=unused;Username=unused;Password=unused;Timeout=1")
            .Options;
        return new EduCoreDbContext(options, new TenantContext(), new SystemClock());
    }

    private static PostgresException Deadlock() =>
        new("deadlock detected", "ERROR", "ERROR", PostgresErrorCodes.DeadlockDetected);
}
