using System.IO;
using System.Net.Http;
using System.Text.Json;

namespace EInvoice.Desktop.Updates;

/// <summary>Finds new versions on GitHub and replaces the running EXE.</summary>
public static class Updater
{
    private const int HashLength = 64;

    private static readonly string ExePath = Environment.ProcessPath!;
    private static readonly string NewPath = ExePath + ".new";
    private static readonly string OldPath = ExePath + ".old";

    public static Version CurrentVersion { get; } = typeof(Updater).Assembly.GetName().Version!;

    /// <summary>Only the published single file can replace itself. Development builds have a DLL next to the EXE.</summary>
    public static bool IsSupported { get; } = !File.Exists(Path.ChangeExtension(ExePath, ".dll"));

    /// <returns>The latest release if it is newer than this version, otherwise null.</returns>
    /// <exception cref="HttpRequestException">GitHub cannot be reached.</exception>
    public static async Task<Release?> CheckAsync()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, Release.LatestUrl);
        request.Headers.UserAgent.ParseAdd("EInvoice");
        using var response = await App.Http.SendAsync(request);
        response.EnsureSuccessStatusCode();
        try
        {
            return Release.FindNewer(await response.Content.ReadAsStringAsync(), CurrentVersion);
        }
        catch (JsonException e)
        {
            throw new HttpRequestException("Unexpected answer from GitHub", e);
        }
    }

    /// <summary>Downloads the new version next to the current one, without changing the latter.</summary>
    /// <exception cref="InvalidDataException">The files do not match or are not signed by the maintainer.</exception>
    public static async Task DownloadAsync(Release release, IProgress<double> progress)
    {
        var hashFile = await App.Http.GetStringAsync(release.HashUrl);
        if (hashFile.Length < HashLength)
            throw new InvalidDataException("The hash file is incomplete");
        var hash = hashFile[..HashLength];
        if (!ReleaseSignature.IsValid(release.Version, hash, await App.Http.GetStringAsync(release.SignatureUrl)))
            throw new InvalidDataException($"The signature of version {release.Version} is invalid");
        await VerifiedDownload.ToFileAsync(release.ExeUrl, NewPath, hash, progress, CancellationToken.None);
    }

    /// <summary>Swaps the files. Windows allows a running EXE to be renamed, but not to be overwritten.</summary>
    public static void Install()
    {
        File.Move(ExePath, OldPath, overwrite: true);
        try
        {
            File.Move(NewPath, ExePath);
        }
        catch
        {
            File.Move(OldPath, ExePath);
            throw;
        }
    }

    /// <summary>Deletes the previous version. It may still be closing, in which case the next start takes care of it.</summary>
    public static void CleanUp()
    {
        try
        {
            File.Delete(OldPath);
            File.Delete(NewPath);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            App.Log(e);
        }
    }
}
