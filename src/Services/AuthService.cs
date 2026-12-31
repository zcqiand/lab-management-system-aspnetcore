namespace Lab.AspNetCore.Services;

using System.Security.Authentication;
using System.Text;
using Lab.AspNetCore.Auth.Jwt;
using Lab.AspNetCore.Auth.Sso;
using Lab.AspNetCore.Auth.State;
using Lab.AspNetCore.Controllers.Generated;
using Lab.AspNetCore.Directory;
using Microsoft.Extensions.Options;

/// <summary>
/// M00.F01/F02 + M01.F04/F05 — 认证域（B1，真后端）。对齐 B1 真后端 OAuth 2.0 + JWT 方案（ADR-0008）：
/// JWT HMAC HS256（{@link LabJwtSigner}）+ 真 OAuth 2.0 authorization_code flow（{@link ISaasAuthClient}）
/// + saas /me/whoami + /me/tenants（{@link ISaasMeClient}）+ CSRF state cookie（{@link StateCookieManager}）。
/// </summary>
public sealed class AuthService
{
    internal static readonly IReadOnlyList<string> DemoPermissions = new[]
    {
        "contract:read", "contract:write", "sample:read", "sample:write",
        "report:read", "report:write", "report:issue",
        "inspection:read", "inspection:write", "audit:read", "*",
    };

    private readonly IUserDirectory _directory;
    private readonly LabJwtSigner _jwt;
    private readonly ISaasAuthClient _saasAuth;
    private readonly ISaasMeClient _saasMe;
    private readonly StateCookieManager _stateMgr;
    private readonly IOptions<LabOptions> _opts;
    private readonly MenuSnapshotCache _menuCache;
    private readonly MembershipSnapshotCache _membershipCache;

    public AuthService(
        IUserDirectory directory,
        LabJwtSigner jwt,
        ISaasAuthClient saasAuth,
        ISaasMeClient saasMe,
        StateCookieManager stateMgr,
        IOptions<LabOptions> opts,
        MenuSnapshotCache? menuCache = null,
        MembershipSnapshotCache? membershipCache = null)
    {
        _directory = directory;
        _jwt = jwt;
        _saasAuth = saasAuth;
        _saasMe = saasMe;
        _stateMgr = stateMgr;
        _opts = opts;
        _menuCache = menuCache ?? new MenuSnapshotCache();
        _membershipCache = membershipCache ?? new MembershipSnapshotCache();
    }

    // === M01.F05.I01 密码登录 ===

