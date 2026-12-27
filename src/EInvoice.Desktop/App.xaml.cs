using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Threading;
using EInvoice.Core;
using EInvoice.Desktop.Resources;
using EInvoice.Desktop.Speech;
using EInvoice.Desktop.Theming;
using EInvoice.Desktop.Updates;

namespace EInvoice.Desktop;

public partial class App : Application
{
    private static Mutex? singleInstance;

    public static Store Store { get; private set; } = null!;
    public static BillingService Billing { get; private set; } = null!;
    public static HoursBilling Hours { get; private set; } = null!;
    public static AppSettings Settings { get; private set; } = null!;
    public static HttpClient Http { get; } = new() { Timeout = TimeSpan.FromSeconds(90) };
    /// <summary>Set after an update so that the new version starts once this one has released its data.</summary>
    public static bool RestartOnExit { get; set; }

    public static MainWindow Shell => (MainWindow)Current.MainWindow;
    public static DateOnly Today => DateOnly.FromDateTime(DateTime.Today);

    /// <summary>Whether the last automatic backup failed.</summary>
    public static bool HasBackupFailed { get; private set; }

    /// <summary>Saves the backup of the day if it is still missing. A failure is shown on the overview.</summary>
    public static void BackUp()
    {
        try
        {
            new AutoBackup(Settings.BackupFolder).Run(Store, Today);
            HasBackupFailed = false;
        }
        catch (Exception e)
        {
            Log(e);
            HasBackupFailed = true;
        }
    }

    public static void OpenStore()
    {
        Store = new Store(AppPaths.Database);
        Billing = new BillingService(Store);
        Hours = new HoursBilling(Store, Billing);
    }

    public static void Log(Exception exception)
    {
        try
        {
            File.AppendAllText(AppPaths.ErrorLog, $"{DateTime.Now:O}\n{exception}\n\n");
        }
        catch (IOException)
        {
            // Logging must never cause an error of its own
        }
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        singleInstance = new Mutex(true, "EInvoice-" + AppPaths.DataDirectory.ToLowerInvariant().Replace('\\', '/'), out bool isFirst);
        if (!isFirst)
        {
            MessageBox.Show(Strings.AlreadyRunning, Strings.AppName);
            Shutdown();
            return;
        }
        if (e.Args is ["--transcribe", var input, var output])
        {
            TranscribeFile(input, output);
            return;
        }

        try
        {
            Directory.CreateDirectory(AppPaths.DataDirectory);
            Settings = AppSettings.Load();
            ApplyCulture(Settings.Language);
            OpenStore();
        }
        catch (Exception exception)
        {
            var message = Strings.DatabaseError.With(AppPaths.Database, exception.Message);
            MessageBox.Show(message, Strings.AppName, MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown();
            return;
        }
        DispatcherUnhandledException += OnUnhandledException;
        RegisterControlDefaults();
        Theme.Apply();
        MainWindow = new MainWindow();
        MainWindow.Show();
        Updater.CleanUp();
        Task.Run(() => ExtractedFiles.DeleteOldVersions(AppContext.BaseDirectory));
    }

    protected override void OnExit(ExitEventArgs e)
    {
        Store?.Dispose();
        singleInstance?.Dispose();
        base.OnExit(e);
        if (RestartOnExit)
            Process.Start(Environment.ProcessPath!);
    }

    /// <summary>Numbers and dates are always German like the invoices; the texts of the app follow the UI language.</summary>
    private static void ApplyCulture(string? language)
    {
        var uiLanguage = language ?? CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        var uiCulture = uiLanguage == "de" ? German.Culture : CultureInfo.GetCultureInfo("en-GB");
        CultureInfo.CurrentCulture = CultureInfo.DefaultThreadCurrentCulture = German.Culture;
        CultureInfo.CurrentUICulture = CultureInfo.DefaultThreadCurrentUICulture = uiCulture;
        FrameworkElement.LanguageProperty.OverrideMetadata(
            typeof(FrameworkElement), new FrameworkPropertyMetadata(XmlLanguage.GetLanguage(uiCulture.Name)));
    }

    /// <summary>Adjusts standard controls once they are loaded, because styles would replace the Fluent theme.</summary>
    private static void RegisterControlDefaults()
    {
        OnLoaded<HeaderedContentControl>(Accessibility.NameField);
        OnLoaded<ComboBox>(box =>
        {
            box.FontSize = 14;
            box.MinHeight = box.Height = 36;
        });
        OnLoaded<TextBox>(box =>
        {
            if (!box.AcceptsReturn)
                box.VerticalContentAlignment = VerticalAlignment.Center;
        });

        static void OnLoaded<T>(Action<T> action) where T : FrameworkElement => EventManager.RegisterClassHandler(
            typeof(T), FrameworkElement.LoadedEvent, new RoutedEventHandler((sender, _) => action((T)sender)));
    }

    /// <summary>
    /// Checks speech recognition without a microphone: <c>--transcribe input.wav output.txt</c>.
    /// The input has to be a WAV file with 16 kHz, 16 bit, mono.
    /// </summary>
    private async void TranscribeFile(string input, string output)
    {
        string result;
        try
        {
            if (!SpeechModel.IsInstalled)
            {
                Directory.CreateDirectory(AppPaths.DataDirectory);
                await SpeechModel.DownloadAsync(new Progress<double>(), CancellationToken.None);
            }
            using var dictation = new Dictation();
            var start = DateTime.Now;
            var text = await dictation.TranscribeAsync(WavFile.ReadSamples(input), []);
            result = $"{text}\n{(DateTime.Now - start).TotalSeconds:0.0} s";
        }
        catch (Exception exception)
        {
            result = exception.ToString();
        }
        File.WriteAllText(output, result);
        Shutdown();
    }

    private void OnUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        e.Handled = true;
        Log(e.Exception);
        bool isExpected = e.Exception is InvalidOperationException or InvalidDocumentException or IOException or UnauthorizedAccessException;
        if (isExpected && MainWindow is MainWindow shell)
            shell.Toast(e.Exception.Message);
        else
            MessageBox.Show(Strings.UnexpectedError.With(e.Exception.Message, AppPaths.ErrorLog), Strings.AppName, MessageBoxButton.OK, MessageBoxImage.Error);
    }
}
