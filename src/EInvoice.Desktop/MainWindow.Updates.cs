using System.IO;
using System.Net.Http;
using System.Windows;
using EInvoice.Core;
using EInvoice.Desktop.Resources;
using EInvoice.Desktop.Updates;

namespace EInvoice.Desktop;

/// <summary>
/// Offers new versions in the side bar: the first click downloads, the second one installs.
/// There is deliberately no dialog after the download, because it could take a key press meant for another field.
/// </summary>
public partial class MainWindow
{
    private Release? availableRelease;
    private bool isUpdateDownloaded;

    /// <summary>Looks for a new version and shows the update button if there is one.</summary>
    /// <returns>True if there is a new version.</returns>
    /// <exception cref="HttpRequestException">GitHub cannot be reached.</exception>
    public async Task<bool> CheckForUpdateAsync()
    {
        // Keep a download that is running or finished
        if (isUpdateDownloaded || !UpdateButton.IsEnabled)
            return true;
        availableRelease = await Updater.CheckAsync();
        ShowUpdateButton();
        return availableRelease != null;
    }

    /// <summary>Being offline is normal, so a failed check on startup is not reported.</summary>
    private async void CheckForUpdateOnStartup()
    {
        if (!Updater.IsSupported || !App.Settings.CheckForUpdates)
            return;
        try
        {
            await CheckForUpdateAsync();
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
        {
            App.Log(e);
        }
    }

    private void ShowUpdateButton()
    {
        UpdateButton.Show(availableRelease != null);
        UpdateButton.Content = isUpdateDownloaded ? Strings.InstallUpdate : Strings.UpdateTo.With(availableRelease?.Version);
        UpdateButton.ToolTip = isUpdateDownloaded ? Strings.InstallUpdateHint : null;
        UpdateButton.SetResourceReference(StyleProperty, isUpdateDownloaded ? "Primary" : "Quiet");
    }

    private async void OnUpdate(object sender, RoutedEventArgs e)
    {
        if (availableRelease is not { } release)
            return;
        UpdateButton.IsEnabled = false;
        try
        {
            if (isUpdateDownloaded)
                InstallUpdate();
            else
                await DownloadUpdateAsync(release);
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException or InvalidDataException or UnauthorizedAccessException or TaskCanceledException)
        {
            App.Log(exception);
            isUpdateDownloaded = false;
            Toast(Strings.UpdateFailed);
        }
        finally
        {
            UpdateButton.IsEnabled = true;
            ShowUpdateButton();
        }
    }

    private async Task DownloadUpdateAsync(Release release)
    {
        var progress = new Progress<double>(share =>
        {
            if (!UpdateButton.IsEnabled)
                UpdateButton.Content = Strings.DownloadingUpdate.With($"{share:P0}");
        });
        await Updater.DownloadAsync(release, progress);
        isUpdateDownloaded = true;
    }

    private void InstallUpdate()
    {
        Updater.Install();
        App.RestartOnExit = true;
        Close();
    }
}
