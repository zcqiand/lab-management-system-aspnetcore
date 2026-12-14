#!/bin/bash
# Generate ASP.NET Core Controllers + DTOs from lab-shared's OpenAPI.yaml.
# 镜像 saas-identity-platform-aspnetcore/scripts/gen-shared.sh（v0.2.0 模式）：
#   shared 仓 = TypeSpec → OpenAPI.yaml 纯契约源，本仓用 NSwag CLI 现生成。
#
# 产物：
#   - src/Controllers/Generated/{Tag}Controller.cs — abstract 基类（§2.2 按 tag 拆，14 个）
#   - src/Models/Generated/*.cs — DTO + enum（§2.2 split 自 AllGenerated.cs，151 个）
#
# §2.2 决策（2026-09-17）：NSwag 单次 run 产 AllGenerated.cs（中间产物）→ patch-generated.py
# 修补 → split-nswag-output.py 按 ClassDeclarationSyntax 切分 14 controllers + 151 models。
# AllGenerated.cs 在 split 后删除。NSwag 原生不支持 per-tag 拆分（multipleClients+outputPerOperation
# 实测无效，{controller} token 不会按 tag 替换）。
#
# 手写 controller 放 src/Controllers/Implementation/{Tag}Controller.cs，
# partial 继承生成基类提供业务逻辑（镜像 springboot 的 api/controller 分层）。
#
# DB：本仓与 lab_dev 共库但 EF 不 Migrate（shared SQL 是 SSOT，启动只校验），
# 与 springboot 仓的 Flyway baseline-v13 冻结策略同一哲学——不重复建表。
set -euo pipefail

SHARED_DIR="$(cd "$(dirname "$0")/../../lab-management-system-shared" && pwd)"
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
OPENAPI="$SHARED_DIR/generated/openapi/openapi.yaml"
NSWAG_CONFIG="$ROOT/aspnetcore.nswag"

echo "[gen-shared] step 1/2 — lab-shared: emit OpenAPI.yaml..."
(cd "$SHARED_DIR" && npm run emit:openapi)

if [ ! -f "$OPENAPI" ]; then
  echo "[gen-shared] ERROR: missing $OPENAPI" >&2
  exit 1
fi

# REQ-2026-044 批④（ADR-0062）：gen 面经 drop 过滤维持批②摘面形状（家族单一 filter）
M06_TAGS="calc,calculation-methods,inspection-catalog,inspection-dictionary,report-name-interfaces,param-interfaces,report-names,technical-requirements"
FILTERED="$ROOT/_work/gen/openapi.yaml"
mkdir -p "$ROOT/_work/gen"
python "$SHARED_DIR/scripts/codegen/filter-openapi.py" \
  "$OPENAPI" "$FILTERED" --drop-tags "$M06_TAGS"

