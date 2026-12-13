namespace Lab.AspNetCore.Tests.Harness;

using Lab.AspNetCore.Controllers.Generated;
using Lab.AspNetCore.Persistence;
using Microsoft.EntityFrameworkCore;
using Xunit;

/// <summary>
/// EfFlowStore 真库语义测试（5.75 现场回归）。
/// REQ-2026-044 批②（ADR-0061）：本文件原含 EfCatalogStore 三例（FilterModels
/// keyword/sortOrder/upsert）随 M06/M04 store 面退役删除；EfMethodRequirementStore
/// 真库语义测试另见其删除批（面摘除后无写路径）。
/// 分层（CI=翻译性 / gate=真库）：[Trait("Category", "RealDb")] 标记本测试集，
/// CI 过滤、gate L4 全量跑。
/// 不挂 [Trait("Fn", ...)]：脚手架级。
/// </summary>
[Trait("Category", "RealDb")]
public sealed class EfStorePgTest : IDisposable
{
    private const string Tenant = "PG-T-EFSTORE";

    private readonly LabDbContext db = TestDb.CreateContext();

    public EfStorePgTest()
    {
        TestDb.RequireReachable();
    }

    public void Dispose() => Cleanup();

    private void Cleanup()
    {
        db.SampleReceipts.Where(r => r.TenantId == Tenant).ExecuteDelete();
        db.Contracts.Where(c => c.TenantId == Tenant).ExecuteDelete();
        db.SaveChanges();
    }

    // 5.75 现场回归：act 写路径 = FindReceipt（tracked 实例）原地 FlowHistory.Add + SaveReceipt。
    // EF 默认 ValueComparer 对 List 属性做引用快照 → 同实例 mutate 侦测不到 → jsonb 不落库
    // （症状：act 200 + lastSubmittedBy 已写，但 GET history 恒 []）。真库才能测出。
    [Fact]
    public void SaveReceipt_persistsInPlaceFlowHistoryMutation()
    {
        var store = new EfFlowStore(db);
        var categoryCode = db.ReportNameRows.OrderBy(x => x.Code).Select(x => x.Code).First();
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
    // 引用快照令「tracked 实例原地 mutate 再 Save(自身)」的 jsonb 变更静默不落库。原 subject
    // InspectionParameter.Aliases / InspectionReportName.ExtFields 已随 0007/0013 摘列退役，
    // 字典实体再无 jsonb List 属性——防回归语义由 SaveReceipt flowHistory 测试继续承担。
}
