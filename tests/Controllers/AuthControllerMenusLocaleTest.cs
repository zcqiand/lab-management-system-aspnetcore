namespace Lab.AspNetCore.Tests.Controllers;

using Lab.AspNetCore.Controllers.Implementation;
using Xunit;

/// <summary>
/// B 案镜像波（2026-12-29，正典=lab-nextjs menus route）：
/// GetMenus 的 Accept-Language 选键解析——首主子标签（逗号切首段 → 分号截 → trim →
/// 按 - 截主子标签）→ AppCodeForLocale；无头/乱值回退 base 键。
/// </summary>
public class AuthControllerMenusLocaleTest
{
    [Fact]
    [Trait("Fn", "M01.F04.I01")]
    public void MenusAppCodeFrom_enFamily_returnsEnTwinKey()
    {
        Assert.Equal(
            Lab.AspNetCore.Auth.Sso.MenuSnapshotCache.LabAppCodeEn,
            AuthController.MenusAppCodeFrom("en-US,en;q=0.9"));
        Assert.Equal(
            Lab.AspNetCore.Auth.Sso.MenuSnapshotCache.LabAppCodeEn,
            AuthController.MenusAppCodeFrom("en"));
    }

    [Fact]
    [Trait("Fn", "M01.F04.I01")]
    public void MenusAppCodeFrom_nonEn_returnsBaseKey()
    {
        Assert.Equal(
            Lab.AspNetCore.Auth.Sso.MenuSnapshotCache.LabAppCode,
            AuthController.MenusAppCodeFrom("zh-CN,zh;q=0.9,en;q=0.8"));
        Assert.Equal(
            Lab.AspNetCore.Auth.Sso.MenuSnapshotCache.LabAppCode,
            AuthController.MenusAppCodeFrom("ja-JP"));
    }

    [Fact]
    [Trait("Fn", "M01.F04.I01")]
    public void MenusAppCodeFrom_noHeader_fallsBackToBaseKey()
    {
        Assert.Equal(
            Lab.AspNetCore.Auth.Sso.MenuSnapshotCache.LabAppCode,
            AuthController.MenusAppCodeFrom(null));
        Assert.Equal(
            Lab.AspNetCore.Auth.Sso.MenuSnapshotCache.LabAppCode,
            AuthController.MenusAppCodeFrom(""));
        Assert.Equal(
            Lab.AspNetCore.Auth.Sso.MenuSnapshotCache.LabAppCode,
            AuthController.MenusAppCodeFrom("   "));
    }
}
