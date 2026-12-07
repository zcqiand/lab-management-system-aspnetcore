namespace Lab.AspNetCore.Tests.Services;

using Lab.AspNetCore.Controllers.Generated;
using Lab.AspNetCore.Services;
using Lab.AspNetCore.Tests.TestDoubles;
using Xunit;

/// <summary>
/// M06.F05 计算方法 + M06.F06 技术要求 fnTest（B2）。
/// 语义基准：lab-springboot CalculationMethodServiceTest / TechnicalRequirementServiceTest
/// （复合键 / 默认值 manual+1 / 四过滤 / PATCH / 404）。
/// </summary>
public class MethodAndRequirementServiceTest
{
    private static CalculationMethod Rule(string obj, string param, int sortOrder = 0, CalculationAlgorithmType algo = CalculationAlgorithmType.Formula) => new()
    {
        InspectionObjectCode = obj,
        InspectionParameterCode = param,
        AlgorithmType = algo,
        CreatedAt = "t",
        UpdatedAt = "t",
        SortOrder = sortOrder,
    };

    // === M06.F05 计算方法 ===

    [Fact]
    [Trait("Fn", "M06.F05.I01")]
    public void ListRules_dualFilter()
    {
        var store = new InMemoryMethodStore();
        store.Save(Rule("OBJ-A", "P-1"));
        store.Save(Rule("OBJ-A", "P-2"));
        store.Save(Rule("OBJ-B", "P-1"));
        var service = new CalculationMethodService(store);

        Assert.Equal(2, service.List("OBJ-A", null).Count);
        Assert.Single(service.List("OBJ-A", "P-2"));
        Assert.Equal(3, service.List(null, null).Count); // 空串/null 不过滤
    }

    [Fact]
    [Trait("Fn", "M06.F05.I02")]
    public void GetRule_compositeKey_missing404()
    {
        var service = new CalculationMethodService(new InMemoryMethodStore());
        Assert.Throws<KeyNotFoundException>(() => service.Get("OBJ-A", "GHOST"));
    }

    [Fact]
    [Trait("Fn", "M06.F05.I03")]
    public void CreateRule_defaultsManual()
    {
        var service = new CalculationMethodService(new InMemoryMethodStore());

        var r = service.Create(new CreateCalculationMethodRequest
        {
            InspectionObjectCode = "OBJ-A",
            InspectionParameterCode = "P-NEW",
            // 2026-11-22 live 分叉收口批：testingStandardCode 库列 NN+PK+FK——缺省
            // 400 指名（R6-2 fail-fast），Create 测试体随批补齐
            TestingStandardCode = "STD-1",
        });

        Assert.Equal(CalculationAlgorithmType.Manual, r.AlgorithmType); // 默认 manual
        Assert.Equal(r.CreatedAt, r.UpdatedAt);
    }

    [Fact]
    [Trait("Fn", "M06.F05.I03")]
    public void CreateRule_missingTestingStandard_throwsValidation()
    {
        // R6-2 镜像 nextjs route.ts:49-57：DB NN+PK+FK 三重约束，缺 standard 无法落库
        // ——400 指名（fail-fast 禁兜底；收口前 = null 直落 EF → 500 实锤）
        var service = new CalculationMethodService(new InMemoryMethodStore());

        var ex = Assert.Throws<ValidationException>(() => service.Create(
            new CreateCalculationMethodRequest
            {
                InspectionObjectCode = "OBJ-A",
                InspectionParameterCode = "P-NEW",
            }));

        Assert.Contains("testingStandardCode", ex.Message);
        Assert.Contains("必填", ex.Message);
    }

    [Fact]
    [Trait("Fn", "M06.F05.I03")]
    public void CreateRule_dupThreeKeys_throwsValidation()
    {
        // 镜像 nextjs route.ts:67-75：dup 3 键预查 → 400「已存在」（收口前 = 静默覆盖）
        var service = new CalculationMethodService(new InMemoryMethodStore());
        var body = new CreateCalculationMethodRequest
        {
            InspectionObjectCode = "OBJ-A",
            InspectionParameterCode = "P-1",
            TestingStandardCode = "STD-1",
        };
        service.Create(body);

        var ex = Assert.Throws<ValidationException>(() => service.Create(
            new CreateCalculationMethodRequest
            {
                InspectionObjectCode = "OBJ-A",
                InspectionParameterCode = "P-1",
                TestingStandardCode = "STD-1",
            }));

        Assert.Contains("已存在", ex.Message);
    }