echo "[gen-shared] step 2/2 — NSwag → AllGenerated.cs → patch → split..."
mkdir -p "$ROOT/src/Controllers/Generated" "$ROOT/src/Models/Generated"
# 生成前清空 Generated 目录（2026-09-17 SSOT 清理）：契约删除的 controller/DTO
# 不清就残留死代码（与前端 orval clean 同一课）。
rm -rf "$ROOT/src/Controllers/Generated"/* "$ROOT/src/Models/Generated"/*

(cd "$ROOT" && nswag run "$NSWAG_CONFIG")

echo "[gen-shared] patch — NSwag 已知缺陷确定性修补（State / RequirementComparison / nullable query）..."
python "$ROOT/scripts/patch-generated.py"

# §2.2（2026-09-17）：NSwag 单文件 AllGenerated.cs → 按类拆为多文件
# （14 controllers + 151 models）。split 必须在 patch 之后，确保 patch 注入的
# State/nullable/#nullable enable 等修补随类落到对应文件。
python3 "$ROOT/scripts/split-nswag-output.py" "$ROOT/src/Controllers/Generated/AllGenerated.cs" \
  "$ROOT/src/Controllers/Generated" "$ROOT/src/Models/Generated" \
  || { echo "[gen-shared] ERROR: split failed" >&2; exit 1; }

# 删除合并前的大文件（已拆出 14+151 个 per-class 文件）
rm -f "$ROOT/src/Controllers/Generated/AllGenerated.cs"

# §X.1（2026-09-17）漂移自检：Implementation 是手写 partial 业务，与 NSwag 重生成的
# abstract 不同源（见 docs/conventions/codegen-impl-drift.md）。regen 后立即 build
# 失败即 fail-fast（人工看 build 红在 regen 完成后才发现是迟发现，已修契约
# 见 §4.2）。
echo "[gen-shared] drift self-check — build 验证 Implementation ↔ Generated 对齐..."
if ! dotnet build "$ROOT/src/Lab.AspNetCore.csproj" --nologo -v quiet > "$ROOT/.gen-shared-build.log" 2>&1; then
  echo "[gen-shared] ERROR: build failed after regen — Implementation 漂移" >&2
  echo "[gen-shared] tail of build log:" >&2
  tail -40 "$ROOT/.gen-shared-build.log" >&2
  echo "" >&2
  echo "[gen-shared] 修复方向见 docs/conventions/codegen-impl-drift.md §4.2" >&2
  echo "[gen-shared] （修 Implementation + Service，不能改 Generated/abstract）" >&2
  exit 1
fi
rm -f "$ROOT/.gen-shared-build.log"

# ADR-0026 §2: 写 last-gen-shared.json marker（API 类别），供 suite 跨仓 staleness
# check 使用（镜像 springboot gen-shared.sh；2026-09-17 SSOT 清理补——此前本仓
# gen-shared 不写 marker，api 维度追踪断裂）。失败不阻塞，suite 报 UNKNOWN。
SHARED_SHA=$(cd "$SHARED_DIR" && git rev-parse HEAD)
MARKER="$ROOT/.state/last-gen-shared.json"
mkdir -p "$ROOT/.state"

if python3 - "$MARKER" "$SHARED_SHA" "$(basename "$0")" "$(basename "$ROOT")" <<'PYEOF'
import datetime, json, sys

marker_path, shared_sha, cmd, repo = sys.argv[1:5]
try:
    with open(marker_path, encoding="utf-8") as f:
        marker = json.load(f)
except (FileNotFoundError, json.JSONDecodeError):
    marker = {}

# 5.77（2026-09-21 人裁立项）：同 sha 零写入——目标通道 synced_sha 与现存 marker 相同
# → 整个 marker 文件零写入（时间戳/mtime 保持原值，字节级幂等）；sha 真变才全量写
# （新 sha + 新时间戳）。判据只比 sha，时间戳不参与；JSON 形状/key 名一概不动。
if cmd.startswith("gen-shared"):
    channel = "api_synced"
elif cmd.startswith(("scaffold", "sync-db", "pull-schema")):
    channel = "db_synced"
else:
    channel = None

if channel is not None and marker.get(channel + "_sha") == shared_sha:
    print("[marker] %s_sha unchanged (%s...) - zero write, keep timestamp (5.77)"
          % (channel, shared_sha[:12]))
    sys.exit(3)

now = datetime.datetime.now(datetime.timezone.utc).isoformat()
if channel is not None:
    marker[channel + "_sha"] = shared_sha
    marker[channel + "_at"] = now
    marker[channel + "_cmd"] = cmd

# shared_sha 取「最近一次同步」对应的 sha：ISO-8601 UTC 时间戳字典序==时间序。
# 勿用 max(sha)——SHA 字典序不是 git 时间序（5.21 事故）。
entries = [
    (marker.get(k + "_at", ""), marker[k + "_sha"])
    for k in ("api_synced", "db_synced")
    if marker.get(k + "_sha")
]
marker["shared_sha"] = max(entries)[1] if entries else shared_sha
marker["consumer_repo"] = repo

with open(marker_path, "w", encoding="utf-8") as f:
    json.dump(marker, f, ensure_ascii=False, indent=2)
    f.write("\n")
PYEOF
then
  echo "[gen-shared]    ADR-0026 marker 已落盘: $MARKER (shared HEAD ${SHARED_SHA:0:7})"
else
  rc=$?
  if [ "$rc" -eq 3 ]; then
    echo "[gen-shared]    ADR-0026 marker sha 未变，零写入（5.77 同 sha 不刷时间戳）: $MARKER"
  else
    echo "[gen-shared]    WARN: marker 写失败（python3 缺失？）—— staleness 将报 UNKNOWN" >&2
  fi
fi

echo "[gen-shared] OK"
