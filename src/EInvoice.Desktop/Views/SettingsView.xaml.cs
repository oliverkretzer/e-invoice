using System.IO;
using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using EInvoice.Core;
using EInvoice.Desktop.Resources;
using EInvoice.Desktop.Theming;
using EInvoice.Desktop.Updates;
using Microsoft.Win32;

namespace EInvoice.Desktop.Views;

/// <summary>Settings as tabs. On the first run the same sections form a setup wizard.</summary>
public partial class SettingsView : UserControl
{
    private const string BackupExtension = "einvoice-backup";
    private const string ApiKeyUrl = "https://aistudio.google.com/apikey";

    /// <summary>The panels in the view, in this order. The last step of the wizard combines the last two.</summary>
    private enum Tab { Company, Logo, Tax, Bank, Invoices, Assistant, App }

    private static readonly string[] TabNames =
        [Strings.TabCompany, Strings.TabLogo, Strings.TabTax, Strings.TabBank, Strings.Invoices, Strings.TabAssistant, Strings.TabApp];

    private static readonly (string Name, string Question)[] WizardSteps =
    [
        (Strings.SetupCompany, Strings.SetupCompanyQuestion),
        (Strings.SetupLogo, Strings.SetupLogoQuestion),
        (Strings.SetupTax, Strings.SetupTaxQuestion),
        (Strings.SetupBank, Strings.SetupBankQuestion),
        (Strings.SetupInvoices, Strings.SetupInvoicesQuestion),
        (Strings.SetupExtras, Strings.SetupExtrasQuestion),
    ];

    private static readonly string[] SuggestedColors = [Company.DefaultAccentColor, "#0F6E63", "#8A2F4B", "#B2501B", "#5B4BA8", "#2F3742"];

    private readonly Company company = App.Billing.Company;
    private readonly bool isFirstRun;
    private readonly bool isInitialized;

    public SettingsView(bool isFirstRun)
    {
        this.isFirstRun = isFirstRun;
        InitializeComponent();
        DataContext = company;
        Heading.Text = isFirstRun ? Strings.WelcomeHeading : Strings.Settings;
        Welcome.Show(isFirstRun);
        SaveButton.Content = isFirstRun ? Strings.FinishSetup : Strings.Save;
        ColorBox.ItemsSource = SuggestedColors.Select(c => new SolidColorBrush(Theme.ParseColor(c))).ToList();
        ColorBox.SelectedIndex = Array.IndexOf(SuggestedColors, company.AccentColor);
        ThemeBox.ItemsSource = new[] { Strings.ThemeSystem, Strings.ThemeLight, Strings.ThemeDark };
        ThemeBox.SelectedIndex = (int)App.Settings.Theme;
        ModelBox.Text = App.Settings.AiModel;
        OutputFolder.Text = App.Settings.OutputFolder;
        BackupFolder.Text = App.Settings.BackupFolder;
        UpdateBox.IsChecked = App.Settings.CheckForUpdates;
        VersionText.Text = Strings.VersionLabel.With(Updater.CurrentVersion.ToString(3));
        UpdateRow.Show(!isFirstRun && Updater.IsSupported);
        NextNumberBox.Text = PeekNextNumber().ToString();
        NextNumberBox.TextChanged += (_, _) => Check();
        company.PropertyChanged += (_, _) => Check();
        ShowKeyState();
        ShowLogo();
        Check();
        if (isFirstRun)
            StartWizard();
        else
            StartTabs();
        isInitialized = true;
    }

    private bool IsLastWizardStep => Steps.SelectedIndex == WizardSteps.Length - 1;

    // ---- Tabs and wizard ----

    private void StartTabs()
    {
        Steps.ItemsSource = TabNames;
        Steps.SelectedIndex = 0;
    }

