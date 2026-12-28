namespace Lab.AspNetCore.Auth.Sso;

using System.Net.Http.Headers;
using System.Net.Http.Json;

/// <summary>
/// SaasMeClient — saas /me/whoami + /me/tenants 调用。
/// </summary>
public interface ISaasMeClient
{
    Task<SaasCurrentUser> WhoamiAsync(string saasAccessToken, CancellationToken ct = default);
    Task<List<SaasTenantMembership>> ListMyTenantsAsync(string saasAccessToken, CancellationToken ct = default);
    /// <summary>saas /me/menus?appCode=...：当前用户在指定 app 下的有效菜单树（EffectiveMenuNode）。</summary>
    Task<List<SaasMenuNode>> ListMyMenusAsync(string saasAccessToken, string appCode, CancellationToken ct = default);
    /// <summary>
    /// B 案镜像波（2026-12-29，正典=lab-nextjs cacheMenuSnapshot）：一次无参全量拉
    /// /api/v1/me/menus，返整张 Record&lt;appCode, 树&gt;（base + en 双键），调用方
    /// 各自落缓存；null 响应体 → 空 map（不抛）。
    /// </summary>
    Task<Dictionary<string, List<SaasMenuNode>>> ListMyMenusMapAsync(string saasAccessToken, CancellationToken ct = default);
    /// <summary>
    /// 2026-09-15 租户显示名：saas GET /api/v1/admin/tenants 平台租户列表（guard 只验 JWT——
    /// 任何登录用户可读）。memberships 契约只有 tenantId 不带名字，SSO/refresh 瞬时持
    /// accessToken 时调本方法建 tenantId→{name, tenantKey} 映射填真名（lab-nextjs 同款修复）。
    /// </summary>
    Task<List<SaasPlatformTenant>> ListPlatformTenantsAsync(string saasAccessToken, CancellationToken ct = default);
}

/// <summary>saas 平台租户行（id/name/tenantKey）。name/tenantKey 用于 memberships 的 tenantId→显示名映射。</summary>
public sealed class SaasPlatformTenant
{
    public string Id { get; set; } = "";
    public string? Name { get; set; }
    public string? TenantKey { get; set; }
}

/// <summary>saas GET /api/v1/admin/tenants 分页壳（与家族 list 端点约定同形）。</summary>
public sealed class SaasPlatformTenantPage
{
    public List<SaasPlatformTenant>? Items { get; set; }
    public long? Total { get; set; }
}

/// <summary>saas EffectiveMenuNode（saas /me/menus 返回形状，字段与 saas DB MenuRow 一致）。</summary>
public sealed class SaasMenuNode
{
    public string Id { get; set; } = "";

    /// <summary>
    /// saas 实际下发字段是 <c>title</c>（2026-09-14 实测 /me/menus payload：
    /// id/clientId/parentId/title/type/path/icon/sortOrder/children）。
    /// 原无注解的 Name 绑 "name" 恒反序列化为空串 → 菜单 label 全空白
    /// （与 lab-nextjs menu-snapshot.ts 同一轮 2026-09-08 /apps 重命名漂移）。
    /// </summary>
    [System.Text.Json.Serialization.JsonPropertyName("title")]
    public string Name { get; set; } = "";
    public string? Path { get; set; }
    public string? Icon { get; set; }
    public string? Type { get; set; }
    public int? SortOrder { get; set; }
    public List<SaasMenuNode>? Children { get; set; }
}

public sealed class SaasCurrentUser
{
    public string Id { get; set; } = "";
    public string Email { get; set; } = "";
    public string? DisplayName { get; set; }
    public List<SaasTenantMembership>? Memberships { get; set; }
    public string? CurrentTenantId { get; set; }
}

public sealed class SaasTenantMembership
{
    public string Id { get; set; } = "";
    public string UserId { get; set; } = "";
    public string TenantId { get; set; } = "";
    public List<string> RoleIds { get; set; } = new();
    public string Status { get; set; } = "";
    public string? JoinedAt { get; set; }
}

