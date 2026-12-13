namespace Lab.AspNetCore.Tests.Harness;

using Lab.AspNetCore.Controllers.Generated;
using Lab.AspNetCore.Persistence;
using Microsoft.EntityFrameworkCore;
using Xunit;

/// <summary>
/// EfMethodStore / EfRequirementStore 真库语义测试（2026-11-22 live 四方比对分叉收口批）。
/// 收口前指纹：EF Find 实参个数 ≠ 复合 PK 维数——calc 3 键 PK 传 2 值 / tr 8 键 PK 传 4 值
/// → EF ArgumentException → 全局 handler ArgumentException=400 映射 → 复合键 GET/PUT/DELETE
/// 全线 400（CT live 实锤：dead 路径应 404、tr PUT 真种子键应 200）。
/// 硬依赖共享 PG（TestDb.RequireReachable，不 skip——EfStorePgTest 同约定）。
/// [Trait("Category","RealDb")]：CI 排除、suite gate L4 全量跑。
/// 数据隔离：PG-T- 前缀独立码 + fixture 末尾清理（EfStorePgTest 同约定）。
/// 不挂 [Trait("Fn", ...)]：脚手架级。
/// </summary>
[Trait("Category", "RealDb")]
public sealed class EfMethodRequirementStorePgTest : IDisposable
{
    private const string ObjCode = "OBJ-PG-T-CALC";
    private const string ParamCode = "PAR-PG-T-CALC";
    private const string StdACode = "STD-PG-T-CALC-A";
    private const string StdZCode = "STD-PG-T-CALC-Z";

    private readonly LabDbContext db = TestDb.CreateContext();

    public EfMethodRequirementStorePgTest()
    {
        TestDb.RequireReachable();
        Cleanup();
        SeedParents();
    }

    public void Dispose() => Cleanup();

    private void Cleanup()
    {
        // 断言失败遗留的 tracked 残骸不得在清场 SaveChanges 时回灌（FK 二次炸）
        db.ChangeTracker.Clear();
        // 子行（calc/tr）先清，父行（param/std 特有码）后清——FK 拓扑
        db.CalculationMethods
            .Where(r => r.InspectionObjectCode == ObjCode)
            .ExecuteDelete();
        db.TechnicalRequirements
            .Where(t => t.InspectionObjectCode == ObjCode)
            .ExecuteDelete();
        db.InspectionParameters.Where(p => p.Code == ParamCode).ExecuteDelete();
        db.InspectionStandards.Where(s => s.Code == StdACode || s.Code == StdZCode).ExecuteDelete();
        // 父行（OBJ-PG-T-CALC）与共享父行（SP-SMK-001）跑完即清
        // （2026-12-13 残留源三度复发收口，EfStorePgTest 同款；「父行常驻」旧策略退役）。
        db.InspectionObjects.Where(o => o.Code == ObjCode).ExecuteDelete();
        EfStorePgTest.CleanupSharedSpecialty(db);
        db.SaveChanges();
    }

    /// <summary>真库 FK：calc/tr 的 object/parameter/standard 三面都要父行（DTO 实体间
    /// 无 navigation，单批双插入 EF 拓扑排序不到依赖 → 逐个 SaveChanges，EfStorePgTest 同坑）。</summary>
    private void SeedParents()
    {
        // SP-SMK-001 共享父行 race-safe 播种（EfStorePgTest 同坑同修，2026-12-09：
        // Any()+Add TOCTOU 在 xUnit 集合并行下 23505 必现，撞 PK 即已在）。
        db.Database.ExecuteSql(
            $"INSERT INTO inspection_specialties (code, official_no, name, is_official, enabled, sort_order, created_at, updated_at) VALUES ({EfStorePgTest.SeedSpecialtyCode}, {EfStorePgTest.SeedSpecialtyOfficialNo}, {EfStorePgTest.SeedSpecialtyName}, TRUE, TRUE, 0, {EfStorePgTest.SeedTimestamp}, {EfStorePgTest.SeedTimestamp}) ON CONFLICT (code) DO NOTHING");

        if (!db.InspectionObjects.Any(o => o.Code == ObjCode))
        {

            db.InspectionObjects.Add(new InspectionObject
            {
                Code = ObjCode,
                InspectionSpecialtyCode = "SP-SMK-001",
                SourceProjectNo = "SRC-PG-T-CALC",
                SourceProjectName = "PG 测试项目-CALC",
                Name = "PG 测试对象-CALC",
                SortOrder = 9_999,
                CreatedAt = "2026-01-01T00:00:00Z",
                UpdatedAt = "2026-01-01T00:00:00Z",
            });
            db.SaveChanges();
        }

        if (!db.InspectionParameters.Any(p => p.Code == ParamCode))
        {
            db.InspectionParameters.Add(new InspectionParameter
            {
                Code = ParamCode,
                Name = "PG 测试参数",
                SourceType = InspectionParameterSourceType.Official,
                SortOrder = 9_999,
                CreatedAt = "2026-01-01T00:00:00Z",
                UpdatedAt = "2026-01-01T00:00:00Z",
            });
            db.SaveChanges();
        }

        foreach (var stdCode in new[] { StdACode, StdZCode })
        {
            if (!db.InspectionStandards.Any(s => s.Code == stdCode))
            {
                db.InspectionStandards.Add(new InspectionStandard
                {
                    Code = stdCode,
                    Name = "PG 测试标准",
                    Status = InspectionStandardStatus.Active,
                    SortOrder = 9_999,
                    CreatedAt = "2026-01-01T00:00:00Z",
                    UpdatedAt = "2026-01-01T00:00:00Z",
                });
                db.SaveChanges();
            }
        }
    }