    private void StartWizard()
    {
        Frame.MaxWidth = 860;
        for (int i = 0; i < WizardSteps.Length; i++)
            ((TextBlock)((StackPanel)Sections.Children[i]).Children[0]).Text = WizardSteps[i].Question;
        // Restoring is offered in the first step, and there is nothing to back up yet
        BackupRow.Show(false);
        ArticlesRow.Show(false);
        Steps.ItemsSource = WizardSteps.Select(s => s.Name).ToList();
        Loaded += (_, _) => FocusFirstField();
        Steps.SelectedIndex = 0;
    }

    private void FocusFirstField() => Dispatcher.BeginInvoke(
        () => Sections.Children[Steps.SelectedIndex].MoveFocus(new TraversalRequest(FocusNavigationDirection.First)), DispatcherPriority.Input);

    private void OnStepChanged(object sender, SelectionChangedEventArgs e)
    {
        int step = Steps.SelectedIndex;
        if (step < 0)
            return;
        ElementExtensions.CommitFocusedField();
        for (int i = 0; i < Sections.Children.Count; i++)
            Sections.Children[i].Show(i == step || (isFirstRun && IsLastWizardStep && i > step));
        Scroll.ScrollToTop();
        if (!isFirstRun)
            return;

        RestoreLink.Show(step == 0);
        BackButton.Show(step > 0);
        NextButton.Show(!IsLastWizardStep);
        SaveButton.Show(IsLastWizardStep);
        NextButton.IsDefault = !IsLastWizardStep;
        SaveButton.IsDefault = IsLastWizardStep;
        ShowProblems([]);
        if (IsLoaded)
            FocusFirstField();
    }

    private void OnNext(object sender, RoutedEventArgs e)
    {
        ElementExtensions.CommitFocusedField();
        var problems = FindProblems().Where(p => (int)p.Tab == Steps.SelectedIndex).Select(p => p.Message).ToList();
        if (problems.Count == 0)
            Steps.SelectedIndex++;
        else
            ShowProblems(problems);
    }

    private void OnBack(object sender, RoutedEventArgs e) => Steps.SelectedIndex--;

    // ---- Checking and saving ----

    private int PeekNextNumber() => App.Store.PeekCounter(DocumentKind.Invoice, company.InvoicePattern, App.Today);

    private bool TryGetNextNumber(out int number) => int.TryParse(NextNumberBox.Text, out number) && number >= 1;

    private static Tab TabOf(Issue issue) => issue.Field switch
    {
        "TaxNumber" or "VatId" => Tab.Tax,
        "Iban" => Tab.Bank,
        "InvoicePattern" or "QuotePattern" => Tab.Invoices,
        _ => Tab.Company,
    };

    private List<(Tab Tab, string Message)> FindProblems()
    {
        var problems = Validator.Company(company).Select(i => (TabOf(i), i.Message)).ToList();
        if (!Theme.IsColor(company.AccentColor))
            problems.Add((Tab.Logo, Strings.ColorInvalid));
        if (!TryGetNextNumber(out _))
            problems.Add((Tab.Invoices, Strings.NextNumberInvalid));
        return problems;
    }

    private void Check()
    {
        var problems = FindProblems();
        // During setup the hint only appears after "Next" and disappears as soon as the step is complete
        if (!isFirstRun)
            ShowProblems([.. problems.Select(p => p.Message)]);
        else if (!problems.Any(p => (int)p.Tab == Steps.SelectedIndex))
            ShowProblems([]);

        NextNumberPreview.Text = NumberPattern.IsValid(company.InvoicePattern) && TryGetNextNumber(out var number)
            ? NumberPattern.Format(company.InvoicePattern, App.Today, number)
            : "";
    }

    private void ShowProblems(List<string> messages)
    {
        Problem.Text = messages.Count switch
        {
            0 => "",
            1 => messages[0],
            _ => Strings.AndMore.With(messages[0], messages.Count - 1),
        };
        Problem.ToolTip = messages.Count == 0 ? null : string.Join("\n", messages);
    }

