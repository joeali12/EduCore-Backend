using EduCore.Application.Abstractions;
using EduCore.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;

namespace EduCore.Infrastructure.Persistence;

public sealed class EfUnitOfWork(EduCoreDbContext db) : IUnitOfWork
{
    private const int MaxDeadlockAttempts = 3;

    public async Task<ITransaction> BeginAsync(CancellationToken cancellationToken)
    {
        if (db.Database.CurrentTransaction is not null)
        {
            return new ExistingTransaction();
        }

        return new OwnedTransaction(await db.Database.BeginTransactionAsync(cancellationToken));
    }

    public async Task<T> ExecuteWithRetryAsync<T>(
        Func<CancellationToken, Task<T>> operation,
        CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await operation(cancellationToken);
            }
            catch (Exception exception) when (
                IsDeadlock(exception) &&
                attempt < MaxDeadlockAttempts)
            {
                // The failed transaction has already been rolled back and
                // disposed by the operation. Drop tracked state so the next
                // attempt reloads rows and opens a genuinely fresh transaction.
                db.ChangeTracker.Clear();
                await Task.Delay(Random.Shared.Next(25, 100) * attempt, cancellationToken);
            }
        }
    }

    public Task ExecuteWithRetryAsync(
        Func<CancellationToken, Task> operation,
        CancellationToken cancellationToken) =>
        ExecuteWithRetryAsync(async token =>
        {
            await operation(token);
            return true;
        }, cancellationToken);

    private static bool IsDeadlock(Exception exception)
    {
        // SaveChangesAsync wraps provider errors in DbUpdateException. The
        // whole-transaction retry must inspect the chain, otherwise the exact
        // flush-time deadlocks this retry exists for are never retried.
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is PostgresException postgres &&
                postgres.SqlState == PostgresErrorCodes.DeadlockDetected)
            {
                return true;
            }
        }

        return false;
    }

    private sealed class ExistingTransaction : ITransaction
    {
        public Task CommitAsync(CancellationToken cancellationToken) => Task.CompletedTask;
        public Task RollbackAsync(CancellationToken cancellationToken) => Task.CompletedTask;
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class OwnedTransaction(IDbContextTransaction transaction) : ITransaction
    {
        public Task CommitAsync(CancellationToken cancellationToken) => transaction.CommitAsync(cancellationToken);
        public Task RollbackAsync(CancellationToken cancellationToken) => transaction.RollbackAsync(cancellationToken);
        public ValueTask DisposeAsync() => transaction.DisposeAsync();
    }
}
