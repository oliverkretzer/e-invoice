using System.Security.Cryptography;
using System.Text;

namespace EInvoice.Desktop.Updates;

/// <summary>
/// Checks that a release was signed by the maintainer. The private key is not stored on GitHub, so access to the
/// repository alone is not enough to publish an update that the app accepts.
/// </summary>
public static class ReleaseSignature
{
    private const string PublicKey =
        "MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAEDWG8/ZWtpfVkzDnquwq5QqPPTWVs1oV4i/iWubjBFTjfYErrBhGwocgyv21qFoh3/qKF+ASEI94hhWt6n3TyUw==";

    /// <summary>The signature covers the version too, so that an old release cannot be passed off as a new one.</summary>
    /// <param name="version">The version that is offered.</param>
    /// <param name="sha256">The hash of the EXE in hexadecimal.</param>
    /// <param name="signature">The content of the signature file, see tools/sign-release.sh.</param>
    public static bool IsValid(Version version, string sha256, string signature)
    {
        var bytes = new byte[signature.Length];
        if (!Convert.TryFromBase64String(signature, bytes, out var length))
            return false;
        using var key = ECDsa.Create();
        key.ImportSubjectPublicKeyInfo(Convert.FromBase64String(PublicKey), out _);
        var content = Encoding.UTF8.GetBytes($"{version} {sha256.ToLowerInvariant()}");
        return key.VerifyData(content, bytes.AsSpan(0, length), HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence);
    }
}
