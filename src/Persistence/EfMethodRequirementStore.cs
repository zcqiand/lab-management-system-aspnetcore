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

    // 2026-11-22 live 四方比对分叉收口：PK 已 3 键（V018）——EF Find(2 值) 抛
    // ArgumentException（→ 全局 handler 映 400，CT live 实锤 dead 路径应 404）。
    // 改查询式 R6-1 镜像 nextjs getCalcMethodDb：2 键路径 = standard 升序首个。
    public CalculationMethod? Find(string objectCode, string parameterCode) =>
        db.CalculationMethods
            .Where(r => r.InspectionObjectCode == objectCode
                && r.InspectionParameterCode == parameterCode)
            .OrderBy(r => r.TestingStandardCode)
            .FirstOrDefault();

    // Upsert 谓词随 PK 同步 3 键——2 键谓词会把「同 obj+param 跨 standard」的第二行
    // 误判 dup 改写首行（真库实锤互吞）。
    public void Save(CalculationMethod r) =>
        EfStoreOps.Upsert(db, db.CalculationMethods, r,
            x => x.InspectionObjectCode == r.InspectionObjectCode
                && x.InspectionParameterCode == r.InspectionParameterCode
                && x.TestingStandardCode == r.TestingStandardCode);

    // 2 键路径 Delete = 删该 obj+param 全部 standard 行（nextjs deleteCalcMethodDb 同语义）
    public bool Delete(string objectCode, string parameterCode)
    {
        var deleted = db.CalculationMethods
            .Where(r => r.InspectionObjectCode == objectCode
                && r.InspectionParameterCode == parameterCode)
            .ExecuteDelete();
        return deleted > 0;
    }
}

public sealed class EfRequirementStore(LabDbContext db) : IRequirementStore
{
    public IReadOnlyList<TechnicalRequirement> Filter(
        string? objectCode, string? parameterCode, string? standardCode,
        RequirementVerificationStatus? status) =>
        BuildFilterQuery(db, objectCode, parameterCode, standardCode, status).ToList();

    internal static IQueryable<TechnicalRequirement> BuildFilterQuery(
        LabDbContext db, string? objectCode, string? parameterCode, string? standardCode,
        RequirementVerificationStatus? status) =>
        db.TechnicalRequirements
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

    // SQL PK = 9 列（三业务键 + conditions + 变体族，V020+0016 镜像 SSOT；tenant_id 已摘
    // ——2026-11-09 人裁 tech_req 归全局共享，DB 无列，账 11 收链）。
    // 三键接口 = 精确命中变体族 '' 行（'' 哨兵=不限维度；现库变体行全 ''，行级即族级；
    // 变体行族级语义无消费方，不顺手做——spring 同裁定）。Find 第 4 实参=HasKeys 序的
    // conditions 位。
    public TechnicalRequirement? Find(string objectCode, string parameterCode, string standardCode) =>
        // 9 键 PK 必须传满 9 实参（HasKeys 序 obj/param/std/conditions/brand/model/spec/
        // grade/sieve）——实参数错 → EF ArgumentException → 400（CT live 实锤 tr PUT/GET
        // 死键应 404、活键应 200）。'' 哨兵 = 精确命中变体族 '' 行（账 51 人裁）。
        db.TechnicalRequirements.Find(
            objectCode, parameterCode, standardCode, "", "", "", "", "", "");

    public void Save(TechnicalRequirement t) =>
        EfStoreOps.Upsert(db, db.TechnicalRequirements, t,
            x => x.InspectionObjectCode == t.InspectionObjectCode
                && x.InspectionParameterCode == t.InspectionParameterCode
                && x.JudgmentStandardCode == t.JudgmentStandardCode
                && x.Conditions == t.Conditions
                && x.Brand == t.Brand
                && x.Model == t.Model
                && x.Spec == t.Spec
                && x.Grade == t.Grade
                && x.Sieve == t.Sieve);

    public bool Delete(string objectCode, string parameterCode, string standardCode)
    {
        var existing = db.TechnicalRequirements.Find(
            objectCode, parameterCode, standardCode, "", "", "", "", "", "");
        if (existing is null)
        {
            return false;
        }

        db.TechnicalRequirements.Remove(existing);
        db.SaveChanges();
        return true;
    }
}
