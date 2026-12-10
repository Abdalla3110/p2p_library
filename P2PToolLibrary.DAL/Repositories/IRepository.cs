using Microsoft.EntityFrameworkCore;

namespace DAL.Repositories;

public interface IRepository<T> where T : class
{
    IQueryable<T> Query();
    DbSet<T> Set();
    Microsoft.EntityFrameworkCore.ChangeTracking.LocalView<T> Local { get; }
    Task<T?> FindAsync(params object?[] keyValues);
    void Add(T entity);
    void AddRange(IEnumerable<T> entities);
    void Update(T entity);
    void Remove(T entity);
    void RemoveRange(IEnumerable<T> entities);
}

public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
    Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default);
    int SaveChanges();
    void ClearChangeTracker();
    Task<Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction> BeginTransactionAsync(CancellationToken cancellationToken = default);
}