    private static CalculationMethod CalcRow(string obj, string param, string std) => new()
    {
        InspectionObjectCode = obj,
        InspectionParameterCode = param,
        TestingStandardCode = std,
        AlgorithmType = CalculationAlgorithmType.Manual,
        Formula = "",
        Conditions = "",
        RoundingRule = "",
        Remark = "",
        SortOrder = 0,
        CreatedAt = "2026-01-01T00:00:00Z",
        UpdatedAt = "2026-01-01T00:00:00Z",
    };

    private static TechnicalRequirement TrRow(string obj, string param, string std) => new()
    {
        InspectionObjectCode = obj,
        InspectionParameterCode = param,
        JudgmentStandardCode = std,
        Conditions = "", // 0016：conditions 升 9 列 PK 第 4 键，'' 哨兵
        ValueType = RequirementValueType.Numeric,
        Comparison = RequirementComparison.Ge,
        JudgmentMode = RequirementJudgmentMode.Manual,
        VerificationStatus = RequirementVerificationStatus.Draft,
        Brand = "",
        Model = "",
        Grade = "",
        Spec = "",
        Sieve = "",
        Remark = "",
        SortOrder = 0,
        CreatedAt = "2026-01-01T00:00:00Z",
        UpdatedAt = "2026-01-01T00:00:00Z",
    };

    // === 死键：Find/Delete 必须返回 null/false（404 面），不得抛（400 面） ===

    [Fact]
    public void MethodFind_deadTwoKeys_returnsNull_notThrow()
    {
        var store = new EfMethodStore(db);
        Assert.Null(store.Find("DEAD-OBJ", "DEAD-PARAM"));
    }

    [Fact]
    public void MethodDelete_deadTwoKeys_returnsFalse_notThrow()
    {
        var store = new EfMethodStore(db);
        Assert.False(store.Delete("DEAD-OBJ", "DEAD-PARAM"));
    }

    [Fact]
    public void RequirementFind_deadThreeKeys_returnsNull_notThrow()
    {
        var store = new EfRequirementStore(db);
        Assert.Null(store.Find("DEAD-OBJ", "DEAD-PARAM", "DEAD-STD"));
    }

    [Fact]
    public void RequirementDelete_deadThreeKeys_returnsFalse_notThrow()
    {
        var store = new EfRequirementStore(db);
        Assert.False(store.Delete("DEAD-OBJ", "DEAD-PARAM", "DEAD-STD"));
    }

    // === 活键全链：Save 谓词含 standard 维（同 obj+param 跨标准双行不互吞）+ Find 语义 ===

    [Fact]
    public void MethodSave_samePairTwoStandards_bothPersist_findReturnsStandardAscFirst()
    {
        var store = new EfMethodStore(db);
        store.Save(CalcRow(ObjCode, ParamCode, StdZCode));
        store.Save(CalcRow(ObjCode, ParamCode, StdACode));

        var rows = store.Filter(ObjCode, ParamCode);
        Assert.Equal(2, rows.Count);

        // R6-1：2 键路径 = standard 升序首个
        var found = store.Find(ObjCode, ParamCode);
        Assert.NotNull(found);
        Assert.Equal(StdACode, found!.TestingStandardCode);

        // 活键 Delete 只删该 obj+param 全部行（nextjs deleteCalcMethodDb 同语义）
        Assert.True(store.Delete(ObjCode, ParamCode));
        Assert.Empty(store.Filter(ObjCode, ParamCode));
        Assert.False(store.Delete(ObjCode, ParamCode));
    }

    [Fact]
    public void RequirementSave_threeKeysWithSentinelVariants_findHitsEmptySentinelRow()
    {
        var store = new EfRequirementStore(db);
        store.Save(TrRow(ObjCode, ParamCode, StdACode));

        // 三键接口 = 精确命中变体族 '' 哨兵行（账 51 人裁）
        var found = store.Find(ObjCode, ParamCode, StdACode);
        Assert.NotNull(found);
        Assert.Equal("", found!.Brand);

        var variant = TrRow(ObjCode, ParamCode, StdACode);
        variant.Brand = "HRB400-PG-T";
        store.Save(variant);

        // '' 哨兵行不受变体行干扰（8 键 PK 精确寻址）
        var stillSentinel = store.Find(ObjCode, ParamCode, StdACode);
        Assert.NotNull(stillSentinel);
        Assert.Equal("", stillSentinel!.Brand);

        Assert.True(store.Delete(ObjCode, ParamCode, StdACode));
        Assert.Null(store.Find(ObjCode, ParamCode, StdACode));
    }
}
