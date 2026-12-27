using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using EInvoice.Core;
using EInvoice.Desktop.Resources;
using EInvoice.Desktop.Theming;
using EInvoice.Desktop.Views;

namespace EInvoice.Desktop;

/// <summary>The app shell: side bar, current view, dialogs and toasts.</summary>
public partial class MainWindow : Window
{
    private const double SideBarWidth = 232;

    private record NavigationItem(Section Section, string Name, string Icon, Func<UserControl> CreateView);

    private readonly NavigationItem[] navigationItems =
    [
        new(Section.Overview, Strings.Overview, "\uE80F", CreateOverview),
        new(Section.Hours, Strings.Hours, "\uE823", () => new HoursView()),
        new(Section.Invoices, Strings.Invoices, "\uE8A5", () => new DocumentsView(DocumentKind.Invoice)),
        new(Section.Quotes, Strings.Quotes, "\uE8F2", () => new DocumentsView(DocumentKind.Quote)),
        new(Section.Series, Strings.Series, "\uE8EE", () => new SeriesView()),
        new(Section.Customers, Strings.Customers, "\uE716", () => new CustomersView()),
        new(Section.Settings, Strings.Settings, "\uE713", () => new SettingsView(isFirstRun: false)),
    ];
    private readonly DispatcherTimer toastTimer = new() { Interval = TimeSpan.FromSeconds(6) };
    private Action? toastAction;
    private TaskCompletionSource<bool>? dialog;
    private bool isMarking;

    public MainWindow()
    {
        InitializeComponent();
        Navigation.ItemsSource = navigationItems;
        SourceInitialized += (_, _) => Theme.ApplyTitleBar(this);
        toastTimer.Tick += (_, _) => HideToast();
        Closing += (_, _) => LeaveCurrentView();
        PreviewKeyDown += OnShortcut;
        Start();
        CheckForUpdateOnStartup();
    }

    /// <summary>Shows the overview, or the setup wizard as long as the company data is incomplete.</summary>
    public void Start()
    {
        bool isReady = App.Store.LoadCompany() is { } company && Validator.Company(company).Count == 0;
        SideBar.Show(isReady);
        Main.ColumnDefinitions[0].Width = new GridLength(isReady ? SideBarWidth : 0);
        if (!isReady)
        {
            Host.Content = new SettingsView(isFirstRun: true);
            return;
        }
        RefreshCompany();
        int created = App.Billing.RunSeries().Count;
        Go(Section.Overview);
        if (created > 0)
            Toast(created == 1 ? Strings.SeriesDraftCreated : Strings.SeriesDraftsCreated.With(created));
    }

    public void RefreshCompany()
    {
        var company = App.Billing.Company;
        CompanyName.Text = company.Name;
        Logo.Source = company.Logo == null ? null : Images.Load(company.Logo);
        Logo.Show(company.Logo != null);
    }

    public void Go(Section section)
    {
        Mark(section);
        ShowView(navigationItems.First(i => i.Section == section).CreateView());
    }

    public void ShowArticles()
    {
        Mark(Section.Settings);
        ShowView(new ArticlesView());
    }

    public void Edit(BillingDocument draft)
    {
        Mark(SectionOf(draft));
        ShowView(new EditorView(draft));
    }

    public void EditTemplate(Series series)
    {
        Mark(Section.Series);
        ShowView(new EditorView(series.Template, series));
    }

    /// <summary>Opens drafts in the editor and issued documents in the detail view.</summary>
    public void Open(BillingDocument document)
    {
        document = App.Store.Document(document.Id) ?? document;
        if (!document.IsLocked)
        {
            Edit(document);
            return;
        }
        Mark(SectionOf(document));
        ShowView(new DetailView(document));
    }

    public static Section SectionOf(BillingDocument document) =>
        document.Kind == DocumentKind.Quote ? Section.Quotes : Section.Invoices;

    /// <summary>Shows a short message, optionally with a button.</summary>
    public void Toast(string text, string? actionLabel = null, Action? action = null)
    {
        ToastText.Text = text;
        ToastAction.Content = actionLabel;
        ToastAction.Show(actionLabel != null);
        toastAction = action;
        ToastBox.Show(true);
        toastTimer.Stop();
        toastTimer.Start();
    }

