using Microsoft.EntityFrameworkCore;
using KonserSetlist.Interfaces;
namespace KonserSetlist.DataAccess;
public class GenericRepository<T>(KonserDbContext context) where T : class, IEntity
{
    public IQueryable<T> GetAll() => context.Set<T>(); public ValueTask<T?> GetByIdAsync(int id) => context.Set<T>().FindAsync(id);
    public async Task AddAsync(T entity) { await context.Set<T>().AddAsync(entity); await context.SaveChangesAsync(); }
    public async Task UpdateAsync(T entity) { context.Set<T>().Update(entity); await context.SaveChangesAsync(); }
    public async Task DeleteAsync(T entity) { context.Set<T>().Remove(entity); await context.SaveChangesAsync(); }
}
