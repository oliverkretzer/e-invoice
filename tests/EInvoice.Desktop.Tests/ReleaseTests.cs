using EInvoice.Desktop.Updates;

namespace EInvoice.Desktop.Tests;

public class ReleaseTests
{
    private static readonly Version Current = new(1, 2, 0, 0);

    [Theory]
    [InlineData("v1.2.1")]
    [InlineData("v1.10.0")]
    [InlineData("v2.0.0")]
    public void A_newer_version_is_offered(string tag) =>
        Assert.Equal(tag, $"v{Release.FindNewer(Answer(tag), Current)?.Version}");

    [Theory]
    [InlineData("v1.2.0")]
    [InlineData("v1.1.9")]
    [InlineData("v2")]
    [InlineData("v2.0")]
    [InlineData("nightly")]
    [InlineData("v2.0.0/../../evil")]
    public void Other_tags_are_ignored(string tag) => Assert.Null(Release.FindNewer(Answer(tag), Current));

    [Fact]
    public void An_answer_without_a_tag_is_ignored() => Assert.Null(Release.FindNewer("{}", Current));

    [Fact]
    public void Files_come_from_the_release_of_that_version()
    {
        var release = new Release(new Version(2, 0, 1));

        Assert.Equal("https://github.com/oliverkretzer/e-invoice/releases/download/v2.0.1/EInvoice.exe", release.ExeUrl.ToString());
        Assert.Equal($"{release.ExeUrl}.sha256", release.HashUrl.ToString());
    }

    private static string Answer(string tag) => $$"""{"tag_name":"{{tag}}"}""";
}