    [Fact]
    [Trait("Fn", "M06.F05.I02")]
    public void GetRule_twoKeysMultiStandard_returnsStandardAscFirst()
    {
        // R6-1 镜像 nextjs getCalcMethodDb：2 键路径 = standard 升序首个
        var store = new InMemoryMethodStore();
        store.Save(new CalculationMethod
        {
            InspectionObjectCode = "OBJ-A",
            InspectionParameterCode = "P-1",
            TestingStandardCode = "STD-2",
            AlgorithmType = CalculationAlgorithmType.Manual,
            CreatedAt = "t",
            UpdatedAt = "t",
        });
        store.Save(new CalculationMethod
        {
            InspectionObjectCode = "OBJ-A",
            InspectionParameterCode = "P-1",
            TestingStandardCode = "STD-1",
            AlgorithmType = CalculationAlgorithmType.Formula,
            CreatedAt = "t",
            UpdatedAt = "t",
        });

        var r = new CalculationMethodService(store).Get("OBJ-A", "P-1");

        Assert.Equal("STD-1", r.TestingStandardCode);
    }

    [Fact]
    [Trait("Fn", "M06.F05.I04")]
    public void UpdateRule_patchKeepsUnset()
    {
        var store = new InMemoryMethodStore();
        store.Save(Rule("OBJ-A", "P-1"));
        var service = new CalculationMethodService(store);

        var r = service.Update("OBJ-A", "P-1", new UpdateCalculationMethodRequest { Formula = "f = m*a" });

        Assert.Equal("f = m*a", r.Formula);
        Assert.Equal(CalculationAlgorithmType.Formula, r.AlgorithmType);
    }

    [Fact]
    [Trait("Fn", "M06.F05.I04")]
    public void UpdateRule_explicitZeroSortOrderLands()
    {
        var store = new InMemoryMethodStore();
        store.Save(Rule("OBJ-A", "P-1", sortOrder: 5));
        var service = new CalculationMethodService(store);

        var r = service.Update("OBJ-A", "P-1", new UpdateCalculationMethodRequest { SortOrder = 0 });

        Assert.Equal(0, r.SortOrder); // 显式 0 生效（对齐 springboot 纯 null PATCH 语义）
    }

    [Fact]
    [Trait("Fn", "M06.F05.I04")]
    public void UpdateRule_missing404()
    {
        var service = new CalculationMethodService(new InMemoryMethodStore());
        Assert.Throws<KeyNotFoundException>(
            () => service.Update("GHOST", "P", new UpdateCalculationMethodRequest()));
    }

    [Fact]
    [Trait("Fn", "M06.F05.I05")]
    public void DeleteRule_compositeKey()
    {
        var store = new InMemoryMethodStore();
        store.Save(Rule("OBJ-A", "P-1"));
        store.Save(Rule("OBJ-A", "P-2"));
        var service = new CalculationMethodService(store);

        service.Delete("OBJ-A", "P-1");

        Assert.Single(service.List(null, null));
        Assert.Throws<KeyNotFoundException>(() => service.Delete("OBJ-A", "P-1"));
    }

    // === M06.F06 技术要求 ===

    private static TechnicalRequirement Req(string obj = "OBJ", string param = "PARAM", string std = "STD",
        RequirementVerificationStatus status = RequirementVerificationStatus.Verified) => new()
        {
            InspectionObjectCode = obj,
            InspectionParameterCode = param,
            JudgmentStandardCode = std,
            Conditions = "", // 0016：conditions 升 9 列 PK 第 4 键，'' 哨兵
            Brand = "", // V020 变体族 '' 哨兵（镜像 DB 行）
            Model = "",
            Grade = "",
            Spec = "",
            Sieve = "",
            VerificationStatus = status,
            ValueType = RequirementValueType.Numeric,
            CreatedAt = "t",
            UpdatedAt = "t",
        };

    [Fact]
    [Trait("Fn", "M06.F06.I01")]
    public void ListRequirements_quadFilter_withStatus()
    {
        var store = new InMemoryRequirementStore();
        store.Save(Req("OBJ-1", "IP-1", "STD-1"));
        store.Save(Req("OBJ-1", "IP-2", "STD-1"));
        store.Save(Req("OBJ-2", "IP-1", "STD-1", status: RequirementVerificationStatus.Draft));
        var service = new TechnicalRequirementService(store);

        Assert.Equal(2, service.List("OBJ-1", null, null, null).Count);
        Assert.Single(service.List("OBJ-1", "IP-2", null, null));
        Assert.Single(service.List(null, null, null, RequirementVerificationStatus.Draft));
    }

    [Fact]
    [Trait("Fn", "M06.F06.I02")]
    public void GetRequirement_tripleKey_missing404()
    {
        var service = new TechnicalRequirementService(new InMemoryRequirementStore());
        Assert.Throws<KeyNotFoundException>(() => service.Get("OBJ", "PARAM", "GHOST"));
    }

