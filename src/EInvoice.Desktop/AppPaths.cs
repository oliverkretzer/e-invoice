using System.IO;

namespace EInvoice.Desktop;

/// <summary>Where the app keeps its data. Set EINVOICE_DATA to use a separate folder for testing.</summary>
public static class AppPaths
{
    public static bool IsTestData { get; } = Environment.GetEnvironmentVariable("EINVOICE_DATA") != null;
    public static string DataDirectory { get; } = Environment.GetEnvironmentVariable("EINVOICE_DATA")
        ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EInvoice");

    public static string Database { get; } = Path.Combine(DataDirectory, "invoices.db");
    public static string Settings { get; } = Path.Combine(DataDirectory, "settings.json");
    public static string SpeechModel { get; } = Path.Combine(DataDirectory, "speech-model.bin");
    public static string ErrorLog { get; } = Path.Combine(DataDirectory, "error.log");
}
