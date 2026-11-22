# CHANGELOG — lab-management-system-aspnetcore

格式参照 [Keep a Changelog](https://keepachangelog.com/zh-CN/1.1.0/)。


## [Unreleased]

- fix(calc-techreq): live 四方比对 4 实现语义分叉收口（2026-11-22 CT live 实锤，nextjs
  形状为真源）。① POST /api/calculation-methods 缺 testingStandardCode：EF PK null
  → 500 → 改 fail-fast 400 `{"code":"VALIDATION_ERROR","message":"testingStandardCode
  必填（库列非空且为主键成员）"}`（禁兜底塞默认值）；加 dup 3 键预查 → 400「已存在
  （object+parameter+standard）」（镜像 nextjs route.ts:49-75）；② calc 复合键
  GET/PUT/DELETE 全线 400：EfMethodStore 仍以 2 键调 EF Find（PK 已 3 键 V018）
  → ArgumentException → handler 映 400——改查询式（2 键路径=standard 升序首个，
  R6-1；Delete=删 obj+param 全部 standard 行，nextjs 同语义；Upsert 谓词补
  standard 维防跨标准行互吞）；③ tr 三键 GET/PUT 400：EfRequirementStore Find
  传 4 值（PK 8 键 V020）→ 补满 8 实参（'' 哨兵行精确寻址）；④ 错误 envelope：
  Program.cs 异常映射 KeyNotFound→404 `{code:"NOT_FOUND",message}`（nextjs
  api-helpers notFound 同形）、新增 ValidationException→400
  `{code:"VALIDATION_ERROR",message}`（其余族 {error} 形状不变）。测试：新增
  ErrorEnvelopeTest（WebApplicationFactory 真管线锁 envelope 形状，RealDb）+
  EfMethodRequirementStorePgTest（EF store 真库语义，RealDb）+ 3 fnTest（缺
  standard/dup 3 键/2 键 multi-standard）；TestDb NpgsqlDataSource 进程级缓存
  （每 context 新建 → EF 第 21 个 context 起 ManyServiceProvidersCreatedWarning
  炸真库测试实锤）；InMemoryMethodStore 镜像 3 键语义。red-first 双轮取证
  （9 红→绿 / 5 红→绿），gate L0-L5 exit 0（225/225）。同步清单：无（本仓实现
  层私有分叉，契约面零改动）。
- chore(gen-shared): gen-shared marker 刷新批（shared 413cb67，141 commit 契约累积漂移
  收口，消费侧 mirror 同步按家族治理免批）。生成面 regen（Models/Controllers Generated +
  新增 report-name-interfaces 面 + `RetestMode`；ExtFieldDef 三件/ParamInterfaceLink.Config
  随契约退役）。EF 映射层漂移修复（LabDbContext）：四码表 `Ignore("TenantId")`（2026-11-09
  人裁字典表全局化，DTO TenantId 契约面挂账）；`InspectionObject.InspectionSpecialtyCode`
  Ignore（专项关系真源=junction 表 inspection_specialty_objects）；calc PK 补三键
  （obj/param/standard，V018 镜像）；created_at/updated_at 全库 26 列 timestamptz 显式映射
  （缺省 CLR string 推 text → INSERT 42804）；`retest_mode` WireNullable + HasDefaultValueSql
  （DB default 'none' 承接，schema 语义直通）。实现层漂移修复：EfCatalogStore 四码表 16 处
  摘 TenantId 谓词（tenantId 形参保留=契约面挂账）；EfDictionaryStore specialty 过滤改
  junction EXISTS 子查询；DictionaryService Create/Update Object 摘 specialty 装配 +
  SpecialtyExists 前置校验。测试面：删 FilterModels_isolatedByTenant /
  ListModels_tenantIsolation（字典全局化后行为已退役）；InMemory 双 Store 镜像同步。
  gate L0-L5 exit 0（212/212）。同步清单：vue/react/springboot 同批同节奏提交
  （marker 全家族统一 413cb67）。
  挂账（禁顺手做）：DTO TenantId/InspectionSpecialtyCode 契约面摘除（shared 契约人批另批）；
  SampleReceiptService Create/Update 是否显式装配 RetestMode 待人示下。
- refactor(tech-req): 技术要求全链摘除租户面（2026-11-18 账 11 收链追补，照 nextjs 624c26d
  R6-3 同形——2026-11-09 人裁 tech_req 归全局共享，DB 无 tenant_id 列）。Controller 摘
  ITenantContext（JWT 认证保留）；Service 五方法摘 tenantId；IRequirementStore 接口三键化；
  EfRequirementStore 摘 TenantId WHERE/Find 复核/Delete 复核；LabDbContext
  `e.Ignore(x => x.TenantId)`（Generated DTO 不手改，序列化面随生成物——契约 required
  vs DB 无列矛盾挂账人裁）。测试同步：MethodAndRequirementServiceTest 摘 Tenant 断言改
  Null、InMemoryRequirementStore 三键字典、EfQueryTranslatabilityTest 摘 tenant 实参。
  全量 212/220 绿；8 红=预存漂移族（LabDbContextSchemaTest + EfStorePgTest×7，stash 对照
  HEAD 同集实证）。
- fix(tech-req): tech_req PK 扩维收链（账 11，V020 shared 0010_red_surge 镜像）——DB 变体列
  brand/model/spec/grade/sieve 已 NOT NULL DEFAULT ''（'' 哨兵=不限维度）进 8 列 PK、旧 SET NULL
  字典 FK 已撤，本仓 create 仍写显式 NULL → 23502 → 500。四处镜像：① `MethodAndRequirementService.Create`
  五变体 `?? ""` 归一（旧「SET NULL FK 缺省须存 NULL」注释失效）；② `LabDbContext` HasKey 3→8 列
  （tenant_id 仍不进 PK，V012 走 WHERE）；③ `EfRequirementStore` Find/Delete 三键=精确命中变体族 ''
  行（spring 同裁定：现库变体行全 ''，行级即族级；变体行族级语义无消费方不顺手做）、Upsert dup 预查
  谓词 3→8 键、OrderBy 追加变体族稳定序（nextjs 624c26d 同形）；④ 新增 2 fnTest
  （M06.F06.I03：三键 body 五变体归一 '' / 显式变体保留未传归 ''）。剩余 8 失败（LabDbContextSchemaTest +
  EfStorePgTest ×7）为本批前红基线预存族（测试库迁移态 × entity 面漂移），挂账不顺手修。
- chore(rename): 系统显示名统一（suite 全家族批）——「实验室管理系统」→「建筑工程实验室管理系统」；「身份平台」名称位（标题/品牌/包描述/UI 标签）→「SaaS 多租户多应用身份平台」，行文短称保留。同批兄弟仓同节奏提交。

## [0.2.25] — 2026-09-04

- fix(ef): B7 EF 镜像 prod 首请求 500 — `CatalogEntity` helper 漏
  `Ignore("AdditionalProperties")`，4 个码表实体（brands/models/specs/grades）
  的 JsonExtensionData 字典被照映射，模型验证在首个 `Set<T>()` 才炸
  （组合根盲区变体：测试走 memory 分支全绿）。
- 新增 `tests/Harness/LabDbContextModelTest.cs`：强制初始化全 EF 模型，
  把「首请求才爆」提前到「测试就爆」；逐实体断言 AdditionalProperties 已 Ignore。

## [0.2.26] — 2026-09-04

- fix(ef): `Kw` 普通 C# 方法在 Where lambda 里不可翻译 —— B7 EF 镜像下
  全部 Filter 端点（contracts/receipts/samples/码表/字典，共 13 处 × 3 store）
  prod 首请求 500。改 `WhereKw` 表达式组合扩展（`EF.Functions.ILike` → PG ILIKE，
  语义 = ToLower().Contains）。
- 测试体系改造（v0.2.25/26 两起事故的共同根因是「测试走 memory 分支」）：
  - 新增 `EfQueryTranslatabilityTest`：store 拆 internal `Build*Query`（18 个查询）
    逐个 `ToQueryString`，翻译失败测试即红。无需连库，CI 可跑。
  - 新增 `EfStorePgTest`（lab_test 真库硬依赖，连不上即败不 skip）：
    ILIKE 匹配 / tenant 隔离 / 排序 / upsert 语义走真 SQL 验证；
    首跑即抓出 memory 分支测不出的 FK（models→objects）。
  - 新增 `TestDb` 基建：连接串 `LAB_TEST_DATABASE_URL` 可覆盖。

## [0.2.6] — 2026-08-27

- fix(menus): saas /me/menus 响应形状适配 — `Record<EffectiveMenuNode[]>`
  → 反序列化为 `Dictionary<string, List<SaasMenuNode>>`，按 appCode 查表。
  复现 prod bug：原实现反序列化 `SaasMenuNode[]` 对 map 抛 JsonException →
  CacheMenus catch 不写快照 → lab 前端 `/menus` miss 503。修后 lab-aspnetcore
  prod 拉 saas /me/menus 拿到的菜单树能正确进 MenuSnapshotCache。
- 新增 `tests/Auth/Sso/SaasMeClientTest.cs`：3 用例 TDD 红→绿
  （map 形状按 appCode 返 list / 未知 appCode 返空 / query 串含 appCode）

## [0.2.5] — 2026-08-27

- fix(cors): deploy 漂移老 key — 切 flat `LAB_CORS_ALLOWED_ORIGINS`
  （同 7d47f48；prod 跨源 SSO 全挂 CORS 头缺失）

## [0.2.4] — 2026-08-27

- `M01.F04.I01` 动态菜单 demo 兜底删除（与 springboot/nextjs 同步）：
  `Menus()` miss 抛 `MenusUnavailableException` → 503 `MENUS_UNAVAILABLE`；
  `Login()` 成功后用 saas 服务账号（`LAB_SAAS_SERVICE_USER/PASSWORD`）登
  `saas /api/v1/auth/login` 换 token 拉 `/me/menus` 快照。
  新增 `MenuSnapshotCache` / `MenusUnavailableException`；
  删除 `FALLBACK_MENUS` 常量；`ISaasAuthClient.ServiceLoginAsync` 客户端补全。

## [0.2.2?] — 2026-08-27

- 初始化台账：ASP.NET Core 8 后端。历史变更见 git log 与 `.state/session.json`。
