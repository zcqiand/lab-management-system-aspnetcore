namespace Lab.AspNetCore.Tests.Auth.Sso;

using Lab.AspNetCore.Auth.Sso;
using MenuNode = Lab.AspNetCore.Controllers.Generated.MenuNode;
using Xunit;

/// <summary>
/// B 案镜像波（2026-12-29，正典=lab-nextjs menu-snapshot.ts）：
/// MenuSnapshotCache 双树存储 + AppCodeForLocale 选键。
/// </summary>
public class MenuSnapshotCacheTest
{
    private static MenuNode Node(string id) => new() { Id = id, Label = id };
    // === AppCodeForLocale ===

    [Theory]
    [InlineData("en")]
    [InlineData("en-US")]
    [InlineData("EN-GB")]
    [Trait("Fn", "M01.F04.I01")]
    public void AppCodeForLocale_enFamily_returnsEnTwinKey(string locale)
    {
        Assert.Equal(MenuSnapshotCache.LabAppCodeEn, MenuSnapshotCache.AppCodeForLocale(locale));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("zh-CN")]
    [InlineData("ja")]
    [InlineData("garbage")]
    [Trait("Fn", "M01.F04.I01")]
    public void AppCodeForLocale_nonEn_returnsBaseKey(string? locale)
    {
        Assert.Equal(MenuSnapshotCache.LabAppCode, MenuSnapshotCache.AppCodeForLocale(locale));
    }

    // === 双树存储 ===

    [Fact]
    [Trait("Fn", "M01.F04.I01")]
    public void Get_existingAppCode_returnsItsSubtree()
    {
        var cache = new MenuSnapshotCache();
        cache.Put("u1", new Dictionary<string, List<MenuNode>>
        {
            [MenuSnapshotCache.LabAppCode] = new() { Node("zh-1") },
            [MenuSnapshotCache.LabAppCodeEn] = new() { Node("en-1") },
        });

        var zh = cache.Get("u1", MenuSnapshotCache.LabAppCode);
        var en = cache.Get("u1", MenuSnapshotCache.LabAppCodeEn);

        Assert.NotNull(zh);
        Assert.Equal("zh-1", zh![0].Id);
        Assert.NotNull(en);
        Assert.Equal("en-1", en![0].Id);
    }

    [Fact]
    [Trait("Fn", "M01.F04.I01")]
    public void Get_missingAppCode_returnsNull_notCrossKeyFallback()
    {
        // saas 侧缺 en 孪生键（语言租户未建）→ 如实 null，不回退 base 树
        var cache = new MenuSnapshotCache();
        cache.Put("u1", new Dictionary<string, List<MenuNode>>
        {
            [MenuSnapshotCache.LabAppCode] = new() { Node("zh-1") },
        });

        Assert.Null(cache.Get("u1", MenuSnapshotCache.LabAppCodeEn));
        Assert.NotNull(cache.Get("u1", MenuSnapshotCache.LabAppCode));
    }

    [Fact]
    [Trait("Fn", "M01.F04.I01")]
    public void Get_unknownUser_returnsNull()
    {
        var cache = new MenuSnapshotCache();
        Assert.Null(cache.Get("nobody", MenuSnapshotCache.LabAppCode));
    }
}