public sealed class HttpSaasMeClient : ISaasMeClient
{
    private readonly HttpClient _http;

    public HttpSaasMeClient(HttpClient http, Microsoft.Extensions.Options.IOptions<Lab.AspNetCore.Auth.Jwt.LabOptions> opts)
    {
        _http = http;
        // ADR-0019：SaasBase 缺失且 BaseAddress 未设时 throw,允许测试用 BaseAddress mock。
        if (_http.BaseAddress is null && string.IsNullOrEmpty(opts.Value.Sso.SaasBase))
        {
            throw new InvalidOperationException(
                "LAB_SAAS_BASE_URL required for SaasMeClient (ADR-0019 禁字面默认值). " +
                "Set in appsettings.Development.json (dev) or env (prod), or pass HttpClient with BaseAddress.");
        }
        _http.BaseAddress ??= new Uri(opts.Value.Sso.SaasBase);
        _http.DefaultRequestHeaders.Accept.Clear();
        _http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
    }

    public async Task<SaasCurrentUser> WhoamiAsync(string saasAccessToken, CancellationToken ct = default)
    {
        var req = new HttpRequestMessage(HttpMethod.Get, "/api/v1/me");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", saasAccessToken);
        var resp = await _http.SendAsync(req, ct);
        resp.EnsureSuccessStatusCode();
        return await resp.Content.ReadFromJsonAsync<SaasCurrentUser>(cancellationToken: ct)
            ?? throw new SaasAuthException.UpstreamUnavailable("saas /me returned empty");
    }

    public async Task<List<SaasTenantMembership>> ListMyTenantsAsync(string saasAccessToken, CancellationToken ct = default)
    {
        var req = new HttpRequestMessage(HttpMethod.Get, "/api/v1/me/tenants");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", saasAccessToken);
        var resp = await _http.SendAsync(req, ct);
        resp.EnsureSuccessStatusCode();
        var arr = await resp.Content.ReadFromJsonAsync<SaasTenantMembership[]>(cancellationToken: ct);
        return arr?.ToList() ?? new List<SaasTenantMembership>();
    }

    public async Task<Dictionary<string, List<SaasMenuNode>>> ListMyMenusMapAsync(string saasAccessToken, CancellationToken ct = default)
    {
        var req = new HttpRequestMessage(HttpMethod.Get, "/api/v1/me/menus");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", saasAccessToken);
        var resp = await _http.SendAsync(req, ct);
        resp.EnsureSuccessStatusCode();
        var map = await resp.Content.ReadFromJsonAsync<Dictionary<string, List<SaasMenuNode>>>(cancellationToken: ct);
        return map ?? new Dictionary<string, List<SaasMenuNode>>();
    }

    public async Task<List<SaasMenuNode>> ListMyMenusAsync(string saasAccessToken, string appCode, CancellationToken ct = default)
    {
        // B 案镜像波：canonical 取数=无参全量拉整张 map，本地按 appCode 查表；
        // map 缺 appCode 返空（不要写零长度假数组进缓存 — 与 msw noop 一致）。
        var map = await ListMyMenusMapAsync(saasAccessToken, ct);
        return map.TryGetValue(appCode, out var list) && list is not null
            ? list
            : new List<SaasMenuNode>();
    }

    public async Task<List<SaasPlatformTenant>> ListPlatformTenantsAsync(string saasAccessToken, CancellationToken ct = default)
    {
        var req = new HttpRequestMessage(HttpMethod.Get, "/api/v1/admin/tenants?page=0&pageSize=100");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", saasAccessToken);
        var resp = await _http.SendAsync(req, ct);
        resp.EnsureSuccessStatusCode();
        var page = await resp.Content.ReadFromJsonAsync<SaasPlatformTenantPage>(cancellationToken: ct);
        return page?.Items ?? new List<SaasPlatformTenant>();
    }
}
