namespace Application.Interfaces
{
    /// <summary>
    /// Explicit transaction over <see cref="IApplicationDbContext"/>, for handlers that must do more than
    /// one SaveChanges (or publish an event) atomically. A single SaveChanges is already atomic.
    /// </summary>
    public interface IUnitOfWork : IDisposable
    {
        Task BeginTransactionAsync(CancellationToken cancellationToken = default);
        Task CommitAsync(CancellationToken cancellationToken = default);
        Task RollbackAsync(CancellationToken cancellationToken = default);
    }
}