    private void OnSave(object sender, RoutedEventArgs e)
    {
        ElementExtensions.CommitFocusedField();
        var problems = FindProblems();
        if (problems.Count > 0)
        {
            Steps.SelectedIndex = (int)problems.Min(p => p.Tab);
            ShowProblems([.. problems.Where(p => !isFirstRun || (int)p.Tab == Steps.SelectedIndex).Select(p => p.Message)]);
            return;
        }

        company.Name = company.Name.Trim();
        company.Iban = Bank.Clean(company.Iban);
        company.Bic = Bank.Clean(company.Bic);
        company.VatId = Validator.CleanVatId(company.VatId);
        App.Store.Save(company);
        if (TryGetNextNumber(out var next) && next != PeekNextNumber())
            App.Store.SetCounter(DocumentKind.Invoice, company.InvoicePattern, App.Today, next);
        SaveAssistantSettings();
        Theme.Apply();
        if (isFirstRun)
            App.Shell.Start();
        else
            App.Shell.RefreshCompany();
        App.Shell.Toast(isFirstRun ? Strings.SetupFinished : Strings.SettingsSaved);
    }

    // ---- Logo and color ----

    private void ShowLogo()
    {
        LogoImage.Source = company.Logo == null ? null : Images.Load(company.Logo);
        RemoveLogoButton.Show(company.Logo != null);
    }

