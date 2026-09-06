using Hassa_Backend.Validators;
using Xunit;

namespace Hassa_Backend.Tests.Security;

public sealed class AssetPathRulesTests
{
    [Theory]
    [InlineData("/uploads/users/0d1f2a3b4c5d6e7f8091a2b3c4d5e6f7.png")]
    [InlineData("/uploads/products/abc.webp")]
    [InlineData("/images/banners/cards.png")]
    [InlineData("/IMAGES/x.png")]
    // TEMPORARY: bare file name with no slashes, until the frontend sends the full path.
    [InlineData("abc.webp")]
    [InlineData("0d1f2a3b4c5d6e7f8091a2b3c4d5e6f7.png")]
    public void IsSiteRelativeAssetPath_AllowsUploadPipelinePaths(string value)
    {
        Assert.True(AssetPathRules.IsSiteRelativeAssetPath(value));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("https://attacker.tld/beacon.gif")]
    [InlineData("http://attacker.tld/x.png")]
    [InlineData("//attacker.tld/x.png")]
    [InlineData("HtTpS://attacker.tld/x")]
    [InlineData("http://user:pass@evil.tld/")]
    [InlineData("data:image/png;base64,AAAA")]
    [InlineData("javascript:alert(1)")]
    [InlineData("/uploads/../../etc/passwd")]
    [InlineData("/uploads/x\\..\\y")]
    [InlineData("uploads/x.png")]
    [InlineData("../evil.png")]
    [InlineData("a:b.png")]
    [InlineData("/other/x.png")]
    [InlineData("/uploads/a b.png")]
    [InlineData("/uploads/a\tb.png")]
    public void IsSiteRelativeAssetPath_RejectsUrlsAndTraversal(string? value)
    {
        Assert.False(AssetPathRules.IsSiteRelativeAssetPath(value));
    }

    [Theory]
    [InlineData("/uploads/a.png,/images/b.png")]
    [InlineData("/uploads/a.png; /uploads/b.png")]
    [InlineData("/uploads/a.png\n/images/b.png")]
    public void IsSiteRelativeAssetPathList_AllowsListsOfRelativePaths(string value)
    {
        Assert.True(AssetPathRules.IsSiteRelativeAssetPathList(value));
    }

    [Theory]
    [InlineData("/uploads/a.png,https://evil.tld/b.png")]
    [InlineData("https://evil.tld/a.png")]
    [InlineData("")]
    public void IsSiteRelativeAssetPathList_RejectsAnyOffsiteEntry(string value)
    {
        Assert.False(AssetPathRules.IsSiteRelativeAssetPathList(value));
    }
}
