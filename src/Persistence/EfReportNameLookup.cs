namespace Lab.AspNetCore.Persistence;

using Lab.AspNetCore.Data;
using Microsoft.EntityFrameworkCore;

/// <summary>
/// REQ-2026-044 批②（ADR-0061）：M06/M04 store 面退役后本仓对
/// inspection_report_names 的唯一读实现（SummaryService 材料映射）。
/// 全量 List——summary 一次拉全表映射（原 EfDictionaryStore.FilterReportNames(null)
/// 同语义），码表体量小，无分页需求。
/// </summary>
public sealed class EfReportNameLookup(LabDbContext db) : IReportNameLookup
{
    public IReadOnlyList<ReportNameRow> List() =>
        db.ReportNameRows.OrderBy(r => r.Code).ToList();
}
