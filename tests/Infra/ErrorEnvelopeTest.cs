namespace Lab.AspNetCore.Tests.Infra;

using System.Net;
using System.Text;
using System.Text.Json;
using Lab.AspNetCore.Auth.Jwt;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

/// <summary>
/// 2026-11-22 live 四方比对分叉收口批 — 错误 envelope HTTP 形状锁定（真管线，
/// WebApplicationFactory 与 RootSwaggerRedirectTest 同模式）：
///   ① POST /api/calculation-methods 缺 testingStandardCode → 400
///      {"code":"VALIDATION_ERROR","message":"testingStandardCode 必填（…）"}
///      （收口前 = EF PK null → 500 {"error"}；fail-fast 禁兜底）；
///   ② 复合键 dead 路径 GET/PUT → 404 {"code":"NOT_FOUND","message"}
///      （收口前 = EF Find 实参个数 ≠ PK 维数 → ArgumentException → 400）。
/// nextjs 形状真源：src/app/api/calculation-methods/route.ts + api-helpers notFound。
/// [Trait("Category","RealDb")]：②③④ 打真库 lab_test（dead 键查询），CI 排除、
/// gate L4 全量跑；①校验先于落库不触库，随类同批。
/// 不挂 [Trait("Fn", ...)]：错误形状基础设施面（RootSwaggerRedirectTest 同约定）。
/// </summary>
[Trait("Category", "RealDb")]
public class ErrorEnvelopeTest : IClassFixture<ErrorEnvelopeTest.Factory>
{
    public sealed class Factory : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseSetting("JWT_SIGNING_KEY", "unit-test-lab-jwt-signing-key-0123456789abcdef!");
            builder.UseSetting("JWT_ISSUER", "lab-error-envelope-test");
            builder.UseSetting("JWT_TTL_SECONDS", "3600");
            builder.UseSetting("JWT_REFRESH_TTL_SECONDS", "604800");
            builder.UseSetting("LAB_CORS_ALLOWED_ORIGINS", "http://localhost:5201,http://localhost:5202,http://localhost:5203");
            // ②③④ 需真库（dead 键查询走 EF）；TestDb.DefaultUrl 同源 lab_test
            builder.UseSetting("DATABASE_URL", Harness.TestDb.DefaultUrl);
        }
    }

    private readonly Factory _factory;

    public ErrorEnvelopeTest(Factory factory) => _factory = factory;

    private HttpClient AuthedClient()
    {
        // LabJwtSigner.Issue → {sub, tenant_id, typ=access}；issuer 必须用
        // LabTokenValidationFactory 硬编码的 ValidIssuer "lab-management-system"
        // （该工厂不读 env issuer——RootSwaggerRedirectTest 的 JWT_ISSUER 设置仅装饰），
        // secret 与 Factory 的 JWT_SIGNING_KEY 一致。
        var signer = new LabJwtSigner(
            "unit-test-lab-jwt-signing-key-0123456789abcdef!", "lab-management-system", 3600, 604800);
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new("Bearer", signer.Issue("00000000-0000-0000-0000-000000000001", "acme"));
        return client;
    }

    private static async Task<JsonDocument> JsonAsync(HttpResponseMessage resp)
    {
        var body = await resp.Content.ReadAsStringAsync();
        return JsonDocument.Parse(body);
    }

    [Fact]
    public async Task PostCalculationMethod_missingStandard_returns400ValidationErrorEnvelope()
    {
        using var client = AuthedClient();

        var body = """
            {"inspectionObjectCode":"OBJ-X","inspectionParameterCode":"IP-X","formula":"x*2"}
            """;
        using var content = new StringContent(body, Encoding.UTF8, "application/json");
        using var resp = await client.PostAsync("/api/calculation-methods", content);

        Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
        using var json = await JsonAsync(resp);
        Assert.True(json.RootElement.TryGetProperty("code", out var code), "缺 code 键");
        Assert.Equal("VALIDATION_ERROR", code.GetString());
        Assert.True(json.RootElement.TryGetProperty("message", out var message), "缺 message 键");
        Assert.Contains("testingStandardCode", message.GetString());
        Assert.Contains("必填", message.GetString());
    }

    [Fact]
    public async Task GetCalculationMethod_deadTwoKeys_returns404NotFoundEnvelope()
    {
        using var client = AuthedClient();

        using var resp = await client.GetAsync("/api/calculation-methods/DEAD-OBJ/DEAD-PARAM");

        Assert.Equal(HttpStatusCode.NotFound, resp.StatusCode);
        using var json = await JsonAsync(resp);
        Assert.Equal("NOT_FOUND", json.RootElement.GetProperty("code").GetString());
        Assert.False(string.IsNullOrWhiteSpace(json.RootElement.GetProperty("message").GetString()));
    }

    [Fact]
    public async Task GetTechnicalRequirement_deadThreeKeys_returns404NotFoundEnvelope()
    {
        using var client = AuthedClient();

        using var resp = await client.GetAsync("/api/technical-requirements/DEAD-OBJ/DEAD-PARAM/DEAD-STD");

        Assert.Equal(HttpStatusCode.NotFound, resp.StatusCode);
        using var json = await JsonAsync(resp);
        Assert.Equal("NOT_FOUND", json.RootElement.GetProperty("code").GetString());
    }

    [Fact]
    public async Task PutTechnicalRequirement_deadThreeKeys_returns404()
    {
        using var client = AuthedClient();

        using var content = new StringContent("{}", Encoding.UTF8, "application/json");
        using var resp = await client.PutAsync(
            "/api/technical-requirements/DEAD-OBJ/DEAD-PARAM/DEAD-STD", content);

        Assert.Equal(HttpStatusCode.NotFound, resp.StatusCode);
    }
}
