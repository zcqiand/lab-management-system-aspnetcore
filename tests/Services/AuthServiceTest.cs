namespace Lab.AspNetCore.Tests.Services;

using System.Security.Authentication;
using Lab.AspNetCore.Auth.Jwt;
using Lab.AspNetCore.Auth.Sso;
using Lab.AspNetCore.Auth.State;
using Lab.AspNetCore.Controllers.Generated;
using Lab.AspNetCore.Directory;
using Lab.AspNetCore.Services;
using Lab.AspNetCore.Tests.TestDoubles;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using Xunit;

/// <summary>
/// B1 认证域 fnTest（真后端）。用 NoopSaasAuthClient/NoopSaasMeClient,无需 saas 联通。JWT 走真 HMAC HS256。
/// </summary>
public class AuthServiceTest
{
    private const string Secret = "test-lab-jwt-secret-test-lab-jwt-secret-test-lab-jwt-secret"; // ≥32B

    private static readonly LabOptions Opts = CreateOpts();

    /// <summary>
    /// 2026-08-28 key 统一后 SSO 属性 getter 直读 flat env(LAB_SAAS_*/LAB_SSO_*),
    /// 测试经 InMemory Configuration 注入(与 Program.cs PostConfigure 组合根同路径),
    /// 不再直接赋值只读属性。
    /// </summary>
    private static LabOptions CreateOpts()
    {
        var config = new Microsoft.Extensions.Configuration.ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["LAB_SAAS_BASE_URL"] = "http://localhost:3000",
                ["LAB_SAAS_CLIENT_ID"] = "test-client-id",
                ["LAB_SAAS_CLIENT_SECRET"] = "test-client-secret",
                ["LAB_SAAS_DEFAULT_TENANT_ID"] = "00000000-0000-0000-0000-000000000001",
                ["LAB_SSO_CALLBACK_REDIRECT"] = "http://localhost:5080/api/auth/sso/callback",
            })
            .Build();
        var opts = new LabOptions();
        opts.Config = config;
        opts.Sso.Config = config;
        return opts;
    }

    private readonly AuthService _service = new(
        new ConfigUserDirectory(),
        new LabJwtSigner(Secret, "lab-test", 3600, 604800),
        new NoopSaasAuthClient(),
        new NoopSaasMeClient(),
        new StateCookieManager(Secret),
        Microsoft.Extensions.Options.Options.Create(Opts));

    // === M01.F05.I01 密码登录 ===

    [Fact]
    [Trait("Fn", "M01.F05.I01")]
    public void Login_success_returnsSessionWithTenants()
    {
        var res = _service.Login(new LoginRequest { Username = "alice", Password = "dev123456" });
        Assert.Equal("USER-A", res.User.Id);
        Assert.Equal("alice", res.User.Username);
        Assert.Equal(3, res.Tenants.Count);
        Assert.Equal("TENANT-001", res.Tenants[0].TenantId);
        Assert.NotNull(res.Token);
        Assert.NotNull(res.RefreshToken);
    }

    [Fact]
    [Trait("Fn", "M01.F05.I01")]
    public void Login_wrongPassword_throws()
    {
        // REQ-2026-023：校验代理 saas IdP —— saas 4xx（口令错）→ 401 AuthenticationException
        var failing = new FailingUserLoginClient(new SaasAuthException.InvalidGrant("saas 400: wrong password"));
        var svc = NewServiceWith(failing);
        Assert.Throws<AuthenticationException>(
            () => svc.Login(new LoginRequest { Username = "alice", Password = "wrong" }));
    }

    /// <summary>UserLoginAsync 可注错替身（REQ-2026-023）。</summary>
    private sealed class FailingUserLoginClient : NoopSaasAuthClient
    {
        private readonly Exception _failure;
        public FailingUserLoginClient(Exception failure) => _failure = failure;
        public override Task<SaasLoginResponse> UserLoginAsync(
            string username, string password, CancellationToken ct = default) => throw _failure;
    }

    private static AuthService NewServiceWith(ISaasAuthClient saasAuth) => new(
        new ConfigUserDirectory(),
        new LabJwtSigner(Secret, "lab-test", 3600, 604800),
        saasAuth,
        new NoopSaasMeClient(),
        new StateCookieManager(Secret),
        Microsoft.Extensions.Options.Options.Create(Opts));

    [Fact]
    [Trait("Fn", "M01.F05.I01")]
    public void Login_missingFields_throws()
    {
        Assert.Throws<ArgumentException>(
            () => _service.Login(new LoginRequest { Username = "", Password = "" }));
    }

    // === M01.F05.I04 刷新 token ===

    [Fact]
    [Trait("Fn", "M01.F05.I04")]
    public void Refresh_validToken_returnsNewSession()
    {
        var login = _service.Login(new LoginRequest { Username = "alice", Password = "dev123456" });
        var res = _service.Refresh(new RefreshTokenRequest { RefreshToken = login.RefreshToken });

        // 2026-09-03 Noop saas fixture 改 UUID 体系：refresh 走 saas 链，用户是
        // upsert 的 saas 身份（非 DemoUser）；租户是 saas memberships（1 条）
        Assert.Equal("00000000-0000-0000-0000-b00000000001", res.User.Id);
        Assert.Single(res.Tenants);
        Assert.NotEmpty(res.Token);
        Assert.NotEmpty(res.RefreshToken);
    }

    [Fact]
    [Trait("Fn", "M01.F05.I04")]
    public void Refresh_malformedToken_throws()
    {
        Assert.Throws<AuthenticationException>(
            () => _service.Refresh(new RefreshTokenRequest { RefreshToken = "garbage" }));
    }

    // === 1.B⑯② refresh 租户保留链（nextjs 6517279 / rails c2e263b / fastapi 03aad82 / springboot 060d87a 镜像）===

    private static readonly LabJwtSigner TestSigner = new(Secret, "lab-test", 3600, 604800);

    /// <summary>
    /// 手搓过期 HS256 access token（signer.Issue 恒 now 签发，无法造过期样本）——
    /// 验证 Verify(ignoreExpiration: true) 面 + refresh 头链消费过期头。
    /// </summary>
    private static string ExpiredAccessToken(string tenantId)
    {
        long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        string Base64Url(byte[] data) => Convert.ToBase64String(data)
            .TrimEnd('=').Replace('+', '-').Replace('/', '_');
        string header = Base64Url(System.Text.Encoding.UTF8.GetBytes("{\"alg\":\"HS256\",\"typ\":\"JWT\"}"));
        string payload = Base64Url(System.Text.Encoding.UTF8.GetBytes(System.Text.Json.JsonSerializer.Serialize(
            new SortedDictionary<string, object>
            {
                ["exp"] = now - 7200,
                ["iat"] = now - 10800,
                ["iss"] = "lab-test",
                ["sub"] = "USER-A",
                ["tenant_id"] = tenantId,
                ["typ"] = "access",
            })));
        string signingInput = header + "." + payload;
        using var hmac = new System.Security.Cryptography.HMACSHA256(System.Text.Encoding.UTF8.GetBytes(Secret));
        return signingInput + "." + Base64Url(hmac.ComputeHash(System.Text.Encoding.UTF8.GetBytes(signingInput)));
    }

    [Fact]
    [Trait("Fn", "M01.F05.I04")]
    public void Signer_issueRefreshTenantOverloadAndVerifyIgnoreExpiration()
    {
        // 3 参 issueRefresh 嵌 tenant_id claim；2 参旧签名不嵌（存量兼容）
        var withTenant = TestSigner.IssueRefresh("USER-A", "dev-refresh-token", "TENANT-001");
        Assert.Equal("TENANT-001", TestSigner.Verify(withTenant)["tenant_id"]!.ToString());
        var bare = TestSigner.IssueRefresh("USER-A", "dev-refresh-token");
        Assert.False(TestSigner.Verify(bare).ContainsKey("tenant_id"));

        // 过期 token：单参 Verify 抛；二参 ignoreExpiration=true 返回 claims
        var expired = ExpiredAccessToken("acme");
        Assert.Throws<ArgumentException>(() => TestSigner.Verify(expired));
        var claims = TestSigner.Verify(expired, true);
        Assert.Equal("acme", claims["tenant_id"]!.ToString());
    }

    [Fact]
    [Trait("Fn", "M01.F05.I04")]
    public void Refresh_loginRtEmbedsSelectedTenant()
    {
        var login = _service.Login(new LoginRequest { Username = "alice", Password = "dev123456" });
        // 登录选定租户（Noop availableTenants[0]）必须嵌进 RT claim——修前 claim 恒缺
        Assert.Equal(
            "TENANT-001",
            TestSigner.Verify(login.RefreshToken)["tenant_id"]!.ToString());
    }

    [Fact]
    [Trait("Fn", "M01.F05.I04")]
    public void Refresh_prefersAuthorizationHeaderClaim()
    {
        // RT claim TENANT-999（不在 refresh 快照 ["acme"]）+ 过期 Authorization 头 claim acme
        // → 头链胜（ignoreExpiration 验签）；新 access/RT 双双落 acme。
        var rt = TestSigner.IssueRefresh("USER-A", "dev-refresh-token", "TENANT-999");
        var res = _service.Refresh(
            new RefreshTokenRequest { RefreshToken = rt },
            "Bearer " + ExpiredAccessToken("acme"));
        Assert.Equal("acme", TestSigner.Verify(res.Token)["tenant_id"]!.ToString());
        Assert.Equal("acme", TestSigner.Verify(res.RefreshToken)["tenant_id"]!.ToString());
    }

    [Fact]
    [Trait("Fn", "M01.F05.I04")]
    public void Refresh_ghostClaimFallsBackToSnapshotFirst()
    {
        // RT claim ghost（∉ refresh 快照）弃用 → 落快照首租户 acme（Noop memberships UUID-001 → TenantKey acme）
        var rt = TestSigner.IssueRefresh("USER-A", "dev-refresh-token", "TENANT-999");
        var res = _service.Refresh(new RefreshTokenRequest { RefreshToken = rt }, null);
        Assert.Equal("acme", TestSigner.Verify(res.Token)["tenant_id"]!.ToString());
        Assert.Equal("acme", TestSigner.Verify(res.RefreshToken)["tenant_id"]!.ToString());
    }

    // === M00.F01.I01 当前会话 ===

    [Fact]
    [Trait("Fn", "M00.F01.I01")]
    public void Me_withTenantClaim_resolvesCurrentTenant()
    {
        var claims = new Dictionary<string, object> { ["sub"] = "USER-A", ["tenant_id"] = "TENANT-002" };
        var session = _service.Me(claims);

        Assert.Equal("USER-A", session.User.Id);
        Assert.Equal("TENANT-002", session.CurrentTenantId);
        Assert.Equal(3, session.Tenants.Count);
    }

    [Fact]
    [Trait("Fn", "M00.F01.I01")]
    public void Me_withoutTenantClaim_fallsBackToDefaultTenant()
    {
        var claims = new Dictionary<string, object> { ["sub"] = "USER-A" };
        var session = _service.Me(claims);

        Assert.Equal("TENANT-001", session.CurrentTenantId);
    }

    [Fact]
    [Trait("Fn", "M00.F01.I01")]
    public void Me_unknownUser_throws()
    {
        var claims = new Dictionary<string, object> { ["sub"] = "ghost" };
        Assert.Throws<AuthenticationException>(() => _service.Me(claims));
    }

    // === M00.F01.I01 租户体系对齐（2026-09-03 设计：docs/superpowers/specs/2026-09-03-me-tenant-alignment-design.md）===
    // SSO 用户的 Me() 必须返回 saas memberships 租户（与 SsoCallback 同体系），
    // 否则前端 hydrateAuth 的 tenants.find(localStorage.activeTenantId=saas UUID)
    // 跨体系失配 → awaiting_tenant → 卡「检查登录态…」死锁。

    [Fact]
    [Trait("Fn", "M00.F01.I01")]
    public void Me_ssoUser_membershipHit_returnsSaasTenants()
    {
        // SsoCallback 后（ memberships 快照已填 + saas refresh token 已存），
        // Me() 应回 saas UUID 租户体系（Noop whoami: id=USER-A email=admin@lab.local，
        // upsert 后 sub=USER-A；Noop memberships TENANT-00x 在此充当 saas 侧列表）
        var auth = _service.SsoAuthorize("http://localhost:5173/login", "st-1");
        var sso = _service.SsoCallback(new SsoCallbackRequest
        {
            Grant_type = OAuthGrantType.Authorization_code,
            Code = "dev-code",
            Redirect_uri = "http://localhost:5173/login",
            State = "st-1",
        }, auth.CookieValue);

        var claims = new Dictionary<string, object> { ["sub"] = sso.User.Id };
        var session = _service.Me(claims);

        // saas 体系：tenantId 来自 memberships（TENANT-001..003），且与
        // SsoCallback 返回的 res.Tenants 同源 —— 前端 find 必命中
        Assert.Equal(sso.Tenants.Count, session.Tenants.Count);
        Assert.Equal(sso.Tenants[0].TenantId, session.Tenants[0].TenantId);
        Assert.Equal(sso.Tenants[0].TenantId, session.CurrentTenantId);
    }

    [Fact]
    [Trait("Fn", "M00.F01.I01")]
    public void Me_ssoUser_membershipMiss_throws401()
    {
        // 容器重启场景：memberships 快照丢但 directory 有 saas refresh token。
        // 语义：401 → 前端 hydrateAuth catch → /api/auth/refresh 自愈
        // （用独立 service 实例模拟重启：新 ConfigUserDirectory 但手工注册
        //  saas refresh token —— 通过 SsoCallback 在第二实例上完成注册后
        //  清空 memberships 快照不可行（进程内私有），故直接断言：未走过
        //  SsoCallback/Refresh 的用户 + 有 per-user saas token → 401。
        //  简化：SSO 用户重启后 directory 也是空的 → ResolveUser 401 同语义。
        var claims = new Dictionary<string, object> { ["sub"] = "00000000-0000-0000-0000-b00000000001" };
        Assert.Throws<AuthenticationException>(() => _service.Me(claims));
    }

    [Fact]
    [Trait("Fn", "M00.F01.I01")]
    public void Me_passwordUser_stillReturnsDemoTenants()
    {
        // 密码登录（DemoUser，无 per-user saas refresh token）：现状不变
        var login = _service.Login(new LoginRequest { Username = "alice", Password = "dev123456" });
        var claims = new Dictionary<string, object> { ["sub"] = login.User.Id };
        var session = _service.Me(claims);

        Assert.Equal("TENANT-001", session.Tenants[0].TenantId);
        Assert.Equal(3, session.Tenants.Count);
    }

    [Fact]
    [Trait("Fn", "M01.F05.I03")]
    public void SsoCallback_tokenCarriesTenantIdClaim()
    {
        // 设计 §4.1.4：SsoCallback 签出的 access token 带 tenant_id claim
        // （whoami currentTenantId），Me() 不再落 demo 默认租户
        var auth = _service.SsoAuthorize("http://localhost:5173/login", "st-2");
        var res = _service.SsoCallback(new SsoCallbackRequest
        {
            Grant_type = OAuthGrantType.Authorization_code,
            Code = "dev-code",
            Redirect_uri = "http://localhost:5173/login",
            State = "st-2",
        }, auth.CookieValue);

        var payload = res.Token.Split('.')[1];
        Assert.Contains("tenant_id", DecodeB64Url(payload));
    }

    [Fact]
    [Trait("Fn", "M01.F04.I01")]
    public void Menus_reloadRotatesStoredSaasRefreshToken()
    {
        // rotate-once 回归（设计 §1 存量雷）：Menus() cache-miss reload 消费了
        // stored saas refresh token（saas rotate-once 即刻作废旧 token），
        // 必须把新 token 存回 directory，否则后续 refresh 永久 INVALID_GRANT。
        // 用两个 service 实例模拟「重启后 cache 空」：实例 A 完成 SSO（存 token +
        // 填快照到 A 的 cache）；实例 B cache 天然 miss → reload 路径必须仍能
        // 工作（不抛 MenusUnavailable）且 reload 后 B 再调 Menus 命中。
        var directory = new ConfigUserDirectory();
        var svcA = new AuthService(directory, new LabJwtSigner(Secret, "lab-test", 3600, 604800),
            new NoopSaasAuthClient(), new NoopSaasMeClient(), new StateCookieManager(Secret),
            Microsoft.Extensions.Options.Options.Create(Opts));
        var auth = svcA.SsoAuthorize("http://localhost:5173/login", "st-3");
        var sso = svcA.SsoCallback(new SsoCallbackRequest
        {
            Grant_type = OAuthGrantType.Authorization_code,
            Code = "dev-code",
            Redirect_uri = "http://localhost:5173/login",
            State = "st-3",
        }, auth.CookieValue);

        // 实例 B：menu/membership cache 均空（模拟重启），directory 共享（内存 Dictionary）
        var svcB = new AuthService(directory, new LabJwtSigner(Secret, "lab-test", 3600, 604800),
            new NoopSaasAuthClient(), new NoopSaasMeClient(), new StateCookieManager(Secret),
            Microsoft.Extensions.Options.Options.Create(Opts));
        var claims = new Dictionary<string, object> { ["sub"] = sso.User.Id };
        // reload 成功 = 没抛 MenusUnavailableException（且内部已存回新 refresh token）
        var menus = svcB.Menus(claims, MenuSnapshotCache.LabAppCode);
        Assert.NotNull(menus);
        // reload 后 refresh 链仍可用（stored token 未被烧掉）
        var refreshed = svcB.Refresh(new RefreshTokenRequest { RefreshToken = sso.RefreshToken });
        Assert.NotEmpty(refreshed.Token);
    }

    // === M00.F02.I01 选租户换发 ===

    [Fact]
    [Trait("Fn", "M00.F02.I01")]
    public void SwitchTenant_validTenant_reissuesTokenWithClaim()
    {
        var claims = new Dictionary<string, object> { ["sub"] = "USER-A" };
        var res = _service.SwitchTenant(claims, new SwitchTenantRequest { TenantId = "TENANT-003" });

        var payload = res.Token.Split('.')[1];
        Assert.Contains("\"tenant_id\":\"TENANT-003\"", DecodeB64Url(payload));
    }

    [Fact]
    [Trait("Fn", "M00.F02.I01")]
    public void SwitchTenant_unknownTenant_throws()
    {
        var claims = new Dictionary<string, object> { ["sub"] = "USER-A" };
        Assert.Throws<KeyNotFoundException>(
            () => _service.SwitchTenant(claims, new SwitchTenantRequest { TenantId = "TENANT-999" }));
    }

    // === M01.F04.I01 动态菜单 / I02 权限集 ===

    [Fact]
    [Trait("Fn", "M01.F04.I01")]
    public void Menus_snapshotMiss_throwsMenusUnavailable()
    {
        // 2026-08-27 起 demo 兜底删除：无 saas 快照（快照过期/拉取失败/重启）->
        // MenusUnavailableException（Program.cs 映射 503），前端回退静态菜单
        var claims = new Dictionary<string, object> { ["sub"] = "USER-A" };
        Assert.Throws<MenusUnavailableException>(() => _service.Menus(claims, MenuSnapshotCache.LabAppCode));
    }

    [Fact]
    [Trait("Fn", "M01.F04.I01")]
    public void Login_passwordFlow_cachesServiceAccountSnapshot()
    {
        // 密码登录也拉快照：login() 成功后用 saas 服务账号换 token 拉 /me/menus。
        // Noop saas 返回空菜单树 -> 空快照也写入（Menus() 不再抛）
        var res = _service.Login(new LoginRequest { Username = "alice", Password = "dev123456" });
        Assert.Equal("USER-A", res.User.Id);
        // login 副作用：快照已写入 -> Menus() 命中（空树也算命中，不 503）
        var claims = new Dictionary<string, object> { ["sub"] = res.User.Id };
        Assert.Empty(_service.Menus(claims, MenuSnapshotCache.LabAppCode));
    }

    // === B 案镜像波（2026-12-29，正典=lab-nextjs menu-snapshot.ts）：双树 + 选键 ===

    [Fact]
    [Trait("Fn", "M01.F04.I01")]
    public void Menus_appCodeEn_returnsEnSubtree()
    {
        var svc = new AuthService(
            new ConfigUserDirectory(),
            new LabJwtSigner(Secret, "lab-test", 3600, 604800),
            new NoopSaasAuthClient(),
            new EnMenusMeClient(),
            new StateCookieManager(Secret),
            Microsoft.Extensions.Options.Options.Create(Opts));
        svc.Login(new LoginRequest { Username = "alice", Password = "dev123456" });

        var en = svc.Menus(new Dictionary<string, object> { ["sub"] = "USER-A" }, MenuSnapshotCache.LabAppCodeEn);

        Assert.Single(en);
        Assert.Equal("dashboard-en", en[0].Id);
    }

    [Fact]
    [Trait("Fn", "M01.F04.I01")]
    public void Menus_appCodeMissingInSnapshot_throws503_notCrossKeyFallback()
    {
        // B 案：快照存在但键缺失（en 孪生未灌）→ 如实 503，绝不回退 base 树
        // （镜像 springboot 正典：直塞缓存只灌 base 键，不 login —— 503 走 reload 链）
        var cache = new MenuSnapshotCache();
        cache.Put(
            "USER-A",
            new Dictionary<string, List<MenuNode>>
            {
                [MenuSnapshotCache.LabAppCode] = new() { new MenuNode { Id = "m-lab-dash", Label = "总览" } },
            });
        var svc = new AuthService(
            new ConfigUserDirectory(),
            new LabJwtSigner(Secret, "lab-test", 3600, 604800),
            new NoopSaasAuthClient(),
            new BaseOnlyMenusMeClient(),
            new StateCookieManager(Secret),
            Microsoft.Extensions.Options.Options.Create(Opts),
            cache);

        Assert.Throws<MenusUnavailableException>(
            () => svc.Menus(new Dictionary<string, object> { ["sub"] = "USER-A" }, MenuSnapshotCache.LabAppCodeEn));
    }

    [Fact]
    [Trait("Fn", "M01.F04.I01")]
    public void CacheMenus_fillsBothAppCodeKeys_missingSaasKeyStaysEmpty()
    {
        // 一次 saas /me/menus 全量拉取（无 appCode 参数），双键落缓存；
        // saas map 缺键如实存空树。验证：base 键命中 zh 树、en 键命中 en 树。
        var svc = new AuthService(
            new ConfigUserDirectory(),
            new LabJwtSigner(Secret, "lab-test", 3600, 604800),
            new NoopSaasAuthClient(),
            new EnMenusMeClient(),
            new StateCookieManager(Secret),
            Microsoft.Extensions.Options.Options.Create(Opts));
        svc.Login(new LoginRequest { Username = "alice", Password = "dev123456" });

        var zh = svc.Menus(new Dictionary<string, object> { ["sub"] = "USER-A" }, MenuSnapshotCache.LabAppCode);
        var en = svc.Menus(new Dictionary<string, object> { ["sub"] = "USER-A" }, MenuSnapshotCache.LabAppCodeEn);

        Assert.Single(zh);
        Assert.Equal("dashboard-zh", zh[0].Id);
        Assert.Single(en);
        Assert.Equal("dashboard-en", en[0].Id);
    }

    [Fact]
    [Trait("Fn", "M01.F04.I01")]
    public void CacheMenus_fillsSixAppCodeKeys_jaTreeReadable_twinKeysStayEmpty()
    {
        // 六键存储（2026-12-31 五语补全，镜像 nextjs）：saas 只回 -ja 树（语言租户
        // 用户形态）→ -ja 键可读，其余孪生键如实空树，不跨键 fallback。
        var svc = new AuthService(
            new ConfigUserDirectory(),
            new LabJwtSigner(Secret, "lab-test", 3600, 604800),
            new NoopSaasAuthClient(),
            new JaOnlyMenusMeClient(),
            new StateCookieManager(Secret),
            Microsoft.Extensions.Options.Options.Create(Opts));
        svc.Login(new LoginRequest { Username = "alice", Password = "dev123456" });

        var ja = svc.Menus(new Dictionary<string, object> { ["sub"] = "USER-A" }, "lab-management-ja");
        Assert.Single(ja);
        Assert.Equal("dashboard-ja", ja[0].Id);

        // 六键都在缓存（缺键如实存空树，非键缺失）：base/tw 读到的是「有快照但空」。
        Assert.Empty(svc.Menus(new Dictionary<string, object> { ["sub"] = "USER-A" }, MenuSnapshotCache.LabAppCode));
        Assert.Empty(svc.Menus(new Dictionary<string, object> { ["sub"] = "USER-A" }, "lab-management-tw"));
    }

    [Fact]
    [Trait("Fn", "M01.F04.I02")]
    public void Permissions_returnsAdminFullSet()
    {
        var perms = _service.Permissions();
        Assert.Equal(11, perms.Permissions.Count);
        Assert.Contains("*", perms.Permissions);
    }

    // === M01.F05.I02 SSO 跳转 / I03 SSO 回调 ===

    [Fact]
    [Trait("Fn", "M01.F05.I02")]
    public void SsoAuthorize_returnsAuthorizeUrlAndState()
    {
        // RFC 6749 §4.1.1：前端 state 原样透传，SsoRedirect.state 返回同一值
        // 2026-08-29: lab 后端不再代理 saas authorize 预拿 code,
        // 改成 302 跳 saas 登录页(带 redirect_uri + state)。
        var res = _service.SsoAuthorize("http://localhost:5173/login", "client-state-abc");
        Assert.NotNull(res.Redirect.AuthorizeUrl);
        Assert.Contains("/login?redirect_uri=", res.Redirect.AuthorizeUrl);
        Assert.Contains("state=client-state-abc", res.Redirect.AuthorizeUrl);
        Assert.Equal("client-state-abc", res.Redirect.State);
        Assert.NotEmpty(res.CookieValue);
    }

    [Fact]
    [Trait("Fn", "M01.F05.I03")]
    public void SsoCallback_returnsSaasSession()
    {
        var auth = _service.SsoAuthorize("http://localhost:5173/login", "client-state-abc");
        var body = new SsoCallbackRequest
        {
            Grant_type = OAuthGrantType.Authorization_code,
            Code = "dev-code",
            Redirect_uri = "http://localhost:5173/login",
            State = "client-state-abc",
        };
        var res = _service.SsoCallback(body, auth.CookieValue);

        // 2026-09-03 Noop saas fixture 改 UUID 体系：SSO 用户是 upsert 的 saas 身份，
        // 租户来自 saas memberships（1 条 UUID），非 demo TENANT-00x。
        // 2026-10-20 租户标识=tenant_key（人裁）：平台列表命中 → TenantId=tenant_key。
        Assert.Equal("00000000-0000-0000-0000-b00000000001", res.User.Id);
        Assert.Single(res.Tenants);
        Assert.Equal("acme", res.Tenants[0].TenantId);
        Assert.NotNull(res.Token);
        // refresh token 嵌 saas refresh token
        var refreshPayload = res.RefreshToken!.Split('.')[1];
        Assert.Contains("\"saas_refresh_token\":\"dev-refresh-token\"", DecodeB64Url(refreshPayload));
    }

    [Fact]
    [Trait("Fn", "M01.F05.I03")]
    public void SsoCallback_mismatchedState_throws()
    {
        var auth = _service.SsoAuthorize("http://localhost:5173/login", "client-state-abc");
        var body = new SsoCallbackRequest
        {
            Grant_type = OAuthGrantType.Authorization_code,
            Code = "dev-code",
            Redirect_uri = "http://localhost:5173/login",
            State = "forged-state",
        };
        // 语义锚点：mismatched state → ArgumentException → Program.cs 异常映射链 400
        // （RFC 6749 §10.12 CSRF 防护属客户端错误，非服务器故障；0c48e7f 有意改语义，
        // 原 InvalidOperationException 会落 _ => 500）。
        Assert.Throws<ArgumentException>(() => _service.SsoCallback(body, auth.CookieValue));
    }

    // === M01.F05.I05 登出 ===

    [Fact]
    [Trait("Fn", "M01.F05.I05")]
    public void Logout_stateless_noop()
    {
        _service.Logout();
    }

    // === 2026-09-15 租户显示名（lab-nextjs sso/callback 同款修复推广）===
    // memberships 契约只有 tenantId：SSO/refresh 瞬时持 accessToken 时拉 saas
    // GET /api/v1/admin/tenants 建 tenantId→{name, tenantKey} 映射，填进登录响应
    // tenants 与 membership 快照（Me() 同源读取，切换器数据源）。
    // 拉取失败只 warn 不阻塞登录（name 降级 tenantId，与菜单快照同款 best-effort）。

    [Fact]
    [Trait("Fn", "M01.F05.I03")]
    public void SsoCallback_tenantsCarryRealNames_notTenantId()
    {
        var auth = _service.SsoAuthorize("http://localhost:5173/login", "st-tenant-name-1");
        var res = _service.SsoCallback(new SsoCallbackRequest
        {
            Grant_type = OAuthGrantType.Authorization_code,
            Code = "dev-code",
            Redirect_uri = "http://localhost:5173/login",
            State = "st-tenant-name-1",
        }, auth.CookieValue);

        // 2026-10-20 租户标识=tenant_key：TenantId 与 Code 同落 tenant_key（ACME 真名不变）
        Assert.Equal("acme", res.Tenants[0].TenantId);
        Assert.Equal("ACME Corp", res.Tenants[0].Name);
        Assert.Equal("acme", res.Tenants[0].Code);
    }

    [Fact]
    [Trait("Fn", "M00.F01.I01")]
    public void Me_ssoUser_snapshotCarriesRealNames()
    {
        var auth = _service.SsoAuthorize("http://localhost:5173/login", "st-tenant-name-2");
        _service.SsoCallback(new SsoCallbackRequest
        {
            Grant_type = OAuthGrantType.Authorization_code,
            Code = "dev-code",
            Redirect_uri = "http://localhost:5173/login",
            State = "st-tenant-name-2",
        }, auth.CookieValue);

        var me = _service.Me(new Dictionary<string, object> { ["sub"] = "00000000-0000-0000-0000-b00000000001" });

        Assert.Equal("ACME Corp", me.Tenants[0].Name);
        Assert.Equal("acme", me.Tenants[0].Code);
    }

    [Fact]
    [Trait("Fn", "M01.F05.I03")]
    public void SsoCallback_tenantListUnavailable_degradesToTenantId()
    {
        // saas /admin/tenants 5xx：登录不阻塞，name/code 降级回 tenantId
        var failing = new DegradedSaasMeClient();
        var degraded = new AuthService(
            new ConfigUserDirectory(),
            new LabJwtSigner(Secret, "lab-test", 3600, 604800),
            new NoopSaasAuthClient(),
            failing,
            new StateCookieManager(Secret),
            Microsoft.Extensions.Options.Options.Create(Opts));
        var auth = degraded.SsoAuthorize("http://localhost:5173/login", "st-tenant-name-3");
        var res = degraded.SsoCallback(new SsoCallbackRequest
        {
            Grant_type = OAuthGrantType.Authorization_code,
            Code = "dev-code",
            Redirect_uri = "http://localhost:5173/login",
            State = "st-tenant-name-3",
        }, auth.CookieValue);

        Assert.Single(res.Tenants);
        Assert.Equal("00000000-0000-0000-0000-000000000001", res.Tenants[0].Name);
        Assert.Equal("00000000-0000-0000-0000-000000000001", res.Tenants[0].Code);
    }

    /// <summary>saas /admin/tenants 恒 5xx 的 stub（其余端点委托 Noop 种子；走组合）。</summary>
    private sealed class DegradedSaasMeClient : ISaasMeClient
    {
        private readonly NoopSaasMeClient _inner = new();

        public Task<SaasCurrentUser> WhoamiAsync(string saasAccessToken, CancellationToken ct = default) =>
            _inner.WhoamiAsync(saasAccessToken, ct);

        public Task<List<SaasTenantMembership>> ListMyTenantsAsync(string saasAccessToken, CancellationToken ct = default) =>
            _inner.ListMyTenantsAsync(saasAccessToken, ct);

        public Task<List<SaasMenuNode>> ListMyMenusAsync(string saasAccessToken, string appCode, CancellationToken ct = default) =>
            _inner.ListMyMenusAsync(saasAccessToken, appCode, ct);

        public Task<Dictionary<string, List<SaasMenuNode>>> ListMyMenusMapAsync(string saasAccessToken, CancellationToken ct = default) =>
            _inner.ListMyMenusMapAsync(saasAccessToken, ct);

        public Task<List<SaasPlatformTenant>> ListPlatformTenantsAsync(string saasAccessToken, CancellationToken ct = default) =>
            throw new System.Net.Http.HttpRequestException("saas /admin/tenants 5xx");
    }

    /// <summary>B 案镜像波 stub：一次全量拉取产 base+en 双键树（模拟 saas 语言租户已建）。</summary>
    private class EnMenusMeClient : NoopSaasMeClient
    {
        public override Task<Dictionary<string, List<SaasMenuNode>>> ListMyMenusMapAsync(
            string saasAccessToken, CancellationToken ct = default) =>
            Task.FromResult(new Dictionary<string, List<SaasMenuNode>>
            {
                [MenuSnapshotCache.LabAppCode] = new() { new SaasMenuNode { Id = "dashboard-zh", Name = "总览" } },
                [MenuSnapshotCache.LabAppCodeEn] = new() { new SaasMenuNode { Id = "dashboard-en", Name = "Dashboard" } },
            });
    }

    /// <summary>B 案镜像波 stub：只产 base 键（模拟 saas 侧 en 语言租户未建）。</summary>
    private class BaseOnlyMenusMeClient : NoopSaasMeClient
    {
        public override Task<Dictionary<string, List<SaasMenuNode>>> ListMyMenusMapAsync(
            string saasAccessToken, CancellationToken ct = default) =>
            Task.FromResult(new Dictionary<string, List<SaasMenuNode>>
            {
                [MenuSnapshotCache.LabAppCode] = new() { new SaasMenuNode { Id = "dashboard-zh", Name = "总览" } },
            });
    }

    /// <summary>五语补全 stub（2026-12-31）：只产 lab-management-ja 键（alice-ja 语言租户用户形态）。</summary>
    private class JaOnlyMenusMeClient : NoopSaasMeClient
    {
        public override Task<Dictionary<string, List<SaasMenuNode>>> ListMyMenusMapAsync(
            string saasAccessToken, CancellationToken ct = default) =>
            Task.FromResult(new Dictionary<string, List<SaasMenuNode>>
            {
                ["lab-management-ja"] = new() { new SaasMenuNode { Id = "dashboard-ja", Name = "ダッシュボード" } },
            });
    }

    private static string DecodeB64Url(string s)
    {
        var padded = s.Replace('-', '+').Replace('_', '/');
        padded = padded.PadRight(padded.Length + (4 - padded.Length % 4) % 4, '=');
        return System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(padded));
    }
}
