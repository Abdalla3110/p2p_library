using DAL.Data;
using Microsoft.EntityFrameworkCore;

namespace DAL.Repositories;

public class Repository<T> : IRepository<T> where T : class
{
    private readonly AppDbContext _db;

    public Repository(AppDbContext db) => _db = db;

    public IQueryable<T> Query() => _db.Set<T>();
    public DbSet<T> Set() => _db.Set<T>();
    public Microsoft.EntityFrameworkCore.ChangeTracking.LocalView<T> Local => _db.Set<T>().Local;
    public Task<T?> FindAsync(params object?[] keyValues) => _db.Set<T>().FindAsync(keyValues).AsTask();
    public void Add(T entity) => _db.Set<T>().Add(entity);
    public void AddRange(IEnumerable<T> entities) => _db.Set<T>().AddRange(entities);
    public void Update(T entity) => _db.Set<T>().Update(entity);
    public void Remove(T entity) => _db.Set<T>().Remove(entity);
    public void RemoveRange(IEnumerable<T> entities) => _db.Set<T>().RemoveRange(entities);
}

public class UnitOfWork : IUnitOfWork
{
    private readonly AppDbContext _db;

    public UnitOfWork(AppDbContext db) => _db = db;

    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) =>
        _db.SaveChangesAsync(cancellationToken);

    public Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default) =>
        _db.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);

    public int SaveChanges() => _db.SaveChanges();
    public void ClearChangeTracker() => _db.ChangeTracker.Clear();
    public Task<Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction> BeginTransactionAsync(CancellationToken cancellationToken = default) =>
        _db.Database.BeginTransactionAsync(cancellationToken);
}
