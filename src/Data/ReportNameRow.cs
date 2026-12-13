namespace Lab.AspNetCore.Data;

/// <summary>
/// B3 summary 读路径专用行（REQ-2026-044 批② ADR-0061）：M06/M04 生成 DTO
/// InspectionReportName 已随契约摘面消亡，SummaryService 材料映射改读本地实体。
/// 只映射 inspection_report_names 的 NOT NULL 无 default 列（code/name——
/// LabDbContextSchemaTest 规则 2）+ 本读路径所需 summary_name；其余列有 default
/// 或可空，本仓只读不写。
/// </summary>
public sealed class ReportNameRow
{
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string? SummaryName { get; set; }
}
