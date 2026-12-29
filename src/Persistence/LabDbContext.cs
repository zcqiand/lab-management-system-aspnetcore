namespace Lab.AspNetCore.Persistence;

using System.Globalization;
using System.Reflection;
using System.Runtime.Serialization;
using Lab.AspNetCore.Controllers.Generated;
using Lab.AspNetCore.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

/// <summary>
/// EF Core 映射共享 PG 库——DB-First（ADR-0025/ADR-0033）：schema 真源 =
/// shared src/db/schema.ts（db:migrate 物化到 lab_dev/lab_test），本仓只读不写、
/// 禁 EF Migrations；漂移防线 = tests/Harness/LabDbContextSchemaTest.cs（模型 ↔ 库逐列对照）
/// + scripts/sync-db.sh（ADR-0026 marker）。
///
/// 实体直接复用 NSwag 生成的 DTO 类（stores/services 的既有类型，换装零转换层）：
/// - 列名走 UseSnakeCaseNamingConvention（PascalCase -&gt; snake_case，与 SSOT DDL 全量一致；
///   表名用 ToTable 显式给）
/// - 枚举列全是 text，值 = 契约小写串（[EnumMember]），走 Wire 转换器 --
///   与线上 JSON 同一套值（net8 EF 默认 HasConversion&lt;string&gt; 用成员名，会分叉）
/// - jsonb 列：List&lt;string&gt; / List&lt;POCO&gt; / IDictionary（object 值需数据源
///   EnableDynamicJson，见 Program.cs）
/// - issuedAt 是 timestamptz 而 DTO 是 string：ISO 转换器（服务层从不写入，仅留位）
/// - AdditionalProperties（JsonExtensionData）逐实体 Ignore
/// </summary>
public class LabDbContext(DbContextOptions<LabDbContext> options) : DbContext(options)
{
    // B3 流程域
    public DbSet<Contract> Contracts => Set<Contract>();
    public DbSet<SampleReceipt> SampleReceipts => Set<SampleReceipt>();
    public DbSet<Sample> Samples => Set<Sample>();
    public DbSet<TestRecord> TestRecords => Set<TestRecord>();

