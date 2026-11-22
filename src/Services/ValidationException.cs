namespace Lab.AspNetCore.Services;

/// <summary>
/// 请求校验失败（→ 400 VALIDATION_ERROR，Program.cs 异常映射）——fail-fast 指名
/// 必填/重复，禁兜底默认值（ADR-0019 同族纪律；镜像 nextjs route 层
/// {"code":"VALIDATION_ERROR","message"} 形状，2026-11-22 live 四方比对分叉收口批）。
/// </summary>
public sealed class ValidationException(string message) : Exception(message);