    public LoginResponse Login(LoginRequest body)
    {
        var username = body.Username ?? "";
        var password = body.Password ?? "";
        if (username.Length == 0 || password.Length == 0)
        {
            throw new ArgumentException("username and password are required");
        }
        // REQ-2026-023（2026-10-11 人裁方案 A）：账密校验代理 saas IdP——请求体账密调
        // saas /api/v1/auth/login（clientId=LAB_SAAS_CLIENT_ID），本地 LAB_AUTH_DEV_PASSWORD /
        // CheckPassword 路径退役（凭据真源=saas 库）。错误映射五仓统一：saas 4xx → 401
        // （不透传）；5xx/不可达/超时 → 502 SAAS_UNAVAILABLE。
        var saasLogin = ProxySaasLogin(username, password);
        var saasUser = saasLogin.User ?? new SaasLoginUser();
        // saas user 无 displayName、availableTenants 无租户名 → 瞬时持 accessToken 拉
        // 平台租户列表富化（与 SsoCallback 同款 best-effort，失败降级 name=tenantId）。
        // 回退链必须 ||/FirstNonEmpty 语义（空串 falsy，?? 接不住）——saas 无 displayName 时为空串。
        var tenantNameById = FetchTenantNames(FirstNonEmpty(saasUser.Id, saasLogin.UserId), saasLogin.AccessToken);
        var tenants = TenantsFromLogin(
            saasLogin.AvailableTenants ?? new List<SaasAvailableTenant>(),
            tenantNameById);
        var user = new CurrentUser
        {
            Id = FirstNonEmpty(saasUser.Id, saasLogin.UserId) ?? "unknown",
            Username = FirstNonEmpty(saasUser.Username, saasUser.Email) ?? "unknown",
            DisplayName = FirstNonEmpty(saasUser.DisplayName, saasUser.Username, saasUser.Email) ?? "未知用户",
            RoleCode = tenants.Count > 0 && tenants[0].RoleIds.Count > 0 ? tenants[0].RoleIds[0] : "member",
        };
        // 密码登录用户无 per-user saas refresh token -> 仍用服务账号拉菜单快照
        // （REQ-2026-023 非目标，行为不动：失败不阻塞登录（warn），miss 时 Menus() 503）。
        try
        {
            var t = _saasAuth.ServiceLoginAsync(_opts.Value.Sso.ServiceUser, _opts.Value.Sso.ServicePassword).GetAwaiter().GetResult();
            CacheMenus(user.Id, t.AccessToken);
        }
        catch (Exception e)
        {
            Console.Error.WriteLine($"[login] service-account menu snapshot failed for {user.Id}: {e.Message}");
        }
        _membershipCache.Put(user.Id, tenants);
        // REQ-2026-023 live 回归（2026-10-11 五目标 401 指纹）：密码登录用户落
        // directory（镜像 SsoCallback Upsert 链）——Me/SwitchTenant 的 ResolveUser
        // 按 sub=saas user id 解析，不落目录必 unknown user 401。5.120 家族裁定：
        // upsert 首选 username（login/me 自洽，回 9 月基线），email 缺失才降级——
        // 目录 Upsert 第二参兼作键与 username，email-first 曾让 me 报 email 而
        // login 报 username（CT 627/628）。
        _directory.Upsert(
            user.Id,
            FirstNonEmpty(user.Username, saasUser.Email) ?? user.Username,
            user.DisplayName,
            user.RoleCode);
        // 2026-09-16 Phase 2 测试切真（T11 live 首跑实证）+ REQ-2026-023：token 带 tenant_id
        // claim（saas currentTenantId ?? 首租户），refresh 维持 dev-placeholder（不透传 saas
        // refreshToken）。与 SSO 路径 Session(labUser, saasUser.CurrentTenantId, …) 同构。
        // 2026-10-20 人裁：claim 落 tenant_key（ResolveTenantKey，平台列表 miss 降级 UUID）。
        return Session(
            user,
            ResolveTenantKey(FirstNonEmpty(saasLogin.CurrentTenantId, tenants.Count > 0 ? tenants[0].TenantId : null), tenantNameById)
                ?? tenants.FirstOrDefault()?.TenantId,
            tenants,
            null);
    }

