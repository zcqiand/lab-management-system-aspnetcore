namespace Lab.AspNetCore.Services;

using Lab.AspNetCore.Controllers.Generated;
using Lab.AspNetCore.Data;

/// <summary>
/// M06.F05 计算方法 CRUD（B2）。复合主键 (objectCode, parameterCode)，平台级无 tenant。
/// 创建默认 algorithmType=Manual、specimenCount=1（镜像 springboot CalculationMethodMapper）。
/// </summary>
public sealed class CalculationMethodService(IMethodStore store)
{
    private static string Now() => DateTimeOffset.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'");

    public IReadOnlyList<CalculationMethod> List(string? objectCode, string? parameterCode) =>
        store.Filter(objectCode, parameterCode);

    public CalculationMethod Get(string objectCode, string parameterCode) =>
        store.Find(objectCode, parameterCode) ?? throw new KeyNotFoundException($"rule {objectCode}/{parameterCode} not found");

    public CalculationMethod Create(CreateCalculationMethodRequest body)
    {
        // 2026-11-22 live 四方比对分叉收口（R6-2 镜像 nextjs calculation-methods/route.ts）：
        // testingStandardCode 契约可空但 DB NN+PK+FK 三重约束——缺省 fail-fast 400 指名
        // （禁兜底塞默认值；收口前 null 直落 EF → "primary key property is null" 500 实锤）
        if (string.IsNullOrEmpty(body.TestingStandardCode))
        {
            throw new ValidationException("testingStandardCode 必填（库列非空且为主键成员）");
        }
        // dup 3 键预查 → 400「已存在」（nextjs route.ts:67-75 同形状；收口前 = 静默覆盖）
        var dup = store.Filter(body.InspectionObjectCode, body.InspectionParameterCode)
            .Any(r => r.TestingStandardCode == body.TestingStandardCode);
        if (dup)
        {
            throw new ValidationException("计算方法已存在（object+parameter+standard）");
        }
        var now = Now();
        var r = new CalculationMethod
        {
            InspectionObjectCode = body.InspectionObjectCode,
            InspectionParameterCode = body.InspectionParameterCode,
            // 可空引用列缺省必须写 NULL 而非 ""：testing_standard_code / report_name_code 带
            // calc_rule_standard_fk / calc_rule_report_fk（SET NULL），"" 非合法 code → 23503 → 500
            // （5.54 live 全量 aspnetcore 实证；springboot/nextjs 缺省均存 NULL）。
            // `!` 治 generated 非空注解（REQ-2026-001 NSwag optional→非空缺口，读侧由
            // LabDbContext 全局 IsNullable 兜底）——列真可空，null 落库合法。
            TestingStandardCode = body.TestingStandardCode!,
            ReportNameCode = body.ReportNameCode!,
            AlgorithmType = body.AlgorithmType ?? CalculationAlgorithmType.Manual,
            Formula = body.Formula ?? "",
            Conditions = body.Conditions ?? "",
            RoundingRule = body.RoundingRule ?? "",
            Remark = body.Remark ?? "",
            SortOrder = body.SortOrder ?? 0,
            CreatedAt = now,
            UpdatedAt = now,
        };
        store.Save(r);
        return r;
    }

    public CalculationMethod Update(string objectCode, string parameterCode, UpdateCalculationMethodRequest body)
    {
        var r = Get(objectCode, parameterCode);
        if (body.TestingStandardCode is not null) r.TestingStandardCode = body.TestingStandardCode;
        if (body.ReportNameCode is not null) r.ReportNameCode = body.ReportNameCode;
        if (body.AlgorithmType is not null) r.AlgorithmType = body.AlgorithmType.Value;
        if (body.Formula is not null) r.Formula = body.Formula;
        if (body.Conditions is not null) r.Conditions = body.Conditions;
        if (body.RoundingRule is not null) r.RoundingRule = body.RoundingRule;
        if (body.Remark is not null) r.Remark = body.Remark;
        if (body.SortOrder is not null) r.SortOrder = body.SortOrder.Value;
        r.UpdatedAt = Now();
        store.Save(r);
        return r;
    }

    public void Delete(string objectCode, string parameterCode)
    {
        if (!store.Delete(objectCode, parameterCode))
        {
            throw new KeyNotFoundException($"rule {objectCode}/{parameterCode} not found");
        }
    }
}

/// <summary>
/// M06.F06 技术要求 CRUD（B2）。业务三键接口；
/// DB PK 已扩 8 列（三键 + 变体族 brand/model/spec/grade/sieve，V020——三键接口=
/// 精确命中变体族 '' 行）。创建默认 numeric/Ge/Manual/Draft。无 tenant 面
/// （2026-11-09 人裁 tech_req 归全局共享——nextjs R6-3 同语义：认证但不过滤；
/// 2026-11-18 账 11 收链摘除）。
/// </summary>
public sealed class TechnicalRequirementService(IRequirementStore store)
{
    private static string Now() => DateTimeOffset.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'");

