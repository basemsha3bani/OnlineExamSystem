using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading.Tasks;

namespace DataRepository.GateWay
{
    // All gateways in a request share the injected, scoped DbContext.
    // Writes are staged until the coordinating operation calls SaveChanges.
    public class ContextGateway<T> where T : class
    {
        private readonly DbConext context;
        public ContextGateway(DbConext context) { this.context = context; }
        public IQueryable<T> Query => context.Set<T>();
        public void Add(T entity) => context.Set<T>().Add(entity);
        public void Delete(T entity) => context.Set<T>().Remove(entity);
        public int SaveChanges() => context.SaveChanges();
        public async Task<int> SaveChangesAsync() => await context.SaveChangesAsync();
        public IDbContextTransaction BeginTransaction() => context.Database.BeginTransaction();
        public T GetById(Expression<Func<T, bool>> predicate, params Expression<Func<T, object>>[] includes)
            => Include(Query, includes).FirstOrDefault(predicate);
        public List<T> List(Expression<Func<T, bool>> predicate = null, params Expression<Func<T, object>>[] includes)
        {
            var query = Include(Query.AsNoTracking(), includes);
            return (predicate == null ? query : query.Where(predicate)).ToList();
        }
        public async Task<List<T>> ListAsync(Expression<Func<T, bool>> predicate = null, params Expression<Func<T, object>>[] includes)
        {
            var query = Include(Query.AsNoTracking(), includes);
            return await (predicate == null ? query : query.Where(predicate)).ToListAsync();
        }
        public List<T> ListPaged(Expression<Func<T, bool>> predicate, int skip, int take, params Expression<Func<T, object>>[] includes)
        {
            var query = Include(Query.AsNoTracking(), includes);
            if (predicate != null) query = query.Where(predicate);
            // Stable order is required for paging to be correct - otherwise pages overlap / skip rows
            return query.OrderBy(x => EF.Property<object>(x, "Id"))
                        .Skip(skip)
                        .Take(take)
                        .ToList();
        }

        public int Count<T>()
        {
            return Query.AsNoTracking().Count();
        }

      

        public int Count(Expression<Func<T, bool>> predicate = null)
        {
            var query = Query.AsNoTracking();
            return predicate != null ? query.Where(predicate).Count() : query.Count();
        }
      
        private IQueryable<T> Include(IQueryable<T> query, Expression<Func<T, object>>[] includes)
        {
            foreach (var include in includes ?? Array.Empty<Expression<Func<T, object>>>())
                query = query.Include(include);
            return query;
        }
    }
}