    // REQ-2026-044 批②（ADR-0061）：M06/M04 面摘除——B2/B5/B6 全部实体与映射
    // 随 route 面退役（表本体仍归 rules 域，本仓不再读写）；唯 summary 材料映射
    // 保留 report-names 窄读行（IReportNameLookup/EfReportNameLookup）。
    public DbSet<ReportNameRow> ReportNameRows => Set<ReportNameRow>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);

        // === B3 流程域（tenant_id 列收口，PK=id；合同删除 RESTRICT / 接样删除 CASCADE 由 DB 承担） ===
        b.Entity<Contract>(e =>
        {
            e.ToTable("contracts");
            e.HasKey(x => x.Id);
            // refdata-i18n 孪生列（shared migration 0002）：*I18n 全 jsonb——与 Ext 同款
            // 点状映射；列真源=库 *_i18n（schema test 规则 1 把守）
            e.Property(x => x.ClientUnitI18n).HasColumnType("jsonb");
            e.Property(x => x.ProjectNameI18n).HasColumnType("jsonb");
            e.Property(x => x.ProjectLocationI18n).HasColumnType("jsonb");
            e.Property(x => x.ConstructionUnitI18n).HasColumnType("jsonb");
            e.Property(x => x.BuildingUnitI18n).HasColumnType("jsonb");
            e.Property(x => x.SupervisorUnitI18n).HasColumnType("jsonb");
            e.Property(x => x.InspectionPersonI18n).HasColumnType("jsonb");
            e.Property(x => x.WitnessUnitI18n).HasColumnType("jsonb");
            e.Property(x => x.WitnessI18n).HasColumnType("jsonb");
            e.Property(x => x.ContactPersonI18n).HasColumnType("jsonb");
            e.Property(x => x.Status).HasConversion(Wire<ContractStatus>());
            e.Ignore(x => x.AdditionalProperties);
        });
        b.Entity<SampleReceipt>(e =>
        {
            e.ToTable("sample_receipts");
            e.HasKey(x => x.Id);
            e.Property(x => x.JudgmentBasis).HasColumnType("jsonb");
            e.Property(x => x.TestingBasis).HasColumnType("jsonb");
            e.Property(x => x.TestParameters).HasColumnType("jsonb");
            e.Property(x => x.FlowHistory).HasColumnType("jsonb");
            e.Property(x => x.FlowStatus).HasConversion(Wire<FlowStatus>());
            // 5.52：result 列可空（schema.ts 无 notNull，receiving 行合法 NULL），
            // 生成属性 ReceiptResult? → 用可空 wire 转换器，NULL 直通不兜底
            e.Property(x => x.Result).HasConversion(WireNullable<ReceiptResult>());
            // retest_mode：schema.ts text NOT NULL default 'none'（ck: none/double/original）——
            // 契约 DTO 是 RetestMode?（create/update 可缺省）。WireNullable 走契约小写 wire 值；
            // HasDefaultValueSql 让缺省（CLR null）INSERT 不带该列 → DB default 'none' 接管，
            // 不是 C# 兜底（schema 语义直通）。
            e.Property(x => x.RetestMode).HasConversion(WireNullable<RetestMode>())
                .HasDefaultValueSql("'none'");
            e.Property(x => x.IssuedAt).HasColumnType("timestamptz").HasConversion(IsoDateTime);
            // refdata-i18n 孪生列（同上）
            e.Property(x => x.ProjectNameI18n).HasColumnType("jsonb");
            e.Property(x => x.ClientUnitI18n).HasColumnType("jsonb");
            e.Property(x => x.BuildingUnitI18n).HasColumnType("jsonb");
            e.Property(x => x.SupervisorUnitI18n).HasColumnType("jsonb");
            e.Property(x => x.ConstructionUnitI18n).HasColumnType("jsonb");
            e.Property(x => x.WitnessUnitI18n).HasColumnType("jsonb");
            e.Property(x => x.SamplingLocationI18n).HasColumnType("jsonb");
            e.Property(x => x.WitnessI18n).HasColumnType("jsonb");
            e.Property(x => x.InspectorI18n).HasColumnType("jsonb");
            e.Property(x => x.ReceivedByI18n).HasColumnType("jsonb");
            e.Property(x => x.SampleSourceI18n).HasColumnType("jsonb");
            e.Property(x => x.TestCategoryI18n).HasColumnType("jsonb");
            e.Property(x => x.TestEnvironmentI18n).HasColumnType("jsonb");
            e.Property(x => x.MainEquipmentI18n).HasColumnType("jsonb");
            e.Property(x => x.TestOperatorI18n).HasColumnType("jsonb");
            e.Property(x => x.RemarkI18n).HasColumnType("jsonb");
            e.Property(x => x.LastSubmittedByI18n).HasColumnType("jsonb");
            e.Property(x => x.AssigneeNameI18n).HasColumnType("jsonb");
            e.Property(x => x.ConclusionI18n).HasColumnType("jsonb");
            e.Ignore(x => x.AdditionalProperties);
        });
        b.Entity<Sample>(e =>
        {
            e.ToTable("samples");
            e.HasKey(x => x.Id);
            e.Property(x => x.Ext).HasColumnType("jsonb");
            // refdata-i18n 孪生列（同上）
            e.Property(x => x.SampleNameI18n).HasColumnType("jsonb");
            e.Property(x => x.SpecificationI18n).HasColumnType("jsonb");
            e.Property(x => x.ManufacturerI18n).HasColumnType("jsonb");
            e.Property(x => x.StructuralPartI18n).HasColumnType("jsonb");
            e.Property(x => x.RepresentQuantityI18n).HasColumnType("jsonb");
            e.Property(x => x.SampleQuantityI18n).HasColumnType("jsonb");
            e.Property(x => x.SupplyUnitI18n).HasColumnType("jsonb");
            e.Ignore(x => x.AdditionalProperties);
        });
        b.Entity<TestRecord>(e =>
        {
            e.ToTable("test_records");
            e.HasKey(x => x.Id);
            e.Property(x => x.Ext).HasColumnType("jsonb");
            e.Property(x => x.RequirementI18n).HasColumnType("jsonb");
            e.Ignore(x => x.AdditionalProperties);
        });

        // === REQ-2026-044 批②：summary 窄读行（inspection_report_names 唯一残读面） ===
        b.Entity<ReportNameRow>(e =>
        {
            e.ToTable("inspection_report_names");
            e.HasKey(x => x.Code);
        });

        // === created_at/updated_at 全局 timestamptz 映射 ===
        // schema.ts 全部 26 个 createdAt/updatedAt 均为 timestamptz（mode:"string"
        // ——DTO 保持 string），缺显式映射时 Npgsql 按 CLR string 推 text → INSERT 42804
        // （"column created_at is of type timestamp with time zone but expression is
        // of type text"）。转换器与 issuedAt 同款 ISO 往返。
        foreach (var entityType in b.Model.GetEntityTypes())
        {
            foreach (var propName in new[] { "CreatedAt", "UpdatedAt" })
            {
                var p = entityType.FindProperty(propName);
                if (p is not null && p.ClrType == typeof(string))
                {
                    p.SetColumnType("timestamptz");
                    p.SetValueConverter(IsoDateTime);
                }
            }
        }

        // === 全局读容忍（REQ-2026-001 live 实证收口）===
        // NSwag 生成 DTO 无 NRT ? 注解 + <Nullable>enable</Nullable> → EF 把全部引用属性
        // 推断为 required，任何可空列遇 NULL 行即 InvalidCastException 500
        // （config / report_name_code / description / source_hash / ext_fields 相继实证，
        // 后者证明仅放宽 string 不够——jsonb 的 List<POCO> 同病）。
        // 统一放宽全部引用类型属性为可空：写入侧 NOT NULL 仍由 PG 约束把守
        // （ADR-0025 DB-First，库是 SSOT），EF 侧不重复校验、读取侧不再炸。
        // 逐列 IsRequired(false) 是此策略实施前的点状补丁，已被本段覆盖。
        foreach (var entityType in b.Model.GetEntityTypes())
        {
            foreach (var property in entityType.GetProperties())
            {
                if (!property.ClrType.IsValueType && !property.IsKey())
                {
                    property.IsNullable = true;
                }
            }
        }
    }

    // === 枚举 wire 转换器：值 = [EnumMember]（契约小写串），与 EnumMemberEnumConverter 同源 ===

    // 并发安全：xUnit 默认跨类并行，多个 context 会同时建模型并经 Wire<T>() 写此缓存
    // （无锁 Dictionary 在并行模型构建下间歇性炸 get_Model——2026-09-13 门禁两次红根因）。
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<Type, object> WireCache = new();

    private static ValueConverter<T, string> Wire<T>()
        where T : struct, Enum
    {
        if (WireCache.TryGetValue(typeof(T), out var cached))
        {
            return (ValueConverter<T, string>)cached;
        }

        var toWire = ToWireMap<T>();
        var fromWire = TolerantFromWire<T>();
        var converter = new ValueConverter<T, string>(
            v => toWire(v),
            s => fromWire(s));
        return (ValueConverter<T, string>)WireCache.GetOrAdd(typeof(T), converter);
    }

    // 5.52：可选枚举属性（NSwag generateOptionalPropertiesAsNullable 翻成 T?）专用。
    // 语义 = DB NULL ↔ CLR null 直通（receiving 行 result 合法 NULL，禁止兜底成枚举字面量）；
    // EF 本就不把 null 传进转换器，这里显式处理是为表达式自身闭合 + 单测可断言 null 直通。
    // 与 Wire<T> 分缓存：WireCache 按 typeof(T) 键，同一 T 两款转换器互不覆盖。
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<Type, object> WireNullableCache = new();

    private static ValueConverter<T?, string> WireNullable<T>()
        where T : struct, Enum
    {
        if (WireNullableCache.TryGetValue(typeof(T), out var cached))
        {
            return (ValueConverter<T?, string>)cached;
        }

        var toWire = ToWireMap<T>();
        var fromWire = TolerantFromWire<T>();
        // toProvider 的 null 分支：EF 不把 null 传进转换器，此分支纯为表达式闭合；
        // null! 只压 CS8603 注解警告，运行时语义仍是「null 不经此路」
        var converter = new ValueConverter<T?, string>(
            v => v.HasValue ? toWire(v.Value) : null!,
            s => s == null ? null : (T?)fromWire(s));
        return (ValueConverter<T?, string>)WireNullableCache.GetOrAdd(typeof(T), converter);
    }

    private static Func<T, string> ToWireMap<T>()
        where T : struct, Enum
    {
        var map = new Dictionary<T, string>();
        foreach (var field in typeof(T).GetFields(BindingFlags.Public | BindingFlags.Static))
        {
            map[(T)field.GetValue(null)!] =
                field.GetCustomAttribute<EnumMemberAttribute>()?.Value ?? field.Name;
        }

        return v => map.TryGetValue(v, out var wire)
            ? wire
            : throw new InvalidOperationException($"{typeof(T).Name}.{v} has no [EnumMember] mapping");
    }

    /// <summary>读容忍：wire 值优先，兜底 C# 成员名（存量数据/手写 SQL 可能写成员名）。</summary>
    private static Func<string, T> TolerantFromWire<T>()
        where T : struct, Enum
    {
        var byWire = new Dictionary<string, T>(StringComparer.Ordinal);
        var byName = new Dictionary<string, T>(StringComparer.OrdinalIgnoreCase);
        foreach (var field in typeof(T).GetFields(BindingFlags.Public | BindingFlags.Static))
        {
            var value = (T)field.GetValue(null)!;
            var wire = field.GetCustomAttribute<EnumMemberAttribute>()?.Value ?? field.Name;
            byWire[wire] = value;
            byName[field.Name] = value;
        }

        return s => byWire.TryGetValue(s, out var v)
            ? v
            : byName.TryGetValue(s, out var byFallback)
                ? byFallback
                : throw new InvalidOperationException($"unknown {typeof(T).Name} value '{s}'");
    }

    // === issuedAt：DTO string &lt;-&gt; timestamptz（服务层从不写入非空值，仅双向兼容） ===

    private static readonly ValueConverter<string, DateTime> IsoDateTime = new(
        v => DateTime.Parse(v, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind),
        v => v.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture));
}
