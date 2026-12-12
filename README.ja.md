# 建築エンジニアリング実験室管理システム · ASP.NET Core バックエンド

[English](README.md) | [简体中文](README.zh-CN.md) | [繁體中文](README.zh-TW.md) | 日本語

建築エンジニアリング実験室管理システムの C# バックエンドです。NSwag codegen による abstract Controllers + 手書き partial 実装（lab マルチスタックファミリーの一員）。

本リポジトリは『（書籍情報未定）』のケース（未定）向けの実行可能な付属プロジェクトであり、書籍コードブロックの **source of truth** です。

## クイックスタート

```bash
dotnet restore
dotnet test                        # 全テスト（xUnit）
bash scripts/gen-shared.sh         # shared リポジトリ変更後に NSwag 生成物を同期
dotnet run --project src           # ローカルでサービス起動
```

## 機能

- NSwag が shared リポジトリの OpenAPI を読み込み abstract Controllers + DTO を生成。手書き partial 実装クラスが業務ロジックを担う
- JwtBearer 認証 + tenant_id claim 検証（TenantGuard）
- springboot リポジトリと対をなす実バックエンドミラー

## 技術スタック

| 技術 | バージョン |
| :--- | :--- |
| .NET | 8.0 (net8.0)、SDK 8.0.202 |
| JwtBearer | 8.0.8 |
| Swashbuckle.AspNetCore | 6.6.2 |
| Npgsql.EntityFrameworkCore.PostgreSQL | 8.0.8 |
| EFCore.NamingConventions | 8.0.0 |
| xUnit | 2.9.0 |

> 依存バージョンは `version-lock.json` の `version_lock` と一致しており、lock 外のライブラリは導入しません。

## 関連書籍と章マッピング

| 章 | テーマ | 対応ソースファイル |
| :--- | :--- | :--- |
| （未定） | | |

### 書籍1『ASP.NET Core 基礎から実プロジェクトまで』

- 書籍位置づけ：xr-know-016。第 27、30、32、33、34、35、36、38 章の本文コードブロックが本リポジトリの `source=` アンカーに紐づきます
- 対応バージョン：`v0.2.32-20260928`（registry 凍結タグ。コードはこれを正とします）

| 章 | 章題 | 対応ソースファイル |
| :--- | :--- | :--- |
| 27 | JWT と API 認証 | `src/Controllers/Implementation/AuthController.cs` |
| 30 | ユニットテスト：xUnit と Moq | `src/Controllers/Implementation/ContractController.cs` |
| 32 | Spring Boot ↔ ASP.NET Core 対照 | `src/Controllers/Implementation/AuthController.cs` |
| 33 | 通しプロジェクト始動：建築エンジニアリング実験室管理システムのアーキテクチャ設計 | `src/Controllers/Implementation/AuthController.cs` |
| 34 | ドメインモデリングとデータベース実装 | `src/Controllers/Implementation/ContractController.cs` + `src/Controllers/Implementation/DictionaryController.cs` + `src/Persistence/LabDbContext.cs` |
| 35 | 業務モジュール開発：予約と設備管理 | `src/Controllers/Implementation/ContractController.cs` + `src/Persistence/EfFlowStore.cs` + `src/Controllers/Implementation/CatalogController.cs` + `src/Controllers/Implementation/SummaryController.cs` |
| 36 | フロント・バック連携：REST 契約とフロントエンド接続 | `src/Controllers/Implementation/ContractController.cs` + `src/Controllers/Implementation/DictionaryController.cs` |
| 38 | パフォーマンス最適化と負荷実測 | `src/Controllers/Implementation/SummaryController.cs` |
## クイックリンク

- [CLAUDE.md](CLAUDE.md) —— 開発規約とコーディング規範
- [システムアーキテクチャ](docs/ARCHITECTURE.md) —— 構造 / 境界 / データフロー / 意思決定
- [機能仕様](docs/functions/function-tree.md) —— 機能名・説明・受入基準
- [今後の開発計画](PLAN.md) —— TODO とイテレーションの方向性
- [更新履歴](CHANGELOG.md) —— バージョン変更記録
