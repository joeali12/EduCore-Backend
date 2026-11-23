namespace EduCore.Application.Abstractions;

public interface IUnitOfWork
{
    Task<ITransaction> BeginAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Executes a complete transactional operation with a fresh transaction on
    /// each attempt. PostgreSQL deadlocks (40P01) are retried up to three times
    /// with jitter; callers must keep external side effects outside the retried
    /// operation.
    /// </summary>
    Task<T> ExecuteWithRetryAsync<T>(
        Func<CancellationToken, Task<T>> operation,
        CancellationToken cancellationToken);

    Task ExecuteWithRetryAsync(
        Func<CancellationToken, Task> operation,
        CancellationToken cancellationToken);
}

public interface ITransaction : IAsyncDisposable
{
    Task CommitAsync(CancellationToken cancellationToken);
    Task RollbackAsync(CancellationToken cancellationToken);
}
