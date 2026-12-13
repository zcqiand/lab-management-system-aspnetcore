namespace Lab.AspNetCore.Tests.Harness;

using Lab.AspNetCore.Controllers.Generated;
using Lab.AspNetCore.Persistence;
using Microsoft.EntityFrameworkCore;
using Xunit;

/// <summary>
/// lab_test 真库语义测试：EF 路径的真 SQL 行为（ILIKE 匹配 / tenant 隔离 / 排序 / 级联）。
/// 硬依赖共享 PG —— 连不上即失败（TestDb.RequireReachable），不 skip：
/// memory 分支测试掩盖 prod 问题是 v0.2.25/26 两起事故的根因。
///
/// 分层（CI=翻译性 / gate=真库）：[Trait("Category", "RealDb")] 标记本测试集，
/// ci.yml 用 --filter 排除（GitHub runner 够不到内网 PG）；suite gate L4 全量跑。
/// 数据隔离：独立 tenant_id 前缀（PG-T-），全部用例走该前缀；fixture 末尾按前缀清理，
/// 自灌父行（OBJ-PG-T / SP-SMK-001）同样末尾即清——跑完不留行。
/// 不挂 [Trait("Fn", ...)]：脚手架级（LabDbContextModelTest 同约定）。
/// </summary>
[Trait("Category", "RealDb")]
public sealed class EfStorePgTest : IDisposable
{
    private const string Tenant = "PG-T-EFSTORE";
    private const string ObjCode = "OBJ-PG-T";

    // 共享父行播种值（EfMethodRequirementStorePgTest 同值——两处须同步改）
    internal const string SeedSpecialtyCode = "SP-SMK-001";
    internal const string SeedSpecialtyOfficialNo = "OFFICIAL-PG-T";
    internal const string SeedSpecialtyName = "PG 测试专项";
    internal static readonly DateTime SeedTimestamp = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    private readonly LabDbContext db = TestDb.CreateContext();

    public EfStorePgTest()
    {
        TestDb.RequireReachable();
        Cleanup();
        SeedParents();
    }

    public void Dispose() => Cleanup();

    private void Cleanup()
    {
        db.SampleReceipts.Where(r => r.TenantId == Tenant).ExecuteDelete();
        db.Samples.Where(s => s.TenantId == Tenant).ExecuteDelete();
        db.TestRecords.Where(t => t.TenantId == Tenant).ExecuteDelete();
        db.Contracts.Where(c => c.TenantId == Tenant).ExecuteDelete();
        // 四码表 tenant_id 列已摘（EF Ignore）——清场改按本 fixture 的对象外键圈定。
        // brands 防御性删除（当前 fixture 未用 brands，保持原清理面对称）。
        db.InspectionBrands.Where(b => b.InspectionObjectCode == ObjCode).ExecuteDelete();
        db.InspectionModels.Where(m => m.InspectionObjectCode == ObjCode).ExecuteDelete();
        db.InspectionParameters.Where(p => p.Code == "PAR-583").ExecuteDelete();
        db.InspectionReportNames.Where(r => r.Code == "RN-583").ExecuteDelete();
        // 父行也跑完即清（2026-12-13 残留源三度复发收口）：OBJ-PG-T 残留曾三度打穿
        // react/angular gate 的种子纯度断言，「父行常驻」旧策略退役。
        db.InspectionObjects.Where(o => o.Code == ObjCode).ExecuteDelete();
        CleanupSharedSpecialty(db);
        db.SaveChanges();
    }

    /// <summary>SP-SMK-001 共享父行的清场（两类 fixture 共用）：仅当已无 junction 引用
    /// 才删——另一 fixture 并行重灌中（ON CONFLICT DO NOTHING 即在）不误删，
    /// 真实种子若复用同 code 也不动（DELETE 带守卫，非裸删）。</summary>
    internal static void CleanupSharedSpecialty(LabDbContext db)
    {
        db.Database.ExecuteSql(
            $"DELETE FROM inspection_specialties WHERE code = {SeedSpecialtyCode} AND NOT EXISTS (SELECT 1 FROM inspection_specialty_objects WHERE inspection_specialty_code = {SeedSpecialtyCode})");
    }

    /// <summary>真库 FK：inspection_models.inspection_object_code → inspection_objects.code，
    /// 测试数据须先种父行（这正是 memory 分支测不出的约束之一）。</summary>
    private void SeedParents()
    {
        // SP-SMK-001 是两个 Ef harness 类共享的父行：Any()+Add 是 check-then-insert
        // TOCTOU——xUnit 集合并行下两类双双通过 Any 后同插必 23505（2026-12-09 实锤，
        // lab_test 父行常驻假设被重灌打破后必现，且每次倒下的用例不同）。改 race-safe
        // 原子播种：撞 PK 即已在，两类皆安全。
        db.Database.ExecuteSql(
            $"INSERT INTO inspection_specialties (code, official_no, name, is_official, enabled, sort_order, created_at, updated_at) VALUES ({SeedSpecialtyCode}, {SeedSpecialtyOfficialNo}, {SeedSpecialtyName}, TRUE, TRUE, 0, {SeedTimestamp}, {SeedTimestamp}) ON CONFLICT (code) DO NOTHING");

        if (!db.InspectionObjects.Any(o => o.Code == ObjCode))
        {
            db.InspectionObjects.Add(new InspectionObject
            {
                Code = ObjCode,
                InspectionSpecialtyCode = "SP-SMK-001",
                SourceProjectNo = "SRC-PG-T",
                SourceProjectName = "PG 测试项目",
                Name = "PG 测试对象",
                // SortOrder 压尾：运行窗口内该行对并发读者（react/angular gate 若同时
                // 打真库）可见，曾用 0 抢占 lab-react CategoryDictList 默认选中位
                // （客户端按 sortOrder 升序取 [0]），令 categoryDictPages M04.F06.I01
                // 确定性红。运行结束 Cleanup 即删，不再常驻。
                SortOrder = 9_999,
                CreatedAt = "2026-01-01T00:00:00Z",
                UpdatedAt = "2026-01-01T00:00:00Z",
            });
        }

        db.SaveChanges();
    }

