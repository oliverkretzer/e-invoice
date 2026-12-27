using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using EInvoice.Core;

namespace EInvoice.Desktop;

public enum ThemeChoice { System, Light, Dark }

/// <summary>Settings of this PC. Company data is stored in the database instead.</summary>
public class AppSettings
{
    public ThemeChoice Theme { get; set; }

    /// <summary>UI language as a culture name such as "en" or "de". Null follows Windows.</summary>
    public string? Language { get; set; }

    /// <summary>Write invoices step by step instead of on a single page.</summary>
    public bool SimpleEditor { get; set; } = true;

    /// <summary>Ask GitHub for a new version on startup.</summary>
    public bool CheckForUpdates { get; set; } = true;

    /// <summary>Finished documents. Empty until <see cref="Load"/> has chosen the default.</summary>
    public string OutputFolder { get; set; } = "";

    /// <summary>Automatic backups.</summary>
    public string BackupFolder { get; set; } = Folders.Backups;

    /// <summary>Encrypted with Windows DPAPI and therefore bound to the user account.</summary>
    public string? AiKeyEncrypted { get; set; }

    public string AiModel { get; set; } = GeminiAssistant.DefaultModel;

    public static AppSettings Load()
    {
        var settings = Read();
        var folder = Folders.MoveInvoices(settings.OutputFolder, Folders.Invoices, Folders.FormerInvoices);
        if (folder != settings.OutputFolder)
        {
            settings.OutputFolder = folder;
            settings.Save();
        }
        return settings;
    }

    private static AppSettings Read()
    {
        try
        {
            return Json.Deserialize<AppSettings>(File.ReadAllText(AppPaths.Settings));
        }
        catch (Exception e) when (e is IOException or JsonException)
        {
            return new();
        }
    }

    public void Save() => File.WriteAllText(AppPaths.Settings, Json.Serialize(this));

    public string? GetAiKey()
    {
        if (string.IsNullOrEmpty(AiKeyEncrypted))
            return null;
        try
        {
            return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(AiKeyEncrypted), null, DataProtectionScope.CurrentUser));
        }
        catch (Exception e) when (e is CryptographicException or FormatException)
        {
            return null;
        }
    }

    public void SetAiKey(string? key) => AiKeyEncrypted = string.IsNullOrWhiteSpace(key)
        ? null
        : Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(key.Trim()), null, DataProtectionScope.CurrentUser));
}
