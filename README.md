# Construction Engineering Lab Management System · ASP.NET Core Backend

English | [简体中文](README.zh-CN.md) | [繁體中文](README.zh-TW.md) | [日本語](README.ja.md)

C# backend for the Construction Engineering Lab Management System — NSwag codegen abstract Controllers + handwritten partial implementations (part of the lab multi-stack family).

This repository is the runnable companion project for the case (TBD) of the book "(book info TBD)" and serves as the **source of truth** for the book's code blocks.

## Quick Start

```bash
dotnet restore
dotnet test                        # Full test suite (xUnit)
bash scripts/gen-shared.sh         # Sync NSwag artifacts after changes to the shared repo
dotnet run --project src           # Start the service locally
```

## Features

- NSwag reads the shared repo's OpenAPI to generate abstract Controllers + DTOs; handwritten partial implementation classes carry the business logic
- JwtBearer authentication + tenant_id claim validation (TenantGuard)
- A real backend mirror symmetric to the springboot repo

## Tech Stack

| Technology | Version |
| :--- | :--- |
| .NET | 8.0 (net8.0), SDK 8.0.202 |
| JwtBearer | 8.0.8 |
| Swashbuckle.AspNetCore | 6.6.2 |
| Npgsql.EntityFrameworkCore.PostgreSQL | 8.0.8 |
| EFCore.NamingConventions | 8.0.0 |
| xUnit | 2.9.0 |

> Dependency versions match the `version_lock` in `version-lock.json`; no libraries outside the lock are introduced.

## Companion Book and Chapter Mapping

| Chapter | Topic | Source files |
| :--- | :--- | :--- |
| (TBD) | | |

### Book 1: ASP.NET Core: From Basics to Real-World Projects

- Book positioning: xr-know-016; the body code blocks of chapters 27, 30, 32, 33, 34, 35, 36, and 38 anchor to this repo via `source=`
- Companion version: `v0.2.32-20260928` (registry frozen tag; the code follows this)

| Chapter | Chapter title | Source files |
| :--- | :--- | :--- |
| 27 | JWT and API Authentication | `src/Controllers/Implementation/AuthController.cs` |
| 30 | Unit Testing: xUnit and Moq | `src/Controllers/Implementation/ContractController.cs` |
| 32 | Spring Boot ↔ ASP.NET Core Comparison | `src/Controllers/Implementation/AuthController.cs` |
| 33 | Capstone Project Kickoff: Architecture Design of the Construction Engineering Lab Management System | `src/Controllers/Implementation/AuthController.cs` |
| 34 | Domain Modeling and Database Implementation | `src/Controllers/Implementation/ContractController.cs` + `src/Controllers/Implementation/DictionaryController.cs` + `src/Persistence/LabDbContext.cs` |
| 35 | Business Module Development: Reservations and Equipment Management | `src/Controllers/Implementation/ContractController.cs` + `src/Persistence/EfFlowStore.cs` + `src/Controllers/Implementation/CatalogController.cs` + `src/Controllers/Implementation/SummaryController.cs` |
| 36 | Frontend-Backend Collaboration: REST Contracts and Frontend Integration | `src/Controllers/Implementation/ContractController.cs` + `src/Controllers/Implementation/DictionaryController.cs` |
| 38 | Performance Optimization and Load Testing in Practice | `src/Controllers/Implementation/SummaryController.cs` |
## Quick Links

- [CLAUDE.md](CLAUDE.md) — Development conventions and coding standards
- [System Architecture](docs/ARCHITECTURE.md) — Structure / boundaries / data flow / decisions
- [Function Spec](docs/functions/function-tree.md) — Feature names, descriptions, and acceptance criteria
- [Future Development Plan](PLAN.md) — Backlog and iteration direction
- [Changelog](CHANGELOG.md) — Version change history