    private static InspectionModel Model(string code, string name, int sortOrder = 0) => new()
    {
        Code = code,
        InspectionObjectCode = ObjCode,
        Name = name,
        SortOrder = sortOrder,
        CreatedAt = "2026-01-01T00:00:00Z",
        UpdatedAt = "2026-01-01T00:00:00Z",
    };

    [Fact]
    public void FilterModels_keywordIsCaseInsensitiveLike()
    {
        db.InspectionModels.Add(Model("M-1", "Fire-型号"));
        db.InspectionModels.Add(Model("M-2", "FIRE-型号"));
        db.InspectionModels.Add(Model("M-0", "无关"));
        db.SaveChanges();

        var outList = new EfCatalogStore(db).FilterModels(Tenant, ObjCode, "fire");

        Assert.Equal(2, outList.Count);
        Assert.Contains(outList, m => m.Code == "M-1");
        Assert.Contains(outList, m => m.Code == "M-2");
    }

    [Fact]
    public void FilterModels_sortedBySortOrderThenCode()
    {
        db.InspectionModels.Add(Model("M-B", "b", 1));
        db.InspectionModels.Add(Model("M-A", "a", 1));
        db.InspectionModels.Add(Model("M-Z", "z", 0));
        db.SaveChanges();

        var outList = new EfCatalogStore(db).FilterModels(Tenant, ObjCode, null);

        Assert.Equal(new[] { "M-Z", "M-A", "M-B" }, outList.Select(m => m.Code).ToArray());
    }

    [Fact]
    public void SaveModel_upsertSameKeyUpdates()
    {
        var store = new EfCatalogStore(db);
        store.SaveModel(Model("M-UP", "v1"));
        store.SaveModel(Model("M-UP", "v2")); // 同 tenant+code → SetValues 更新

        var all = store.FilterModels(Tenant, null, "v2");
        Assert.Single(all);
        Assert.Equal("v2", all[0].Name);
    }

    // 5.75 现场回归：act 写路径 = FindReceipt（tracked 实例）原地 FlowHistory.Add + SaveReceipt。
    // EF 默认 ValueComparer 对 List 属性做引用快照 → 同实例 mutate 侦测不到 → jsonb 不落库
    // （症状：act 200 + lastSubmittedBy 已写，但 GET history 恒 []）。真库才能测出。
    [Fact]
    public void SaveReceipt_persistsInPlaceFlowHistoryMutation()
    {
        var store = new EfFlowStore(db);
        var categoryCode = db.InspectionReportNames.OrderBy(x => x.Code).Select(x => x.Code).First();
        db.Contracts.Add(new Contract
        {
            Id = "C-FH",
            TenantId = Tenant,
            ContractCode = "HT-FH",
            ClientUnit = "cu",
            ProjectName = "pn",
            ConstructionUnit = "csu",
            WitnessUnit = "wu",
            Witness = "w",
            Status = ContractStatus.Active,
            // created_at/updated_at 是真 timestamptz 列（schema.ts mode:"string"）——
            // 占位串必须是合法 ISO 时间，"t" 过不了 ISO 转换器（42804 后继 FormatException）
            CreatedAt = "2026-01-01T00:00:00Z",
            UpdatedAt = "2026-01-01T00:00:00Z",
        });
        db.SaveChanges();

        store.SaveReceipt(new SampleReceipt
        {
            Id = "R-FH",
            TenantId = Tenant,
            ContractId = "C-FH",
            CommissionCode = "CM-FH",
            CommissionDate = "2026-09-21",
            CategoryCode = categoryCode,
            ReceivedBy = "alice",
            SampleSource = "client",
            TestCategory = "concrete",
            FlowStatus = FlowStatus.Receiving,
            FlowHistory = new List<FlowHistoryEntry>(),
            CreatedAt = "2026-01-01T00:00:00Z",
            UpdatedAt = "2026-01-01T00:00:00Z",
        });

        // act 写路径同款：FindReceipt 返回 tracked 实例，原地 mutate，再 SaveReceipt
        var tracked = store.FindReceipt(Tenant, "R-FH");
        Assert.NotNull(tracked);
        tracked!.FlowHistory.Add(new FlowHistoryEntry
        {
            Action = FlowAction.Return,
            From = FlowStatus.Task_assignment,
            To = FlowStatus.Receiving,
            Operator = "ct",
            At = "t",
            Reason = "",
        });
        store.SaveReceipt(tracked);

        // 全新 context 重读（同 context 命中已跟踪实例，测不出持久化）
        using var fresh = TestDb.CreateContext();
        var reread = fresh.SampleReceipts.First(r => r.TenantId == Tenant && r.Id == "R-FH");
        Assert.Single(reread.FlowHistory);
        Assert.Equal(FlowAction.Return, reread.FlowHistory[0].Action);
    }

    // 5.83 潜伏面回归：Upsert 的 jsonb List 属性与 5.75 SaveReceipt 同根——EF ValueComparer
    // 引用快照令「tracked 实例原地 mutate 再 Save(自身)」的 jsonb 变更静默不落库。原_subject_
    // InspectionParameter.Aliases / InspectionReportName.ExtFields 已随 0007/0013 摘列退役，
    // 字典实体再无 jsonb List 属性——防回归语义由 SaveReceipt flowHistory 测试继续承担。
}
