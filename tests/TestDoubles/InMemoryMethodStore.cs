namespace Lab.AspNetCore.Tests.TestDoubles;

using System.Collections.Concurrent;
using Lab.AspNetCore.Controllers.Generated;
using Lab.AspNetCore.Data;

/// <summary>
/// M06.F05 计算方法内存存储。复合主键 = (inspectionObjectCode, inspectionParameterCode,
/// testingStandardCode) 3 键（V018 镜像 EF/DB），平台级无 tenant。
/// list 两个可选过滤（空串不过滤），排序 sortOrder asc。
/// 2026-11-22 live 分叉收口批镜像 EfMethodStore：2 键 Find = standard 升序首个（R6-1）；
/// 2 键 Delete = 删该 obj+param 全部 standard 行；Save 3 键唯一。
/// </summary>
public sealed class InMemoryMethodStore : IMethodStore
{
    private readonly ConcurrentDictionary<(string Obj, string Param, string? Std), CalculationMethod> _rules = new();

    private static string N(string? s) => s ?? "";

    public IReadOnlyList<CalculationMethod> Filter(string? objectCode, string? parameterCode) =>
        _rules.Values
            .Where(r => N(objectCode) == "" || r.InspectionObjectCode == N(objectCode))
            .Where(r => N(parameterCode) == "" || r.InspectionParameterCode == N(parameterCode))
            .OrderBy(r => r.SortOrder)
            .ToList();

    public CalculationMethod? Find(string objectCode, string parameterCode) =>
        _rules.Values
            .Where(r => r.InspectionObjectCode == objectCode
                && r.InspectionParameterCode == parameterCode)
            .OrderBy(r => r.TestingStandardCode)
            .FirstOrDefault();

    public void Save(CalculationMethod r) =>
        _rules[(r.InspectionObjectCode, r.InspectionParameterCode, r.TestingStandardCode)] = r;

    public bool Delete(string objectCode, string parameterCode)
    {
        var victims = _rules.Keys
            .Where(k => k.Obj == objectCode && k.Param == parameterCode)
            .ToList();
        foreach (var k in victims)
        {
            _rules.TryRemove(k, out _);
        }
        return victims.Count > 0;
    }
}

/// <summary>
/// M06.F06 技术要求内存存储。业务三键 = (object, parameter, judgmentStandard) + tenant 过滤
/// （镜像 springboot inspection_technical_requirements V005/V012）。
/// list 四过滤（null=不过滤），排序 sortOrder, objectCode, parameterCode, standardCode。
/// brand 删除时四维度引用 SET NULL（经 InMemoryCatalogStore.BrandDeleted 事件）。
/// </summary>
public sealed class InMemoryRequirementStore : IRequirementStore
{
    private readonly ConcurrentDictionary<(string Obj, string Param, string Std), TechnicalRequirement> _rows = new();

    public IReadOnlyList<TechnicalRequirement> Filter(
        string? objectCode, string? parameterCode, string? standardCode,
        RequirementVerificationStatus? status)
    {
        static string N(string? s) => s ?? "";
        return _rows.Values
            .Where(t => N(objectCode) == "" || t.InspectionObjectCode == N(objectCode))
            .Where(t => N(parameterCode) == "" || t.InspectionParameterCode == N(parameterCode))
            .Where(t => N(standardCode) == "" || t.JudgmentStandardCode == N(standardCode))
            .Where(t => status is null || t.VerificationStatus == status)
            .OrderBy(t => t.SortOrder)
            .ThenBy(t => t.InspectionObjectCode)
            .ThenBy(t => t.InspectionParameterCode)
            .ThenBy(t => t.JudgmentStandardCode)
            .ToList();
    }

    public TechnicalRequirement? Find(string objectCode, string parameterCode, string standardCode) =>
        _rows.TryGetValue((objectCode, parameterCode, standardCode), out var t) ? t : null;

    public void Save(TechnicalRequirement t) =>
        _rows[(t.InspectionObjectCode, t.InspectionParameterCode, t.JudgmentStandardCode)] = t;

    public bool Delete(string objectCode, string parameterCode, string standardCode) =>
        _rows.TryRemove((objectCode, parameterCode, standardCode), out _);

    /// <summary>品牌码删除时，把引用该 brand 的技术要求行 brand 列置空（FK SET NULL 语义）。</summary>
    public void OnBrandDeleted(string brandCode)
    {
        foreach (var key in _rows.Keys.Where(k => _rows[k].Brand == brandCode).ToList())
        {
            _rows[key].Brand = "";
        }
    }
}