    /// <summary>
    /// 账密代理出站（REQ-2026-023）。错误归类：saas 4xx → 401（不透传 saas 内部码）；
    /// 5xx/连接失败/超时 → <see cref="SaasIdpUnavailableException"/>（Program.cs 映射 502 SAAS_UNAVAILABLE）。
    /// </summary>
    private SaasLoginResponse ProxySaasLogin(string username, string password)
    {
        try
        {
            return _saasAuth.UserLoginAsync(username, password).GetAwaiter().GetResult();
        }
        catch (SaasAuthException s) when (s.Status >= 400 && s.Status < 500)
        {
            throw new AuthenticationException("Invalid username or password");
        }
        catch (SaasAuthException s)
        {
            throw new SaasIdpUnavailableException("saas IdP unavailable: " + s.Message);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
        {
            throw new SaasIdpUnavailableException("saas IdP unavailable: " + e.Message);
        }
    }

    /// <summary>空串 falsy 回退链（saas 无 displayName 时为空串，?? 接不住）。</summary>
    private static string? FirstNonEmpty(params string?[] values) =>
        values.FirstOrDefault(v => !string.IsNullOrEmpty(v));

    /// <summary>
    /// availableTenants → MyTenant（REQ-2026-023）。过滤 removed/无 tenantId；
    /// nameById 命中时 TenantId=Code=tenantKey、Name=name；miss 降级 Code=Name=TenantId
    /// （2026-10-20 人裁「对外交互用 key」：lab 租户标识=saas tenant_key，非 UUID）。
    /// </summary>
    private static List<MyTenant> TenantsFromLogin(
        List<SaasAvailableTenant> available,
        Dictionary<string, SaasPlatformTenant> nameById)
    {
        return available
            .Where(t => !string.IsNullOrEmpty(t.TenantId) && t.Status != "removed")
            .Select(t =>
            {
                nameById.TryGetValue(t.TenantId!, out var p);
                return new MyTenant
                {
                    TenantId = !string.IsNullOrEmpty(p?.TenantKey) ? p.TenantKey : t.TenantId!,
                    Code = !string.IsNullOrEmpty(p?.TenantKey) ? p.TenantKey : t.TenantId!,
                    Name = !string.IsNullOrEmpty(p?.Name) ? p.Name : t.TenantId!,
                    RoleIds = t.RoleIds?.ToList() ?? new List<string>(),
                };
            }).ToList();
    }

    // === M01.F05.I04 刷新 token ===

    public LoginResponse Refresh(RefreshTokenRequest body) => Refresh(body, null);

    /// <summary>
    /// 1.B⑯② refresh 租户保留链（nextjs 6517279 / rails / fastapi / springboot 镜像）：
    /// authzHeader = Authorization 头（controller 透传）。保留链四步：
    /// ①头链 access claim（ignoreExpiration 验签，陈旧/异签/伪造静默跳过）
    /// ②RT tenant_id claim ③保留租户 ∈ 本链 membership 快照才生效（∉ 弃用）
    /// ④落快照首租户（空快照 claim 仍生效）。修前只读 RT claim 且 RT 不嵌租户
    /// ——每次刷新静默重置回快照首租户。
    /// </summary>
    public LoginResponse Refresh(RefreshTokenRequest body, string? authzHeader)
    {
        if (body?.RefreshToken is null)
        {
            throw new AuthenticationException("missing refresh_token");
        }
        Dictionary<string, object> claims;
        try
        {
            claims = _jwt.Verify(body.RefreshToken);
        }
        catch (ArgumentException e)
        {
            throw new AuthenticationException("invalid refresh_token: " + e.Message);
        }
        if (claims.GetValueOrDefault("typ")?.ToString() != "refresh")
        {
            throw new AuthenticationException("invalid refresh_token: not a refresh token");
        }
        var saasRefresh = claims.GetValueOrDefault("saas_refresh_token")?.ToString();
        if (string.IsNullOrEmpty(saasRefresh))
        {
            throw new AuthenticationException("invalid refresh_token: missing saas_refresh_token claim");
        }
        var t = _saasAuth.TokenAsync("refresh_token", null, saasRefresh, null).GetAwaiter().GetResult();
        var saasUser = _saasMe.WhoamiAsync(t.AccessToken).GetAwaiter().GetResult();
        var memberships = _saasMe.ListMyTenantsAsync(t.AccessToken).GetAwaiter().GetResult();
        // 2026-08-29 修 prod: Refresh 端点漏 Upsert(对比 SsoCallback line 207-211)。
        // 新部署容器内用户目录是空的,FindByEmail 必返 null → 抛 401 →
        // hydrateAuth catch → doRefresh 失败 → 退 ANON → LoginPage 阶段 2 不会触发
        // (用户卡在 "检查登录态...")。修: 跟 SsoCallback 同款 Upsert。
        var labUser = _directory.FindByEmail(saasUser.Email)
            ?? _directory.Upsert(saasUser.Id, saasUser.Email, saasUser.DisplayName ?? "", "viewer");
        // 2026-08-29: Refresh 端点也要更新 saas refresh_token (rotate-once 语义,
        // saas /token 返回新 refresh_token) + CacheMenus 重填 cache。
        _directory.SetSaasRefreshToken(labUser.Id, t.RefreshToken ?? "");
        CacheMenus(labUser.Id, t.AccessToken);
        // 2026-09-15 租户显示名：同 SsoCallback，瞬时持 token 拉平台租户列表注入真名
        var tenantNameById = FetchTenantNames(labUser.Id, t.AccessToken);
        var tenants = TenantsFrom(memberships, tenantNameById);
        _membershipCache.Put(labUser.Id, tenants);
        var retained = RetainedTenant(claims, authzHeader);
        return Session(labUser, RefreshCurrent(retained, tenants), tenants, t.RefreshToken);
    }

    /// <summary>
    /// 保留租户两链取值：①Authorization 头 access token 的 tenant_id claim
    /// （ignoreExpiration 验签——头可能已过期但 claim 仍可信；验签失败=异签/伪造，静默跳过）
    /// ②RT tenant_id claim。
    /// </summary>
    private string? RetainedTenant(Dictionary<string, object> rtClaims, string? authzHeader)
    {
        if (!string.IsNullOrEmpty(authzHeader) && authzHeader.StartsWith("Bearer ", StringComparison.Ordinal))
        {
            try
            {
                var tid = _jwt.Verify(authzHeader["Bearer ".Length..].Trim(), true)
                    .GetValueOrDefault("tenant_id")?.ToString();
                if (!string.IsNullOrEmpty(tid)) return tid;
            }
            catch (ArgumentException)
            {
                // 陈旧签名密钥/伪造头：静默跳过，落 RT claim 链
            }
        }
        return rtClaims.GetValueOrDefault("tenant_id")?.ToString();
    }

    /// <summary>保留租户 ∈ 快照才生效（∉ 弃用）；无保留时落快照首租户（空快照原样）。</summary>
    private static string? RefreshCurrent(string? retained, List<MyTenant> tenants)
    {
        if (!string.IsNullOrEmpty(retained)
            && tenants.Count > 0
            && tenants.All(t => t.TenantId != retained))
        {
            return tenants[0].TenantId;
        }
        if (string.IsNullOrEmpty(retained) && tenants.Count > 0)
        {
            return tenants[0].TenantId;
        }
        return retained;
    }

    public void Logout()
    {
        // 前端清存储;服务端无操作
    }

    // === M01.F05.I05 登出（无状态 JWT,服务端无 session store） ===

    // === M00.F01.I01 当前会话 ===

    public CurrentUserSession Me(IReadOnlyDictionary<string, object> claims)
    {
        var user = ResolveUser(claims);
        // 2026-09-03 租户体系对齐（docs/superpowers/specs/2026-09-03-me-tenant-alignment-design.md §3）：
        // 登录会话租户必须与登录响应同体系（前端 hydrateAuth 的 tenants.find(saas UUID)
        // 必命中 → 否则 awaiting_tenant 卡「检查登录态…」死锁）。
        // REQ-2026-023：密码登录与 SSO 同写 membership 快照（登录响应租户=saas 体系），
        // 快照 hit 优先返回——两类用户同链；miss 时：SSO 用户（有 per-user saas refresh
        // token）抛 401 走 /api/auth/refresh 自愈；密码用户（无 per-user token）降级
        // demo 租户（重启/TTL 后可恢复态，重登即重建快照）。
        var cachedTenants = _membershipCache.Get(user.Id);
        if (cachedTenants is not null)
        {
            var currentTenantId = claims.TryGetValue("tenant_id", out var tenantClaim) && tenantClaim != null
                ? tenantClaim.ToString() ?? ""
                : cachedTenants[0].TenantId;
            return new CurrentUserSession
            {
                User = user,
                Tenants = cachedTenants,
                CurrentTenantId = currentTenantId,
            };
        }
        var saasRefresh = _directory.GetSaasRefreshToken(user.Id);
        if (!string.IsNullOrEmpty(saasRefresh))
        {
            throw new AuthenticationException(
                $"membership snapshot unavailable for user {user.Id} (cache miss); refresh required");
        }
        var demoTenantId = claims.TryGetValue("tenant_id", out var demoTenantClaim) && demoTenantClaim != null
            ? demoTenantClaim.ToString() ?? ""
            : _directory.DefaultTenant().TenantId;
        return new CurrentUserSession
        {
            User = user,
            Tenants = _directory.TenantsOf(user.Username).ToList(),
            CurrentTenantId = demoTenantId,
        };
    }

    // === M00.F02.I01 选租户换发 ===

    public LoginResponse SwitchTenant(IReadOnlyDictionary<string, object> claims, SwitchTenantRequest body)
    {
        var user = ResolveUser(claims);
        var tenantId = body?.TenantId ?? "";
        // REQ-2026-023 live 回归：归属校验对用户当前租户集（membership 快照=登录响应
        // 同体系，写死 demo 字面量会让密码登录用户切 saas 租户 404）；快照 miss 降级
        // demo 目录（与 Me() 降级链一致）。
        var knownTenants = _membershipCache.Get(user.Id)
            ?? _directory.TenantsOf(user.Username).ToList();
        var target = knownTenants.FirstOrDefault(t => t.TenantId == tenantId)
            ?? throw new KeyNotFoundException("Tenant not found");
        return Session(user, target.TenantId, knownTenants, null);
    }

    // === M01.F04.I01 动态菜单 / I02 权限集 ===

    /// <summary>
    /// 动态菜单：SSO/refresh/密码登录时缓存的 saas 快照。miss（快照过期/拉取失败/重启）抛
    /// MenusUnavailableException（Program.cs 映射 503）-- 2026-08-27 起 demo 兜底删除，
    /// 假树不再下发；前端 useBackendMenus 失败回退静态菜单。
    /// B 案镜像波（2026-12-29）：快照双树，appCode 选键（Accept-Language → AppCodeForLocale，
    /// 见 AuthController）；键缺失如实 503，不跨键 fallback。
    /// </summary>
    public List<MenuNode> Menus(IReadOnlyDictionary<string, object>? claims, string appCode)
    {
        var sub = claims?.GetValueOrDefault("sub")?.ToString();
        if (sub is null)
        {
            throw new MenusUnavailableException("missing sub claim; re-login required");
        }
        // 2026-08-29 修 prod 503: MenuSnapshotCache 是进程内 ConcurrentDictionary,
        // VPS 重 deploy / 容器重启即清空 → 旧 token 调 /api/auth/menus 503。
        // miss 时主动用 IUserDirectory 持久化的 saas refresh_token 走 saas /token refresh,
        // 拿新 saas access_token 调 saas /me/menus 填 cache。单实例 OK,多实例部署
        // 需要把 saas refresh_token 持久化到 DB / Redis (Phase 6+ follow-up)。
        var cached = _menuCache.Get(sub, appCode);
        if (cached is not null) return cached;
        var saasRefresh = _directory.GetSaasRefreshToken(sub);
        if (string.IsNullOrEmpty(saasRefresh))
        {
            throw new MenusUnavailableException(
                $"menu snapshot unavailable for user {sub} (cache miss + no saas refresh_token); re-login required");
        }
        try
        {
            var t = _saasAuth.TokenAsync("refresh_token", null, saasRefresh, null).GetAwaiter().GetResult();
            // 2026-09-03 rotate-once 修复（设计 §1 存量雷）：saas /token refresh
            // 消费旧 refresh token 即刻作废并发新的 —— 必须存回，否则本次 reload
            // 把 stored token 烧掉，后续所有 reload/refresh 永久 INVALID_GRANT。
            _directory.SetSaasRefreshToken(sub, t.RefreshToken ?? saasRefresh);
            CacheMenus(sub, t.AccessToken);
            return _menuCache.Get(sub, appCode)
                ?? throw new MenusUnavailableException(
                    $"menu snapshot unavailable for user {sub} (post-refresh still empty)");
        }
        catch (Exception e)
        {
            throw new MenusUnavailableException(
                $"menu snapshot reload failed for user {sub}: {e.Message}; re-login required");
        }
    }

    public PermissionSet Permissions() => new() { Permissions = DemoPermissions.ToList() };

    // === M01.F05.I02 SSO 跳转 / I03 SSO 回调 ===

    public SsoAuthResult SsoAuthorize(string redirectUri, string state)
    {
        // RFC 6749 §4.1.1：redirect_uri + state 由客户端（前端）发起，原样透传给授权服务器。
        // lab 后端是 confidential client,但 OAuth 2.0 标准 authorize 端点必须 saas session
        // 验证资源所有者(用户必须在 saas 端登录,写 saasSession cookie),lab 后端 server-to-server
        // 调不通(HttpOnly + SameSite cookie 无法跨后端获取)。所以 lab 后端不再代理 authorize。
        //
        // 2026-08-29 修 prod 401: 不再调 _saasAuth.AuthorizeAsync(预拿 code),改成直接
        // 302 跳 saas 登录页(带 redirect_uri + state)。saas-vue/saas-react LoginPage 已支持
        // ?redirect_uri=&state= 参数处理:用户登录后自动调 saas-aspnetcore /api/v1/oauth/authorize
        // 拿 code(此时已有 saas session),302 跳回 redirect_uri?code=&state= 给 lab 前端。
        // lab 前端 POST /api/auth/sso/callback {code, state} → SsoCallback 用 clientSecret
        // 调 saas /token (v0.3.20 已放宽不需 session) 拿 access_token + refresh_token。
        if (string.IsNullOrEmpty(redirectUri)) throw new ArgumentException("missing redirect_uri");
        if (string.IsNullOrEmpty(state)) throw new ArgumentException("missing state");
        var ss = _stateMgr.Issue(redirectUri, state);
        // RFC 6749 §4.1.1: OAuth 2.0 授权请求必带 client_id。
        // saas-vue/saas-react LoginPage 的 OAuth 跳板分支需要 client_id 调
        // /api/v1/oauth/authorize 拿 code 跳回 RP。缺 client_id 时跳板分支
        // early return → 用户登录后落到 /tenants → 阻断 OAuth 流程。
        var authorizeUrl = $"{_opts.Value.Sso.EffectiveLoginUrl}/login" +
            $"?redirect_uri={Uri.EscapeDataString(redirectUri)}" +
            $"&state={Uri.EscapeDataString(state)}" +
            $"&client_id={Uri.EscapeDataString(_opts.Value.Sso.ClientId)}";
        return new SsoAuthResult(
            new SsoRedirect { AuthorizeUrl = authorizeUrl, State = state },
            ss.CookieValue);
    }

    public LoginResponse SsoCallback(SsoCallbackRequest body, string cookieValue)
    {
        if (body == null) throw new ArgumentException("missing body");
        // RFC 6749 §4.1.3：grant_type=authorization_code + code + redirect_uri（须与
        // authorize 时一致，saas 侧校验）+ state（§10.12，与 authorize 响应一致）。
        if (body.Grant_type != OAuthGrantType.Authorization_code)
            throw new AuthenticationException("unsupported grant_type");
        // cookie 内 state 与 body.state 配对校验（CSRF）；redirect 一致性由 saas token 端点校验
        _stateMgr.Verify(cookieValue, body.State);
        var t = _saasAuth.TokenAsync("authorization_code", body.Code, null, body.Redirect_uri).GetAwaiter().GetResult();
        var saasUser = _saasMe.WhoamiAsync(t.AccessToken).GetAwaiter().GetResult();
        var memberships = _saasMe.ListMyTenantsAsync(t.AccessToken).GetAwaiter().GetResult();
        var labUser = _directory.FindByEmail(saasUser.Email)
            ?? _directory.Upsert(saasUser.Id, saasUser.Email, saasUser.DisplayName ?? "", "viewer");
        // 2026-08-29: 持久化 saas refresh_token 按 userId → MenuSnapshotCache miss reload 用。
        // 菜单快照：瞬时持有 saas accessToken 的唯一时点，顺手拉菜单进缓存（失败不阻塞登录）
        _directory.SetSaasRefreshToken(labUser.Id, t.RefreshToken ?? "");
        CacheMenus(labUser.Id, t.AccessToken);
        // 2026-09-15 租户显示名：memberships 契约只有 tenantId 不带名字，趁同一
        // 瞬时窗口拉 saas 平台租户列表（GET /api/v1/admin/tenants，guard 只验 JWT）
        // 建 tenantId→{name, tenantKey} 映射填真名（lab-nextjs sso/callback 同款）。
        // 快照与登录响应 tenants 同源 —— Me() 读出的也是真名。失败只 warn 降级
        // name=tenantId（与菜单快照同款 best-effort，不阻塞登录）。
        var tenantNameById = FetchTenantNames(labUser.Id, t.AccessToken);
        _membershipCache.Put(labUser.Id, TenantsFrom(memberships, tenantNameById));
        // 2026-09-03 设计 §4.1.4：token 带 tenant_id claim（whoami currentTenantId），
        // Me() 的 currentTenantId 不再落 demo 默认租户。
        // 2026-10-20 人裁：claim 落 tenant_key（ResolveTenantKey，miss 降级 UUID）。
        return Session(labUser, ResolveTenantKey(saasUser.CurrentTenantId, tenantNameById), TenantsFrom(memberships, tenantNameById), t.RefreshToken);
    }

    // === helpers ===

    private CurrentUser ResolveUser(IReadOnlyDictionary<string, object> claims)
    {
        if (!claims.TryGetValue("sub", out var sub) || sub == null)
        {
            throw new AuthenticationException("missing sub claim");
        }
        var subStr = sub.ToString() ?? "";
        return _directory.FindById(subStr)
            ?? _directory.FindByEmail(subStr)
            ?? _directory.FindByUsername(subStr)
            ?? throw new AuthenticationException("unknown user: " + subStr);
    }

    private LoginResponse Session(CurrentUser user, string? tenantId, string? saasRefreshToken) =>
        Session(user, tenantId, null, saasRefreshToken);

    private LoginResponse Session(CurrentUser user, string? tenantId, List<MyTenant>? tenants, string? saasRefreshToken)
    {
        var accessToken = _jwt.Issue(user.Id, tenantId);
        // 1.B⑯②：新 RT 嵌已选租户（switch-tenant 后刷新不再被快照首租户冲掉）
        var refreshToken = saasRefreshToken == null
            ? _jwt.IssueRefresh(user.Id, "dev-placeholder", tenantId)
            : _jwt.IssueRefresh(user.Id, saasRefreshToken, tenantId);
        var useTenants = tenants ?? _directory.TenantsOf(user.Username).ToList();
        return new LoginResponse
        {
            Token = accessToken,
            RefreshToken = refreshToken,
            User = user,
            Tenants = useTenants,
        };
    }

    /// <summary>
    /// 2026-09-15 租户显示名：拉 saas 平台租户列表建 tenantId→{name, tenantKey} 映射。
    /// 失败（saas 5xx/网络/4xx）只 warn 返空字典 —— 名字降级 tenantId，不阻塞登录
    /// （与 <see cref="CacheMenus"/> 同款 best-effort）。
    /// </summary>
    private Dictionary<string, SaasPlatformTenant> FetchTenantNames(string? userId, string? saasAccessToken)
    {
        if (userId is null || saasAccessToken is null) return new();
        try
        {
            return _saasMe.ListPlatformTenantsAsync(saasAccessToken).GetAwaiter().GetResult()
                .Where(t => !string.IsNullOrEmpty(t.Id))
                .GroupBy(t => t.Id)
                .ToDictionary(g => g.Key, g => g.First());
        }
        catch (Exception e)
        {
            Console.Error.WriteLine($"[tenant-name] lookup failed for {userId}: {e.Message}");
            return new();
        }
    }

    private static List<MyTenant> TenantsFrom(List<SaasTenantMembership> memberships) =>
        TenantsFrom(memberships, new Dictionary<string, SaasPlatformTenant>());

    /// <summary>
    /// memberships → MyTenant。nameById 命中时 TenantId=Code=tenantKey、Name=name；
    /// miss（列表拉取失败/租户未在平台注册）降级 Code=Name=tenantId —— 切换器最差显示 UUID，不空。
    /// 2026-10-20 人裁：lab 租户标识=saas tenant_key（对外交互用 key，非 UUID）。
    /// </summary>
    private static List<MyTenant> TenantsFrom(List<SaasTenantMembership> memberships, Dictionary<string, SaasPlatformTenant> nameById)
    {
        return memberships.Select(m =>
        {
            nameById.TryGetValue(m.TenantId, out var t);
            return new MyTenant
            {
                TenantId = !string.IsNullOrEmpty(t?.TenantKey) ? t.TenantKey : m.TenantId,
                Code = !string.IsNullOrEmpty(t?.TenantKey) ? t.TenantKey : m.TenantId,
                Name = !string.IsNullOrEmpty(t?.Name) ? t.Name : m.TenantId,
                RoleIds = m.RoleIds?.ToList() ?? new List<string>(),
            };
        }).ToList();
    }

    /// <summary>
    /// saas 租户 UUID → tenant_key（2026-10-20 人裁：lab JWT tenant_id claim 落 key）。
    /// 平台列表 miss 时降级原值（与 TenantsFrom/TenantsFromLogin 同语义）。
    /// </summary>
    private static string? ResolveTenantKey(string? saasTenantId, Dictionary<string, SaasPlatformTenant> nameById) =>
        saasTenantId != null
        && nameById.TryGetValue(saasTenantId, out var p)
        && !string.IsNullOrEmpty(p?.TenantKey)
            ? p.TenantKey
            : saasTenantId;

    /// <summary>
    /// 拉菜单进快照缓存。失败只 warn 不抛 -- 菜单不可用不应阻塞登录主流程
    /// （miss 时 Menus() 503 由前端兜底），下次 refresh 重试。
    /// B 案镜像波（2026-12-29，正典=lab-nextjs cacheMenuSnapshot）：一次无参全量拉
    /// saas /me/menus，六键落缓存（2026-12-31 五语补全：base + 五 per-locale 孪生键）；
    /// saas map 缺键如实存空树，不跨键 fallback。
    /// </summary>
    private void CacheMenus(string? userId, string? saasAccessToken)
    {
        if (userId is null || saasAccessToken is null) return;
        try
        {
            var full = _saasMe.ListMyMenusMapAsync(saasAccessToken).GetAwaiter().GetResult();
            var byAppCode = new Dictionary<string, List<MenuNode>>();
            foreach (var key in new[] { MenuSnapshotCache.LabAppCode }.Concat(MenuSnapshotCache.PerLocaleAppCodes))
            {
                var tree = full.TryGetValue(key, out var list) ? list : new List<SaasMenuNode>();
                byAppCode[key] = tree.Select(MapSaasMenu).ToList();
            }
            _menuCache.Put(userId, byAppCode);
        }
        catch (Exception e)
        {
            Console.Error.WriteLine($"[menu] snapshot fetch failed for {userId}: {e.Message}");
        }
    }

    /// <summary>saas EffectiveMenuNode -> 契约 MenuNode（title->label，JsonPropertyName 见 SaasMenuNode.Name；icon 空时按 type 兜底，镜像 springboot SaasMenuMapper）。</summary>
    private static MenuNode MapSaasMenu(SaasMenuNode src)
    {
        var children = (src.Children ?? new List<SaasMenuNode>())
            .OrderBy(c => c.SortOrder)
            .ToList();
        var icon = string.IsNullOrEmpty(src.Icon)
            ? (src.Type == "group" ? "resource" : "file")
            : src.Icon;
        return new MenuNode
        {
            Id = src.Id,
            Label = src.Name,
            Path = src.Path ?? "",
            Icon = icon,
            Children = children.Select(MapSaasMenu).ToList(),
        };
    }

    private static MenuNode Menu(string id, string label, string path) => new()
    {
        Id = id,
        Label = label,
        Path = path,
    };

    public sealed class SsoAuthResult
    {
        public SsoRedirect Redirect { get; }
        public string CookieValue { get; }
        public SsoAuthResult(SsoRedirect redirect, string cookieValue)
        {
            Redirect = redirect;
            CookieValue = cookieValue;
        }
    }
}
