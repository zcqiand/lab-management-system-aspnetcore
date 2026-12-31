namespace Lab.AspNetCore.Auth.Sso;

using System.Collections.Concurrent;

/// <summary>
/// MenuSnapshotCache - SSO/refresh/密码登录时拉取的 saas 菜单快照，按 userId 进程内缓存。
/// 镜像 springboot MenuSnapshotCache / nextjs menu-snapshot.ts（ADR-0009 方案 B）。
///
/// 2026-08-27 起 demo 兜底删除：miss 不再回退假树，调用方（AuthService.Menus）抛
/// MenusUnavailableException（503），前端回退静态菜单。
/// B 案镜像波（2026-12-29，正典=lab-nextjs menu-snapshot.ts）：快照改双树
/// Record&lt;appCode, 树&gt;（base + en 孪生键），选键见 <see cref="AppCodeForLocale"/>。
/// 局限（单实例部署下可接受）：进程内缓存多实例不共享；TTL 30min 后需 refresh 或重登重新填充。
/// </summary>
public sealed class MenuSnapshotCache
{
    /// <summary>lab 家族在 saas 注册的 appCode（seeds apps.json）。</summary>
    public const string LabAppCode = "lab-management";

    /// <summary>B 案 en 孪生键（saas 语言租户 per-locale client）。</summary>
    public const string LabAppCodeEn = "lab-management-en";

    /// <summary>B 案五语补全（2026-12-31，alice-ja 空菜单实付）：saas per-locale
    /// client 六语齐全（oauth_client seeds-i18n），原映射只接了 en 腿 → ja/tw/de/es
    /// 用户全空菜单。新语言进家族须三处同批：saas client 注册、本清单、AppCodeForLocale。</summary>
    public static readonly string[] PerLocaleAppCodes =
    {
        "lab-management-tw",
        LabAppCodeEn,
        "lab-management-ja",
        "lab-management-de",
        "lab-management-es",
    };

    private sealed record Snapshot(Dictionary<string, List<Controllers.Generated.MenuNode>> MenusByAppCode, DateTime ExpiresAt);

    private readonly ConcurrentDictionary<string, Snapshot> _store = new();
    private readonly TimeSpan _ttl;

    public MenuSnapshotCache() : this(TimeSpan.FromMinutes(30)) { }

    /// <summary>测试用构造器（可注入短 TTL）。</summary>
    public MenuSnapshotCache(TimeSpan ttl) => _ttl = ttl;

    /// <summary>
    /// B 案选键（2026-12-29 镜像波，正典=lab-nextjs menu-snapshot.ts）：locale → 菜单 appCode
    /// 键映射。五语补全（2026-12-31）：en/ja/de/es 族（含子标签，大小写不敏感）→ 对应
    /// per-locale 孪生键；zh 族拆分 zh-TW → -tw，zh/zh-CN（默认）→ <see cref="LabAppCode"/>；
    /// 其余（含 null/空串/乱值）→ base。入参吃全标签（"zh-TW"/"ja-JP"），调用方勿再截
    /// 首主子标签。分工：语言租户孪生行管「有没有」（saas 侧数据），Accept-Language 头管
    /// 「取哪份」（本侧选键）——两通道互补，任一侧缺失都是如实空。
    /// </summary>
    public static string AppCodeForLocale(string? locale)
    {
        var norm = locale?.Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(norm)) return LabAppCode;
        if (norm == "zh-tw" || norm.StartsWith("zh-tw-")) return "lab-management-tw";
        foreach (var key in new[] { "en", "ja", "de", "es" })
        {
            if (norm == key || norm.StartsWith(key + "-")) return $"lab-management-{key}";
        }
        return LabAppCode;
    }

    /// <summary>
    /// 写入/覆盖某用户的菜单快照（B 案双树 Dictionary；调用方对 saas 缺键落空树，
    /// 不跨键 fallback）。空参静默忽略。
    /// </summary>
    public void Put(string? userId, Dictionary<string, List<Controllers.Generated.MenuNode>>? menusByAppCode)
    {
        if (userId is null || menusByAppCode is null) return;
        _store[userId] = new Snapshot(menusByAppCode, DateTime.UtcNow + _ttl);
    }

    /// <summary>
    /// 读某用户的未过期快照按 appCode 取树；miss/过期/键缺失返回 null
    /// （不跨键 fallback，调用方回退静态菜单）。
    /// </summary>
    public List<Controllers.Generated.MenuNode>? Get(string? userId, string appCode)
    {
        if (userId is null) return null;
        if (!_store.TryGetValue(userId, out var snap)) return null;
        if (DateTime.UtcNow > snap.ExpiresAt)
        {
            _store.TryRemove(userId, out _);
            return null;
        }
        return snap.MenusByAppCode.TryGetValue(appCode, out var tree) ? tree : null;
    }

    /// <summary>当前缓存条目数（监控/测试用）。</summary>
    public int Size => _store.Count;
}
