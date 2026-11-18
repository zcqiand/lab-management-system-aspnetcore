namespace Lab.AspNetCore.Persistence;

using Lab.AspNetCore.Controllers.Generated;
using Lab.AspNetCore.Data;
using Microsoft.EntityFrameworkCore;

public sealed class EfMethodStore(LabDbContext db) : IMethodStore
{
    public IReadOnlyList<CalculationMethod> Filter(string? objectCode, string? parameterCode) =>
        BuildFilterQuery(db, objectCode, parameterCode).ToList();

    internal static IQueryable<CalculationMethod> BuildFilterQuery(
        LabDbContext db, string? objectCode, string? parameterCode) =>
        db.CalculationMethods
            .Where(r => objectCode == null || objectCode == "" || r.InspectionObjectCode == objectCode)
            .Where(r => parameterCode == null || parameterCode == "" || r.InspectionParameterCode == parameterCode)
            .OrderBy(r => r.SortOrder);

    public CalculationMethod? Find(string objectCode, string parameterCode) =>
        db.CalculationMethods.Find(objectCode, parameterCode);

    public void Save(CalculationMethod r) =>
        EfStoreOps.Upsert(db, db.CalculationMethods, r,
            x => x.InspectionObjectCode == r.InspectionObjectCode
                && x.InspectionParameterCode == r.InspectionParameterCode);

    public bool Delete(string objectCode, string parameterCode)
    {
        var existing = db.CalculationMethods.Find(objectCode, parameterCode);
        if (existing is null)
        {
            return false;
        }

        db.CalculationMethods.Remove(existing);
        db.SaveChanges();
        return true;
    }
}

public sealed class EfRequirementStore(LabDbContext db) : IRequirementStore
{
    public IReadOnlyList<TechnicalRequirement> Filter(
        string tenantId, string? objectCode, string? parameterCode, string? standardCode,
        RequirementVerificationStatus? status) =>
        BuildFilterQuery(db, tenantId, objectCode, parameterCode, standardCode, status).ToList();

    internal static IQueryable<TechnicalRequirement> BuildFilterQuery(
        LabDbContext db, string tenantId, string? objectCode, string? parameterCode, string? standardCode,
        RequirementVerificationStatus? status) =>
        db.TechnicalRequirements
            .Where(t => t.TenantId == tenantId)
            .Where(t => objectCode == null || objectCode == "" || t.InspectionObjectCode == objectCode)
            .Where(t => parameterCode == null || parameterCode == "" || t.InspectionParameterCode == parameterCode)
            .Where(t => standardCode == null || standardCode == "" || t.JudgmentStandardCode == standardCode)
            .Where(t => status == null || t.VerificationStatus == status)
            .OrderBy(t => t.SortOrder)
            .ThenBy(t => t.InspectionObjectCode)
            .ThenBy(t => t.InspectionParameterCode)
            .ThenBy(t => t.JudgmentStandardCode)
            .ThenBy(t => t.Brand)
            .ThenBy(t => t.Model)
            .ThenBy(t => t.Spec)
            .ThenBy(t => t.Grade)
            .ThenBy(t => t.Sieve);

    // SQL PK = 8 列（三业务键 + 变体族，V020 镜像 SSOT；tenant_id 不在 PK，V012 隔离列走 WHERE）。
    // 三键接口 = 精确命中变体族 '' 行（'' 哨兵=不限维度；现库变体行全 ''，行级即族级；
    // 三键接口 = 精确命中变体族 '' 行（'' 哨兵=不限维度；现库变体行全 ''，行级即族级；
    // 变体行族级语义无消费方，不顺手做——spring 同裁定）。Find 第 4 实参=HasKeys 序的 brand 位。
    public TechnicalRequirement? Find(string tenantId, string objectCode, string parameterCode, string standardCode) =>
        db.TechnicalRequirements.Find(objectCode, parameterCode, standardCode, "") is { } t && t.TenantId == tenantId
            ? t
            : null;

    public void Save(TechnicalRequirement t) =>
        EfStoreOps.Upsert(db, db.TechnicalRequirements, t,
            x => x.InspectionObjectCode == t.InspectionObjectCode
                && x.InspectionParameterCode == t.InspectionParameterCode
                && x.JudgmentStandardCode == t.JudgmentStandardCode
                && x.Brand == t.Brand
                && x.Model == t.Model
                && x.Spec == t.Spec
                && x.Grade == t.Grade
                && x.Sieve == t.Sieve);

    public bool Delete(string tenantId, string objectCode, string parameterCode, string standardCode)
    {
        var existing = db.TechnicalRequirements.Find(objectCode, parameterCode, standardCode, "");
        if (existing is null || existing.TenantId != tenantId)
        {
            return false;
        }

        db.TechnicalRequirements.Remove(existing);
        db.SaveChanges();
        return true;
    }
}