    public IReadOnlyList<TechnicalRequirement> List(
        string? objectCode, string? parameterCode, string? standardCode,
        RequirementVerificationStatus? status) =>
        store.Filter(objectCode, parameterCode, standardCode, status);

    public TechnicalRequirement Get(string objectCode, string parameterCode, string standardCode) =>
        store.Find(objectCode, parameterCode, standardCode)
            ?? throw new KeyNotFoundException($"requirement {objectCode}/{parameterCode}/{standardCode} not found");

    public TechnicalRequirement Create(CreateTechnicalRequirementRequest body)
    {
        var now = Now();
        var t = new TechnicalRequirement
        {
            InspectionObjectCode = body.InspectionObjectCode,
            InspectionParameterCode = body.InspectionParameterCode,
            JudgmentStandardCode = body.JudgmentStandardCode,
            Conditions = body.Conditions ?? "",
            ValueType = body.ValueType ?? RequirementValueType.Numeric,
            MinValue = body.MinValue,
            MaxValue = body.MaxValue,
            TargetValue = body.TargetValue ?? "",
            Expression = body.Expression ?? "",
            Unit = body.Unit ?? "",
            Comparison = body.Comparison ?? RequirementComparison.Ge,
            JudgmentMode = body.JudgmentMode ?? RequirementJudgmentMode.Manual,
            VerificationStatus = body.VerificationStatus ?? RequirementVerificationStatus.Draft,
            Clause = body.Clause ?? "",
            SourcePage = body.SourcePage,
            SourceHash = body.SourceHash ?? "",
            // V020（账 11 收链，shared 0010_red_surge）：变体列 brand/model/grade/spec/sieve
            // NOT NULL DEFAULT ''（'' 哨兵=不限维度）进 8 列 PK，旧 SET NULL 字典 FK 已撤——
            // 旧注释「缺省须存 NULL」失效：写 NULL 即 23502 → 500，null 归一 ''
            // （镜像 springboot mapper / nextjs .default("").notNull()）。
            // `!` 治 generated 非空注解（REQ-2026-001），归一 '' 后落库合法。
            Brand = body.Brand ?? "",
            Model = body.Model ?? "",
            Grade = body.Grade ?? "",
            Spec = body.Spec ?? "",
            Sieve = body.Sieve ?? "",
            Remark = body.Remark ?? "",
            SortOrder = body.SortOrder ?? 0,
            CreatedAt = now,
            UpdatedAt = now,
        };
        store.Save(t);
        return t;
    }

    public TechnicalRequirement Update(string objectCode, string parameterCode, string standardCode, UpdateTechnicalRequirementRequest body)
    {
        var t = Get(objectCode, parameterCode, standardCode);
        if (body.Conditions is not null) t.Conditions = body.Conditions;
        if (body.ValueType is not null) t.ValueType = body.ValueType.Value;
        if (body.MinValue is not null) t.MinValue = body.MinValue.Value;
        if (body.MaxValue is not null) t.MaxValue = body.MaxValue.Value;
        if (body.TargetValue is not null) t.TargetValue = body.TargetValue;
        if (body.Expression is not null) t.Expression = body.Expression;
        if (body.Unit is not null) t.Unit = body.Unit;
        if (body.Comparison is not null) t.Comparison = body.Comparison.Value;
        if (body.JudgmentMode is not null) t.JudgmentMode = body.JudgmentMode.Value;
        if (body.VerificationStatus is not null) t.VerificationStatus = body.VerificationStatus.Value;
        if (body.Clause is not null) t.Clause = body.Clause;
        if (body.SourcePage is not null) t.SourcePage = body.SourcePage.Value;
        if (body.SourceHash is not null) t.SourceHash = body.SourceHash;
        if (body.Brand is not null) t.Brand = body.Brand;
        if (body.Model is not null) t.Model = body.Model;
        if (body.Grade is not null) t.Grade = body.Grade;
        if (body.Spec is not null) t.Spec = body.Spec;
        if (body.Sieve is not null) t.Sieve = body.Sieve;
        if (body.Remark is not null) t.Remark = body.Remark;
        if (body.SortOrder is not null) t.SortOrder = body.SortOrder.Value;
        t.UpdatedAt = Now();
        store.Save(t);
        return t;
    }

    public void Delete(string objectCode, string parameterCode, string standardCode)
    {
        if (!store.Delete(objectCode, parameterCode, standardCode))
        {
            throw new KeyNotFoundException($"requirement {objectCode}/{parameterCode}/{standardCode} not found");
        }
    }
}
