# CHANGELOG — lab-management-system-aspnetcore

格式参照 [Keep a Changelog](https://keepachangelog.com/zh-CN/1.1.0/)。


## [Unreleased]

- **shared 5.147 分页 @doc 校准镜像（2027-01-01，shared 0888649）**：gen-shared regen
  生成物（op/model 描述注释面漂移，纯描述零线格式）；shared 侧通用 `Page<T>` 中性化 +
  切片域 8 op 语义落定见 shared CHANGELOG 正典条。


- fix(menus): **菜单五语映射补全——ja/tw/de/es 空菜单修复（2026-12-31，alice-ja/alice-tw prod 空菜单用户实付，正典=lab-nextjs 同批）**——saas 侧 2026-12-28 起 per-locale client 六语齐全（lab-management-tw/en/ja/de/es，oauth_client seeds-i18n），B 案镜像波（12-29）只接了 en 腿 → ja/tw/de/es 语言租户用户菜单全空（zh=base、en=-en 两腿幸存）。三处修复：①`MenuSnapshotCache.AppCodeForLocale` 五语映射（en/ja/de/es 族前缀匹配 → 对应孪生键；**zh 族拆分 zh-TW → -tw，zh/zh-CN → base**；入参吃全标签）；②`AuthController.MenusAppCodeFrom` AL 首段**全标签透传**（原 `Split('-')[0]` 截首主子标签把 zh-TW 戳成 zh，tw 键永远选不中）；③`AuthService.CacheMenus` 六键落缓存（base + `PerLocaleAppCodes` 五孪生，缺键如实空树）。TDD：MenuSnapshotCacheTest 四新 Theory + AuthControllerMenusLocaleTest 五语头断言 + AuthServiceTest `CacheMenus_fillsSixAppCodeKeys_jaTreeReadable_twinKeysStayEmpty`（JaOnlyMenusMeClient stub），红证 gate L4 11 红 20:56 → 出红区 → 实现 → 32/32 → 全门 L0-L5 exit 0。**phase lock 注记**：出红后修正一次自写测试预期（键存在空树=如实空命中非 503），二次入红无真红可产，`--force` 逃生经 ADR-0044 通道待人批。兄弟仓同步清单：nextjs（正典先行）/springboot/kotlin/laravel/django 五仓同批镜像。

- fix(persistence): **\*I18n 孪生列 EF jsonb 映射——模型构建炸修复（2026-12-29，refdata-i18n ①数据孪生 Task 7 满档收敛实付）**——shared 契约 66 处 `*I18n` 孪生出参进 NSwag DTO 后，36 个 `IDictionary<string,string>` 属性无显式列型 → EF `could not be mapped` **模型构建即炸**（LabDbContextSchemaTest 等 4 组红；满档收敛 live 里 contracts GET /samples POST·PUT·DELETE /test-records 全 500）。修复=LabDbContext 四实体块 36 条点状 `HasColumnType("jsonb")`（与 Ext/JudgmentBasis 同款；string 值字典不需 EnableDynamicJson，object 值才需要）。**指纹在案：`OnModelCreating` 内 `b.Model.GetEntityTypes()` 后置循环 `SetColumnType` 不生效**（可变模型枚举看不到未显式加的 I18n 属性、校验器却能报它们——诊断在案），点状 fluent 显式映射是唯一生效形状。列真源=库 `*_i18n`（schema test 规则 1 把守）。TDD：红证 gate L4 三红+schema 红 2026-12-29T20:05 → phase --to green → 修复 → L4 145/145 全绿。兄弟仓同步清单：springboot/kotlin 等后端栈同批核查同族欠账（ ORM 遇 *I18n 无列型同炸）。
- chore(gen-shared): **参考数据五语孪生契约扩面 regen（2026-12-29，refdata-i18n ①数据孪生 Task 7）**——shared 契约 66 处 `*I18n?: Record<string,string>` 孪生出参（十域：dictionary/catalog/report-name/param-interface/calculation-method/technical-requirement/contract/sample/sample-receipt/test-record），gen-shared regen DTO 生成区 5 文件 +225（NSwag 含 I18n 孪生），drift self-check build 过，marker 刷至 shared 0776e35。兄弟仓同步清单：springboot（同批同形状）/kotlin/android/harmonyos/swift/flutter codegen 先行同批/react/vue/angular/react-native/nextjs 前端同批。

- feat(menus): **菜单 i18n B 案镜像波——快照双树 + AppCodeForLocale + Accept-Language 选键（2026-12-29，正典=lab-nextjs menu-snapshot.ts / menus route，springboot bf5cd6d 同批镜像）**——
  `MenuSnapshotCache` 快照改双树 `Dictionary<appCode, List<MenuNode>>`（base `lab-management` + en 孪生 `lab-management-en`），
  新增 `AppCodeForLocale`（en/en- 前缀大小写不敏感 → en 孪生键；null/空串/乱值 → base）与 `LabAppCode/LabAppCodeEn` 常量（自 AuthService 上收）；
  `ISaasMeClient` 新增 `ListMyMenusMapAsync`（一次无参全量拉 saas /me/menus 整张 Record，ListMyMenusAsync 改本地查表委托，
  出站不再带 ?appCode= 参数——canonical fetch 形状对齐 nextjs/springboot）；`AuthService.CacheMenus` 双键落缓存
  （saas map 缺键如实存空树），`Menus(claims, appCode)` 选键读（键缺失如实 503 不跨键 fallback——直塞缓存镜像正典测试钉死）；
  `AuthController.GetMenus` 读 Accept-Language 头（首主子标签：逗号切首段→分号截→trim→按 - 截主子标签）→
  `MenusAppCodeFrom` 静态 helper（internal，可测）。响应形状不变、契约零改动（CT 同步面=0），默认无头=zh 全兼容。
  门 L0-L5 exit 0（154 测试）。兄弟仓同步清单：rails / fastapi / laravel / django / kotlin / go 六后端同形状同批；
  lab-react / vue / angular 三前端 Accept-Language 透传随前端批。
- chore(gen-shared): marker 刷至 shared 16d9ee3（2026-12-28 CT SSOT §3 staleness 收账）——本批 shared i18n 种子 B 案推进的机械连带，gen 复跑生成物零 diff，仅补 marker 同步账。
- chore(gen-shared): marker 刷至 shared ec07ab2（2026-12-22 CT SSOT §3 staleness 收账批）——批④生成面早已在库（6b5b6a4 镜像已入库，上笔只落码未刷 marker），本次 gen 全链复跑（emit→drop filter→NSwag→patch→split→drift build 自检）确认生成物零 diff，仅补 marker 同步账。CT 门 §3 落后 8 commit 红随之销案。
- chore(env): **LAB_CORS_ALLOWED_ORIGINS dev 白名单补 `http://localhost:5212`（lab-angular dev origin）**——截图审核批① CORS 家族同步波：lab-nextjs 3fb29d2 前置件先行，本笔按 L0.5 家族 synced key 同值契约回放六后端仓（example+local）；production 侧 `https://lab-angular.xiangru.uk` 早已在列，本笔仅 dev 面。兄弟仓同步清单：fastapi/go/kotlin/rails/springboot 同批（nextjs 已先行）。
- ci(contract-baseline): 新增 contract-baseline job——本仓 vs lab-nextjs 基准一致性比对前置（REQ-2026-046 双闸之二，2026-12-15 人裁）——形状照 lab-laravel 正典（64e6822）机械换参：七服基座（saas IdP :5101 / lab-nextjs :5201 oracle / lab-rules :5214 真服 / 本仓 :5204），CT 全量 CONTRACT_TARGETS=nextjs,aspnetcore；deploy.needs 扩双闸 [test, contract-baseline]；本仓起服 DATABASE_URL 用 Npgsql keyword 形状（起服步显式覆盖，job 级 URI 串留给 nextjs/rules/migrate 链）。

- fix(deploy): **JWT_SIGNING_KEY 双源 reconcile——强制跟随 nextjs lab.env 真值（2026-12-17 prod rules 401 事故扩散面收口）**——本仓是 lab-vue prod 登录签发方（vue .env.production VITE_API_BASE_URL=https://lab-aspnetcore.xiangru.uk），签发密钥与家族真源（nextjs lab.env）是两个独立随机值，vue 持本仓 token 浏览器直连 rules（REQ-2026-044 批②）验签必 401；rules v0.1.6 已修为跟随 nextjs lab.env 但跟漏了本仓真签发方。修法 = rules v0.1.6 同款 reconcile 块（每次 deploy 读 nextjs lab.env 改写 aspnetcore.env JWT_SIGNING_KEY，缺失 fail-fast；改值后历史 token 失效，用户重登一次）。活体验证：修复后 aspnetcore 新签 token 直连 rules 200。兄弟仓同步：lab-springboot（react 签发方）同形状同批；其余后端仓签发密钥与家族真源的潜在分叉为后续批次候选（现无浏览器直连消费面）。
- chore(gen-shared): M06/M04 drop 过滤接入（REQ-2026-044 批④ ADR-0062 SSOT 回归 shared，2026-12-14）——shared 6b5b6a4 working tree 真源=工作区，本仓 gen 源改经家族单一 filter（shared scripts/codegen 批④ ADR-0062 SSOT 回归 shared 全量 spec）裁回批②摘面形状，gen 面零 diff 维持（nswag input 换 `_work/gen/openapi.yaml` 过滤产物）。gate L0-L5 全绿（126 测试）。兄弟仓同步：8 后端栈同形状同批，swift/android/harmonyos 不进过滤波。
- docs(tree): **树镜像 descope——M06 F01-F10 + M04 F06-F09 68 镜像行翻已废弃（REQ-2026-044 批② sibling 同步批，ADR-0061 人裁凭证，2026-12-14）**——确定性变换脚本产 candidate+patch 文摘（suite _work/descope-transform.py），模型只做转录式小步 Edit（每段提案→--approve→单次 Edit，禁整文件单发 Write），byte-equal 终验；本仓措辞：route 面摘除，前端直连 rules。
- feat(contract)!: **REQ-2026-044 批②（ADR-0061 人裁 2026-12-13）：M06/M04 接口面摘除——检测能力/基础数据全域收敛 rules 仓**——
  shared openapi 摘面（M06 F01-F10 + M04 F06-F09 route 全撤，omit-unreachable-types 剪掉
  InspectionSpecialty/Object/Parameter/Standard、CalculationMethod、TechnicalRequirement、
  ParamInterface、ReportName、Catalog 型号/规格/等级/牌号族与 junction links 生成模型）；
  本仓随摘面删除 25 件手写 M06/M04 层：
  Controllers/Generated 6 件（InspectionDictionary/CalculationMethods/TechnicalRequirements/
  ReportNames/ParamInterfaces/ReportNameInterfaces/Catalog/Calc）+
  Controllers/Implementation 3 件（Dictionary/MethodAndRequirement/Catalog）+
  Services 4 件（Dictionary/Junction/MethodAndRequirement/Catalog）+
  Persistence 3 件（EfDictionaryStore/EfMethodRequirementStore/EfCatalogStore）+
  tests 9 件（TestDoubles 3 + ServiceTest 4 + EfMethodRequirementStorePgTest + ErrorEnvelopeTest）。
  **B3 读路径收窄重接线**：SummaryService 材料映射的 report-name 码表窄读改
  `IReportNameLookup`（本仓局部接口）+ `ReportNameRow`（本地 EF 实体，映射
  inspection_report_names 唯一残读面）+ `EfReportNameLookup`；EfStoreOps 自
  EfCatalogStore.cs 拆出单挂（EfFlowStore upsert 语义仍依赖）；LabDbContext 收缩至
  5 实体（B3 四表 + ReportNameRow），schema 测试断言 24→5 同批改写。
  gen-shared 全链重跑：patch-generated.py RequirementComparison 修补转条件跳过
  （枚举随摘面从契约消失）；NSwag 编号 DTO 重排（Response5/16/23/24→Response/2/3/4、
  Body9→Body2）Implementation 同批重接线；门 L0-L5 exit 0。
  镜像废弃提案已 stage（68 行，`.state/tree-change.json`，废弃属人裁项待人工 --approve；
  本仓树无 M06.F09/F10，与 nextjs 81 行差异=镜像子集差异）。
  **兄弟仓同步清单**：springboot / rails / fastapi / kotlin / laravel / go / django 七仓同批
  （同摘面同删除形状）；CT expectAllGone 404 断言批随批③前收口。
- fix(test): harness 复灌源补 teardown——OBJ-PG-T 测试对象行跑后即清（残留源三度复发收口，queue 件 3）：EfStorePgTest / EfMethodRequirementStorePgTest 两 fixture Cleanup 补删自灌父行（OBJ-PG-T / OBJ-PG-T-CALC + 共享父行 SP-SMK-001 带守卫条件删：junction 零引用才删，并行 fixture 重灌/真实种子复用同 code 不误伤）；「父行常驻 lab_test」旧策略退役，实证两测试类 10/10 绿后 `OBJ-PG-T%` 与 `SP-SMK-001` 库行双零。
- chore(shared): 同步契约镜像——四码表 tenantId 摘键 + models 中文 @doc 补齐（shared 8546aa6..4d42191 随批）。
- fix(auth+summary): **1.B⑯ 三缺陷批② refresh 租户保留链（2026-12-10，六仓回放第四仓，nextjs 6517279 / rails c2e263b / fastapi 03aad82 / springboot 060d87a 镜像）+ todayTestCount created_at 桶时区窗翻案**——
  修前 RT 不嵌 tenant_id（`LabJwtSigner.IssueRefresh` 两参，claim 恒缺）+ refresh 只读 RT claim：
  每次刷新静默重置回快照首租户（switch-tenant 已选租户被冲掉）。修复四面：
  ①`LabJwtSigner` `IssueRefresh` 三参重载（tenantId 嵌 RT claim，两参旧签名委托 null 存量兼容）与
  ②`Verify` 二参重载 `ignoreExpiration`（exp 检查包裹跳过，签名/iss 仍验）；
  ③`AuthService` `Session()` 发 RT 即嵌已选租户（login/callback/switch/refresh 全路径）+
  `Refresh(RefreshTokenRequest, string? authzHeader)` 二参重载 + `RetainedTenant`
  （链①头链 access claim ignoreExpiration 验签，陈旧/异签/伪造静默跳过 → 链②RT claim）+
  `RefreshCurrent`（链③保留租户 ∈ 本链 membership 快照才生效，∉ 弃用落快照首租户；空快照 claim 仍生效）；
  ④controller `Request.Headers["Authorization"]` 透传。**本仓无 springboot 的 BearerTokenResolver
  特有件**——JwtBearer 中间件对匿名端点不吃头（无效/过期 Bearer 头仅置 User 未认证，请求直达
  permitAll refresh 路由），头链由 service 自行 ignoreExpiration 验签。
  ⑤`SummaryService` todayTestCount 比较基准与渲染同钟：created_at 存 UTC ISO 配 UTC 今日、
  test_start_date 业务日历日配本机今日（修前 `+8 近似`本机日历日配两串——+0800 机器
  00:00-08:00 窗内 created_at 桶必漏计；窗内红例 `GetDashboardStats_todayTestCount_createdAtUtcWindow`
  Assert.Equal Failure 实锤在案）。TDD：AuthServiceTest 四新例（signer 合并例 + login RT 嵌租户 +
  头链胜 + ghost claim 落快照首）编译红目击（CS1501 三面孔，gate --only L3 取证）→ 29/29 绿；
  SummaryServiceTest 窗内红 1F（auth 修复后 summary 修复前时点目击）→ 整门 L0-L5 exit 0。
  **兄弟仓同步清单**：laravel / go 两仓同缺陷回放（本批后续）；prod tag 部署随批尾。

- fix(tests): **Ef harness 父行播种 race-safe 化（2026-12-09 红名单复跑定性）**——
  EfStorePgTest / EfMethodRequirementStorePgTest 两类对共享父行 SP-SMK-001 做
  `Any()+Add` check-then-insert，xUnit 集合并行下 TOCTOU 23505
  （`inspection_specialties_pkey`）必现：lab_test 父行常驻假设被 2026-12-09
  lab_test 重灌清掉常驻父行后暴露，且每次倒下的用例不同（首跑
  SaveModel_upsertSameKeyUpdates、复跑 RequirementSave_threeKeysWithSentinel
  Variants=指纹）。修=父行改 `INSERT ... ON CONFLICT (code) DO NOTHING` 原子
  播种（共享播种值收 EfStorePgTest internal 常数，两类同步引用）。修复后整门
  L0-L5 exit 0。兄弟仓同步清单：无（其余仓无此 harness 形状）。

- fix(deploy): **CORS 收尾批勘误——deploy 脚本两处实改 lab-angular origin（2026-12-07 追加）**
  ——前条 chore(cors)「deploy 脚本 bootstrap printf 初值/append_if_missing 缺省值已含本域」
  与实况不符：实查 master 脚本，bootstrap printf 初值与 origin 级 reconcile loop 清单均无
  `https://lab-angular.xiangru.uk`（当时仅 .env.production 落值；本仓无 CORS append_if_missing
  件）。tag deploy 后 prod OPTIONS 实测 204 无 ACAO 回显实锤——已知 origin（lab-react）
  对照回显正常，定性=白名单缺项非机制坏。本批实改：bootstrap printf 初值 + reconcile loop
  清单补本 origin；CORS 生效随本仓 tag deploy（reconcile 对存量 env-file 补 origin + 容器重启）。
  **坑指纹：CHANGELOG 声称「脚本已含 origin」必须 grep 实查，勿凭叙述定性。**
  兄弟仓同步清单：lab-rails / lab-springboot（三处同款勘误）、lab-kotlin（两处，无 loop）、
  lab-go / lab-laravel / lab-fastapi（CORS 同步债①②③，整仓 0 hit，另批）。
- fix(shared-drift): **共享契约漂移追补批——gen-shared 刷新 marker 413cb67→a13c54d +
  三域 EF/服务面镜像（2026-12-07，gate L0-L5 全绿 exit 0）**。五面：
  ① gen-shared 重生成（LabDbContextSchemaTest 漂移防线驱动：检测参数摘
  rawName/canonicalName/methodText/aliases（0013）、calc 摘 reportNameCode（V019/
  2026-11-24 人批）；Print* DTO/controller 首入仓（print 契约随 shared）；
  ② LabDbContext：InspectionParameter.Aliases jsonb 映射摘除；TechnicalRequirement
  PK 8→9 列（conditions 升第 4 键，0016）；ParamInterfaceLink HasKey(2 键)→HasNoKey
  （2026-11-30 人批：表无 PK，4 列 NULLS NOT DISTINCT 唯一 pil_scope_unique）；
  ③ EfDictionaryStore.SaveParamInterface 改 keyless 原生 SQL upsert（EF keyless 实体
  不可 tracked/Add；ExecuteSql 插值=参数化，ON CONFLICT 保 upsert-overwrite 语义）；
  ④ EfRequirementStore Find/Save/Delete 升 9 键（HasKeys 序 conditions '' 第 4 实参
  ——8 实参调 Find 抛 ArgumentException→400，CT live 实锤死键应 404）；⑤ 服务面
  PK 列摘 patch：calc Update 摘 testingStandardCode（V018 三键 PK 成员）、TR Update
  摘 conditions+五变体 brand/model/spec/grade/sieve（镜像 rails apply_update 摘列
  同一裁定）。测试面同批：DictionaryServiceTest 4 用例重写（0013 形状）、
  EfStorePgTest aliases 原地 mutate 回归测试退役（主题列已摘，防回归语义由
  SaveReceipt flowHistory 承担）、fixtures 补 9 键 '' 哨兵、
  UpdateRequirement_fourDimensionFields → pkMembersNotPatchable。phase lock 红灯
  证据三入三出（L4 真 red），未用 --force。兄弟仓同步清单：无（本仓单边欠账追补）。

- chore(cors): **.env.production LAB_CORS_ALLOWED_ORIGINS 补 lab-angular prod origin
  （2026-12-07，angular X15 槽位进 deploy 链前置件收尾，nextjs 30cdb3d 同款）**——
  家族 L0.5 synced key 值漂移收口：nextjs .env.production 已带
  `https://lab-angular.xiangru.uk`，本仓跟进同值；deploy 脚本 bootstrap printf
  初值/append_if_missing 缺省值已含本域，origin 级 reconcile 随下次本仓 tag
  deploy 对存量 env-file 生效。兄弟仓同步清单：lab-kotlin / lab-rails /
  lab-springboot 同批同值（本条），lab-nextjs 30cdb3d 在册。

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
