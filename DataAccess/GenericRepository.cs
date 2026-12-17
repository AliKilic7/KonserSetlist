using Microsoft.EntityFrameworkCore;
using KonserSetlist.Interfaces;

namespace KonserSetlist.DataAccess;

/// <summary>EF Core implementation of <see cref="IRepository{T}"/> for any entity that implements <see cref="IEntity"/>.</summary>
public class GenericRepository<T>(KonserDbContext context) : IRepository<T> where T : class, IEntity
{
    private DbSet<T> Set => context.Set<T>();

    public IQueryable<T> GetAll() => Set;
    public T? GetById(int id) => Set.Find(id);
    public ValueTask<T?> GetByIdAsync(int id) => Set.FindAsync(id);
    public void Add(T entity) { Set.Add(entity); context.SaveChanges(); }
    public async Task AddAsync(T entity) { await Set.AddAsync(entity); await context.SaveChangesAsync(); }
    public void Update(T entity) { if (context.Entry(entity).State == EntityState.Detached) Set.Update(entity); context.SaveChanges(); }
    public async Task UpdateAsync(T entity) { if (context.Entry(entity).State == EntityState.Detached) Set.Update(entity); await context.SaveChangesAsync(); }
    public async Task DeleteAsync(T entity) { Set.Remove(entity); await context.SaveChangesAsync(); }
    public void SaveChanges() => context.SaveChanges();
}
