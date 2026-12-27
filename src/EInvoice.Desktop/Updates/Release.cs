using System.Text.Json;

namespace EInvoice.Desktop.Updates;

/// <summary>A published version of the app on GitHub.</summary>
public record Release(Version Version)
{
    private const string Repository = "oliverkretzer/e-invoice";

    public static Uri LatestUrl { get; } = new($"https://api.github.com/repos/{Repository}/releases/latest");

    /// <summary>Built from the version instead of taken from the answer, so that only this repository can be the source.</summary>
    public Uri ExeUrl => new($"https://github.com/{Repository}/releases/download/v{Version}/EInvoice.exe");
    public Uri HashUrl => new($"{ExeUrl}.sha256");
    public Uri SignatureUrl => new($"{ExeUrl}.sig");

    /// <summary>Reads GitHub's answer. Returns null if the version is not newer than the current one.</summary>
    /// <exception cref="JsonException">The answer is not valid JSON.</exception>
    public static Release? FindNewer(string json, Version current)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.TryGetProperty("tag_name", out var tag)
            && Version.TryParse(tag.GetString()?.TrimStart('v'), out var version)
            && version.Build >= 0
            && version > new Version(current.Major, current.Minor, current.Build)
                ? new Release(version)
                : null;
    }
}
