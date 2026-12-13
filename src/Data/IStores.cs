namespace Lab.AspNetCore.Data;

using Lab.AspNetCore.Controllers.Generated;

// EF Core 换装（lab_dev 共库）抽的仓储契约：签名 = 内存测试替身 Store 公共面原样上提，
// service/controller/fnTest 一行不动。两个实现：
//   tests/TestDoubles 内存 Store -- 测试专用（无 DB，语义快照）
//   Persistence/Ef*Store -- EF Core + Npgsql，镜像 shared SQL（真实 FK/唯一约束生效）
// 注意：BrandDeleted 事件 / OnBrandDeleted（V011 SET NULL 模拟）刻意不进接口 --
// EF 模式下该语义由 DB 的 ON DELETE SET NULL 原生承担。
// REQ-2026-044 批②（ADR-0061）：M06/M04 面摘除——ICatalogStore/IMethodStore/
// IRequirementStore/IDictionaryStore/IJunctionStore 随 route 面退役；B3 读路径
// （summary 材料映射）收窄为 IReportNameLookup。

public interface IFlowStore
{
    // 合同 M02.F01
    IReadOnlyList<Contract> FilterContracts(string tenantId, string? keyword, ContractStatus? status);
    Contract? FindContract(string tenantId, string id);
    bool ContractReferenced(string contractId);
    void SaveContract(Contract c);
    bool DeleteContract(string tenantId, string id);

    // 接样 M03.F01（含 B4 summary）
    IReadOnlyList<SampleReceipt> FilterReceipts(string tenantId, string? contractId, FlowStatus? flowStatus, string? keyword, string? filter = null);
    IReadOnlyList<SampleReceipt> Summary(string tenantId, string categoryCode, string dateFrom, string dateTo);
    IReadOnlyList<SampleReceipt> FlowQueue(string tenantId, FlowStatus stage, int pageSize);
    SampleReceipt? FindReceipt(string tenantId, string id);
    SampleReceipt? FindReceiptAnyTenant(string id);
    void SaveReceipt(SampleReceipt r);
    bool DeleteReceipt(string tenantId, string id, out int cascadedSamples);

    // 样品 M03.F03
    IReadOnlyList<Sample> FilterSamples(string tenantId, string? receiptId, string? keyword);
    Sample? FindSample(string tenantId, string id);
    bool ReceiptExists(string receiptId);
    bool ContractExists(string contractId);
    void SaveSample(Sample s);
    bool DeleteSample(string tenantId, string id);
    int CountSamples(string tenantId);
    int CountContracts(string tenantId);

    // 检测记录 M03.F03.I06-I11
    IReadOnlyList<TestRecord> FilterRecords(string tenantId, string? sampleId);
    TestRecord? FindRecord(string tenantId, string id);
    void SaveRecord(TestRecord t);
    bool DeleteRecord(string tenantId, string id);
}

/// <summary>
/// B3 专用窄读接口：报告名称 code → summaryName 映射（SummaryService M05.F01.I03
/// 材料合格率用）。REQ-2026-044 批②后这是本仓对 inspection_report_names 表的
/// 唯一读面；表本体归 rules 域（批③前端直连），本仓不再提供其 CRUD。
/// </summary>
public interface IReportNameLookup
{
    IReadOnlyList<ReportNameRow> List();
}
