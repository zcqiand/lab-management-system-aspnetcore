namespace Lab.AspNetCore.Persistence;

using Microsoft.EntityFrameworkCore;

// EfStoreOps 自原 EfCatalogStore.cs 拆出单挂（REQ-2026-044 批② ADR-0061：
// EfCatalogStore/EfDictionaryStore/EfMethodRequirementStore 随 M06/M04 面退役，
// EfFlowStore 仍依赖本 upsert 语义）。防御性 jsonb List 拷贝的命中面注释保留历史。
internal static class EfStoreOps
{
    public static void Upsert<T>(LabDbContext db, DbSet<T> set, T entity,
        System.Linq.Expressions.Expression<Func<T, bool>> match) where T : class
    {
        var existing = set.FirstOrDefault(match);
        if (existing is null)
        {
            set.Add(entity);
        }
        else
        {
            db.Entry(existing).CurrentValues.SetValues(entity);
            // 5.83：EF 默认 ValueComparer 对 jsonb List 属性做引用快照（5.75 SaveReceipt 同根）——
            // 调用方拿 tracked 实例原地 mutate 再 Upsert(自身) 时 SetValues 检测不到 jsonb 变更、
            // 静默不落库。防御性换新实例触发 modified。
            foreach (var p in typeof(T).GetProperties().Where(p =>
                         p.PropertyType.IsGenericType
                         && p.PropertyType.GetGenericTypeDefinition() == typeof(List<>)
                         && p.CanWrite))
            {
                var src = p.GetValue(existing);
                p.SetValue(existing, src is null ? src : Activator.CreateInstance(p.PropertyType, src));
            }
        }

        db.SaveChanges();
    }
}
