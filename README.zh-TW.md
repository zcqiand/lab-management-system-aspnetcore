# 建築工程實驗室管理系統 · ASP.NET Core 後端

[English](README.md) | [简体中文](README.zh-CN.md) | 繁體中文 | [日本語](README.ja.md)

建築工程實驗室管理系統的 C# 後端 —— NSwag codegen abstract Controllers + 手寫 partial 實現（屬於 lab 多棧家族）。

本倉為《（書稿資訊待補）》案例（待補）的可執行配套工程，是書稿程式碼塊的 **source of truth**。

## 快速開始

```bash
dotnet restore
dotnet test                        # 全量测试（xUnit）
bash scripts/gen-shared.sh         # 改了 shared 仓后同步 NSwag 产物
dotnet run --project src           # 本地起服务
```

## 功能特性

- NSwag 讀 shared 倉 OpenAPI 生成 abstract Controllers + DTO；手寫 partial 實現類承接業務
- JwtBearer 認證 + tenant_id claim 校驗（TenantGuard）
- 與 springboot 倉對稱的真實後端映象

## 技術棧

| 技術 | 版本 |
| :--- | :--- |
| .NET | 8.0 (net8.0)，SDK 8.0.202 |
| JwtBearer | 8.0.8 |
| Swashbuckle.AspNetCore | 6.6.2 |
| Npgsql.EntityFrameworkCore.PostgreSQL | 8.0.8 |
| EFCore.NamingConventions | 8.0.0 |
| xUnit | 2.9.0 |

> 依賴版本與 `version-lock.json` 的 `version_lock` 一致，不引入 lock 外的庫。

## 配套書籍及章節對映

| 章 | 主題 | 對應原始檔 |
| :--- | :--- | :--- |
| （待補） | | |

### 書一《ASP.NET Core 從入門到專案實踐》

- 書稿定位：xr-know-016，第 27、30、32、33、34、35、36、38 章正文程式碼塊掛本倉 `source=` 錨點
- 配套版本：`v0.2.32-20260928`（registry 凍結 tag，程式碼以此為準）

| 章 | 章題 | 對應原始檔 |
| :--- | :--- | :--- |
| 27 | JWT 與 API 鑑權 | `src/Controllers/Implementation/AuthController.cs` |
| 30 | 單元測試：xUnit 與 Moq | `src/Controllers/Implementation/ContractController.cs` |
| 32 | Spring Boot ↔ ASP.NET Core 對照 | `src/Controllers/Implementation/AuthController.cs` |
| 33 | 貫穿專案啟動：建築工程實驗室管理系統架構設計 | `src/Controllers/Implementation/AuthController.cs` |
| 34 | 領域建模與資料庫落地 | `src/Controllers/Implementation/ContractController.cs` + `src/Controllers/Implementation/DictionaryController.cs` + `src/Persistence/LabDbContext.cs` |
| 35 | 業務模組開發：預約與裝置管理 | `src/Controllers/Implementation/ContractController.cs` + `src/Persistence/EfFlowStore.cs` + `src/Controllers/Implementation/CatalogController.cs` + `src/Controllers/Implementation/SummaryController.cs` |
| 36 | 前後端協作：REST 契約與前端對接 | `src/Controllers/Implementation/ContractController.cs` + `src/Controllers/Implementation/DictionaryController.cs` |
| 38 | 效能最佳化與壓力實測 | `src/Controllers/Implementation/SummaryController.cs` |
## 快速連結

- [CLAUDE.md](CLAUDE.md) — 開發約定與編碼規範
- [系統架構.md](docs/ARCHITECTURE.md) — 結構 / 邊界 / 資料流 / 決策
- [功能規格.md](docs/functions/function-tree.md) — 功能名稱、描述與驗收標準
- [未來開發計劃](PLAN.md) — 待辦與迭代方向
- [更新日誌](CHANGELOG.md) — 版本變更記錄