    [Fact]
    [Trait("Fn", "M06.F06.I03")]
    public void CreateRequirement_defaultsNumericGeManualDraft()
    {
        var service = new TechnicalRequirementService(new InMemoryRequirementStore());

        var t = service.Create(new CreateTechnicalRequirementRequest
        {
            InspectionObjectCode = "OBJ",
            InspectionParameterCode = "PARAM",
            JudgmentStandardCode = "STD",
        });

        Assert.Equal(RequirementValueType.Numeric, t.ValueType);
        Assert.Equal(RequirementComparison.Ge, t.Comparison);
        Assert.Equal(RequirementJudgmentMode.Manual, t.JudgmentMode);
        Assert.Equal(RequirementVerificationStatus.Draft, t.VerificationStatus);
    }

    [Fact]
    [Trait("Fn", "M06.F06.I03")]
    public void CreateRequirement_threeKeyBody_variantsNormalizeToEmptyString()
    {
        // 账 11 收链（V020 PK 扩维镜像）：DB 变体列 brand/model/spec/grade/sieve 已
        // NOT NULL DEFAULT ''（shared 0010_red_surge，四字典 FK 已撤）——create 写
        // NULL 即 23502 → 500（旧注释「SET NULL FK 缺省须存 NULL」已随 V020 失效）。
        var service = new TechnicalRequirementService(new InMemoryRequirementStore());

        var t = service.Create(new CreateTechnicalRequirementRequest
        {
            InspectionObjectCode = "OBJ",
            InspectionParameterCode = "PARAM",
            JudgmentStandardCode = "STD",
        });

        Assert.Equal("", t.Brand);
        Assert.Equal("", t.Model);
        Assert.Equal("", t.Spec);
        Assert.Equal("", t.Grade);
        Assert.Equal("", t.Sieve);
    }

    [Fact]
    [Trait("Fn", "M06.F06.I03")]
    public void CreateRequirement_withVariants_keepsProvidedValues()
    {
        var service = new TechnicalRequirementService(new InMemoryRequirementStore());

        var t = service.Create(new CreateTechnicalRequirementRequest
        {
            InspectionObjectCode = "OBJ",
            InspectionParameterCode = "PARAM",
            JudgmentStandardCode = "STD",
            Brand = "HRB400",
            Sieve = "4.75-9.5",
        });

        Assert.Equal("HRB400", t.Brand);
        Assert.Equal("4.75-9.5", t.Sieve);
        Assert.Equal("", t.Model); // 未传归一 ''，不写 NULL
    }

    [Fact]
    [Trait("Fn", "M06.F06.I04")]
    public void UpdateRequirement_patchKeepsUnset()
    {
        var store = new InMemoryRequirementStore();
        store.Save(Req(status: RequirementVerificationStatus.Verified));
        var service = new TechnicalRequirementService(store);

        var t = service.Update("OBJ", "PARAM", "STD",
            new UpdateTechnicalRequirementRequest { MinValue = 30, Unit = "MPa" });

        Assert.Equal(30, t.MinValue);
        Assert.Equal("MPa", t.Unit);
        Assert.Equal(RequirementVerificationStatus.Verified, t.VerificationStatus); // 未传保留
    }

    [Fact]
    [Trait("Fn", "M06.F06.I04")]
    public void UpdateRequirement_pkMembersNotPatchable()
    {
        // V020+0016：conditions + 五变体 brand/model/spec/grade/sieve 均 9 列 PK 成员——
        // PK 列不可经 update 改写（镜像 rails apply_update 摘列同一裁定；update 面只剩
        // 数值/判定/状态/溯源等非 PK 列）
        var store = new InMemoryRequirementStore();
        store.Save(Req());
        var service = new TechnicalRequirementService(store);

        var t = service.Update("OBJ", "PARAM", "STD", new UpdateTechnicalRequirementRequest
        {
            Conditions = "标准养护 28d",
            Brand = "HRB400",
            Model = "M-1",
            Grade = "G-1",
            Spec = "S-1",
            Sieve = "4.75-9.5",
            MinValue = 30,
        });

        Assert.Equal(30, t.MinValue); // 非 PK 列照常 patch
        Assert.Equal("", t.Conditions); // PK 成员不可改，保持 '' 哨兵
        Assert.Equal("", t.Brand);
        Assert.Equal("", t.Model);
        Assert.Equal("", t.Grade);
        Assert.Equal("", t.Spec);
        Assert.Equal("", t.Sieve);
    }

    [Fact]
    [Trait("Fn", "M06.F06.I05")]
    public void DeleteRequirement_tripleKey()
    {
        var store = new InMemoryRequirementStore();
        store.Save(Req());
        var service = new TechnicalRequirementService(store);

        service.Delete("OBJ", "PARAM", "STD");

        Assert.Empty(service.List(null, null, null, null));
        Assert.Throws<KeyNotFoundException>(() => service.Delete("OBJ", "PARAM", "STD"));
    }
}
