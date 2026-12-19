namespace KonserSetlist.Interfaces;

/// <summary>
/// Generic data-access contract shared by every entity table.
/// Business services depend on this interface instead of the EF Core context,
/// so the storage technology can change without touching the services.
/// </summary>
public interface IRepository<T> where T : class, IEntity
{
    IQueryable<T> GetAll();
    T? GetById(int id);
    ValueTask<T?> GetByIdAsync(int id);
    void Add(T entity);
    Task AddAsync(T entity);
    void Update(T entity);
    Task UpdateAsync(T entity);
    Task DeleteAsync(T entity);
    void SaveChanges();
}