    private void OnChooseLogo(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Title = Strings.ChooseLogo, Filter = $"{Strings.Pictures}|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif;*.tiff" };
        if (dialog.ShowDialog() != true)
            return;
        try
        {
            company.Logo = Images.ReadLogo(dialog.FileName);
            ShowLogo();
        }
        catch (Exception exception)
        {
            App.Log(exception);
            App.Shell.Toast(Strings.PictureUnreadable);
        }
    }

    private void OnRemoveLogo(object sender, RoutedEventArgs e)
    {
        company.Logo = null;
        ShowLogo();
    }

    private void OnColorSelected(object sender, SelectionChangedEventArgs e)
    {
        if (isInitialized && ColorBox.SelectedIndex >= 0)
            company.AccentColor = SuggestedColors[ColorBox.SelectedIndex];
    }

    // ---- AI assistant ----

    private void SaveAssistantSettings()
    {
        if (!string.IsNullOrWhiteSpace(KeyBox.Password))
            App.Settings.SetAiKey(KeyBox.Password);
        App.Settings.AiModel = string.IsNullOrWhiteSpace(ModelBox.Text) ? GeminiAssistant.DefaultModel : ModelBox.Text.Trim();
        App.Settings.Save();
        ShowKeyState();
    }

    /// <summary>Model and test only appear once there is a key.</summary>
    private void ShowKeyState()
    {
        bool isSaved = App.Settings.GetAiKey() != null;
        bool hasKey = isSaved || !string.IsNullOrWhiteSpace(KeyBox.Password);
        KeyField.Header = isSaved ? Strings.KeySaved : Strings.Key;
        ModelField.Show(hasKey);
        TestKeyButton.Show(hasKey);
        RemoveKeyButton.Show(isSaved);
        GetKeyButton.Show(!isSaved);
    }

    private void OnKeyChanged(object sender, RoutedEventArgs e) => ShowKeyState();

    private void OnRemoveKey(object sender, RoutedEventArgs e)
    {
        KeyBox.Clear();
        App.Settings.SetAiKey(null);
        App.Settings.Save();
        KeyState.Text = "";
        ShowKeyState();
        App.Shell.Toast(Strings.KeyRemoved);
    }

    private async void OnTestKey(object sender, RoutedEventArgs e)
    {
        SaveAssistantSettings();
        if (App.Settings.GetAiKey() is not { } key)
            return;
        KeyState.Text = Strings.TestingKey;
        try
        {
            var assistant = new GeminiAssistant(App.Http, key, App.Settings.AiModel);
            var proposal = await assistant.AskAsync(Strings.KeyTestPrompt, [], new BillingDocument(), new Company(), [], [], App.Today);
            bool isCorrect = proposal.Lines is [{ Quantity: 2, UnitPrice: 50 }];
            KeyState.Text = isCorrect ? Strings.KeyWorks : Strings.ModelUnsuitable;
        }
        catch (AssistantException exception)
        {
            KeyState.Text = exception.Message;
        }
    }

    private void OnGetKey(object sender, RoutedEventArgs e) => OutputFiles.Open(ApiKeyUrl);

    // ---- App ----

    private void OnThemeSelected(object sender, SelectionChangedEventArgs e)
    {
        if (!isInitialized)
            return;
        App.Settings.Theme = (ThemeChoice)ThemeBox.SelectedIndex;
        App.Settings.Save();
        Theme.Apply();
    }

    private void OnChooseFolder(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = Strings.ChooseOutputFolder };
        if (dialog.ShowDialog() != true)
            return;
        App.Settings.OutputFolder = OutputFolder.Text = dialog.FolderName;
        App.Settings.Save();
    }

    /// <summary>Saves a backup right away, which also shows whether the folder can be used.</summary>
    private void OnChooseBackupFolder(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = Strings.ChooseBackupFolder };
        if (dialog.ShowDialog() != true)
            return;
        App.Settings.BackupFolder = BackupFolder.Text = dialog.FolderName;
        App.Settings.Save();
        if (isFirstRun)
            return;
        App.BackUp();
        App.Shell.Toast(App.HasBackupFailed ? Strings.BackupFailed : Strings.BackupSaved);
    }

    private void OnShowArticles(object sender, RoutedEventArgs e) => App.Shell.ShowArticles();

    private void OnUpdateBoxClick(object sender, RoutedEventArgs e)
    {
        App.Settings.CheckForUpdates = UpdateBox.IsChecked == true;
        App.Settings.Save();
    }

    private async void OnCheckForUpdate(object sender, RoutedEventArgs e)
    {
        try
        {
            App.Shell.Toast(await App.Shell.CheckForUpdateAsync() ? Strings.UpdateAvailable : Strings.UpToDate);
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            App.Log(exception);
            App.Shell.Toast(Strings.UpdateCheckFailed);
        }
    }

    private void OnBackup(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog
        {
            Title = Strings.SaveBackup,
            Filter = $"{Strings.Backup}|*.{BackupExtension}",
            FileName = $"{Strings.AppName} {DateTime.Today:yyyy-MM-dd}.{BackupExtension}",
        };
        if (dialog.ShowDialog() != true)
            return;
        try
        {
            App.Store.Backup(dialog.FileName);
            App.Shell.Toast(Strings.BackupSaved);
        }
        catch (Exception exception)
        {
            App.Log(exception);
            App.Shell.Toast(Strings.BackupFailed);
        }
    }

    private async void OnRestore(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = Strings.ChooseBackup,
            Filter = $"{Strings.Backup}|*.{BackupExtension}",
        };
        if (dialog.ShowDialog() != true)
            return;
        if (!Store.IsBackup(dialog.FileName))
        {
            App.Shell.Toast(Strings.NotABackup);
            return;
        }
        if (Store.IsNewer(dialog.FileName))
        {
            App.Shell.Toast(Strings.BackupIsNewer);
            return;
        }
        if (!await App.Shell.AskAsync(Strings.RestoreQuestion, Strings.RestoreHint.With(AppPaths.DataDirectory), Strings.Restore, isDanger: true))
            return;

        App.Store.Backup(Path.Combine(AppPaths.DataDirectory, $"before-restore-{DateTime.Now:yyyyMMdd-HHmmss}.{BackupExtension}"));
        App.Store.Dispose();
        try
        {
            File.Copy(dialog.FileName, AppPaths.Database, overwrite: true);
        }
        finally
        {
            App.OpenStore();
        }
        Theme.Apply();
        App.Shell.Start();
        App.Shell.Toast(Strings.BackupRestored);
    }
}
