namespace Lab.AspNetCore.Tests.TestDoubles;

using Lab.AspNetCore.Data;

/// <summary>
/// REQ-2026-044 批②：M06/M04 内存 Store 退役后，summary 材料映射窄读
/// IReportNameLookup 的测试替身（无 DB，语义快照）。
/// </summary>
public sealed class InMemoryReportNameLookup(params ReportNameRow[] rows) : IReportNameLookup
{
    public IReadOnlyList<ReportNameRow> List() => rows.ToList();
}