    /// <summary>Shows a dialog and waits for the answer.</summary>
    /// <param name="title">The question or heading.</param>
    /// <param name="body">A text, or an element such as a <see cref="Controls.DialogForm"/>.</param>
    /// <param name="confirm">Label of the button that confirms.</param>
    /// <param name="showCancel">Whether the dialog can be cancelled with a button.</param>
    /// <param name="cancel">Label of the cancel button if it is not "Cancel".</param>
    /// <param name="isDanger">Marks actions that delete or cancel something.</param>
    /// <returns>True if the user confirmed.</returns>
    public Task<bool> AskAsync(string title, object body, string confirm, bool showCancel = true, string? cancel = null, bool isDanger = false)
    {
        dialog?.TrySetResult(false);
        dialog = new();
        DialogTitle.Text = title;
        DialogBody.Content = body is string text ? new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, LineHeight = 21 } : body;
        ConfirmButton.Content = confirm;
        ConfirmButton.SetResourceReference(BackgroundProperty, isDanger ? "Bad" : "Accent");
        ConfirmButton.SetResourceReference(ForegroundProperty, isDanger ? "Solid" : "OnAccent");
        CancelButton.Content = cancel ?? Strings.Cancel;
        CancelButton.Show(showCancel);
        DialogLayer.Show(true);
        Main.IsEnabled = false;
        Dispatcher.BeginInvoke(() =>
        {
            if (body is string)
                ConfirmButton.Focus();
            else
                DialogBody.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
        });
        return dialog.Task;
    }

    private void CloseDialog(bool confirmed)
    {
        ConfirmButton.Focus(); // Commits the input of the field that had the focus
        DialogLayer.Show(false);
        Main.IsEnabled = true;
        var closing = dialog;
        dialog = null;
        closing?.TrySetResult(confirmed);
    }

    /// <summary>The app may stay open for days, so the backup is not only checked on startup.</summary>
    private static OverviewView CreateOverview()
    {
        App.BackUp();
        return new OverviewView();
    }

    private void HideToast()
    {
        toastTimer.Stop();
        ToastBox.Show(false);
    }

    private void Mark(Section section)
    {
        isMarking = true;
        Navigation.SelectedItem = navigationItems.First(i => i.Section == section);
        isMarking = false;
    }

    private void ShowView(UserControl view)
    {
        LeaveCurrentView();
        Host.Content = view;
    }

    private void LeaveCurrentView() => (Host.Content as ILeaveAware)?.OnLeaving();

    private void OnShortcut(object sender, KeyEventArgs e)
    {
        if (DialogLayer.IsVisible)
        {
            if (e.Key != Key.Escape)
                return;
            CloseDialog(false);
        }
        else if (e.Key == Key.N && Keyboard.Modifiers == ModifierKeys.Control && SideBar.IsVisible)
        {
            OnNewInvoice(this, e);
        }
        else
        {
            return;
        }
        e.Handled = true;
    }

    private void OnNavigate(object sender, SelectionChangedEventArgs e)
    {
        if (!isMarking && Navigation.SelectedItem is NavigationItem item)
            ShowView(item.CreateView());
    }

    /// <summary>A click on the area that is already selected leads back to its list, e.g. from an open invoice.</summary>
    private void OnNavigateAgain(object sender, MouseButtonEventArgs e)
    {
        if (ItemsControl.ContainerFromElement(Navigation, (DependencyObject)e.OriginalSource) is ListBoxItem { IsSelected: true, DataContext: NavigationItem item })
            ShowView(item.CreateView());
    }

    private void OnNewInvoice(object sender, RoutedEventArgs e) => Edit(App.Billing.New(DocumentKind.Invoice));

    private void OnToastAction(object sender, RoutedEventArgs e)
    {
        HideToast();
        toastAction?.Invoke();
    }

    private void OnConfirm(object sender, RoutedEventArgs e) => CloseDialog(true);

    private void OnCancel(object sender, RoutedEventArgs e) => CloseDialog(false);
}
