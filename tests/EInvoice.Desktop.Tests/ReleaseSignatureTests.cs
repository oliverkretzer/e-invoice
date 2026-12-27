using EInvoice.Desktop.Updates;

namespace EInvoice.Desktop.Tests;

public class ReleaseSignatureTests
{
    /// <summary>Made with the real key for a version and a hash that no release can have.</summary>
    private const string Signature = "MEQCIBvPK9Qt9SHnhNOXp9UUXjUsIYHzjLimgFYi7iYGIn/dAiA+BcwyvrNmFGiPxqX36b9GmmXQQu4jWCSQtRg6LOZA8A==";

    private static readonly Version Signed = new(0, 0, 1);
    private static readonly string Hash = new('0', 64);

    [Fact]
    public void A_signature_of_the_maintainer_is_valid() => Assert.True(ReleaseSignature.IsValid(Signed, Hash, Signature + "\n"));

    [Fact]
    public void The_signature_does_not_fit_another_version() => Assert.False(ReleaseSignature.IsValid(new Version(9, 0, 0), Hash, Signature));

    [Fact]
    public void The_signature_does_not_fit_another_file() => Assert.False(ReleaseSignature.IsValid(Signed, new string('1', 64), Signature));

    [Theory]
    [InlineData("")]
    [InlineData("Not Found")]
    [InlineData("AAAA")]
    public void Anything_else_is_invalid(string signature) => Assert.False(ReleaseSignature.IsValid(Signed, Hash, signature));
}
