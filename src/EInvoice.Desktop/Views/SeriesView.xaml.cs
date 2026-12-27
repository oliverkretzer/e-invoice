using System.Windows;
using System.Windows.Controls;
using EInvoice.Core;
using EInvoice.Desktop.Controls;
using EInvoice.Desktop.Resources;

namespace EInvoice.Desktop.Views;

public record SeriesRow(Series Series)
{
    public string Title => Series.Name;
    public string ToggleLabel => Series.Active ? Strings.Pause : Strings.Resume;
    public string Amount => German.Euro(TaxRules.Calculate(Series.Template, App.Billing.Company).Gross);
    public string Text => TextFormat.JoinFilled(", ",
        Series.Template.Buyer.Name,
        Choices.Intervals.First(i => i.Key == Series.IntervalMonths).Value,
        State,
        Series.End is { } end ? Strings.SeriesEndsOn.With(German.Date(end)) : "");

    private string State
    {
        get
        {
            if (!Series.Active)
                return Strings.SeriesPaused;
            return Series.HasEnded ? Strings.SeriesEnded : Strings.SeriesNext.With(German.Date(Series.Next));
        }
    }
}

public partial class SeriesView : UserControl
{
    public SeriesView()
    {
        InitializeComponent();
        Fill();
    }

    /// <summary>Asks for the schedule and creates a series with the given document as its template.</summary>
    public static async Task CreateFromAsync(BillingDocument document)
    {
        var name = new TextBox { Text = document.Title != "" ? document.Title : document.Buyer.Name };
        var interval = new ComboBox { ItemsSource = Choices.Intervals, SelectedValuePath = "Key", DisplayMemberPath = "Value", SelectedIndex = 0 };
        var start = new DateBox { Value = App.Today.AddMonths(1) };
        var end = new DateBox();
        var form = new DialogForm()
            .Add(Strings.SeriesName, name)
            .Add(Strings.Interval, interval)
            .Add(Strings.FirstInvoiceOn, start)
            .Add(Strings.EndsOnOptional, end);
        if (!await App.Shell.AskAsync(Strings.CreateSeries, form, Strings.CreateSeries))
            return;

        App.Store.Save(new Series
        {
            Name = string.IsNullOrWhiteSpace(name.Text) ? Strings.SeriesDefaultName : name.Text.Trim(),
            IntervalMonths = (int)interval.SelectedValue,
            Start = start.Value ?? App.Today,
            End = end.Value,
            Template = CreateTemplate(document),
        });
        App.Billing.RunSeries();
        App.Shell.Go(Section.Series);
        App.Shell.Toast(Strings.SeriesCreated);
    }

    private static BillingDocument CreateTemplate(BillingDocument document)
    {
        var template = Json.Clone(document);
        template.Id = Guid.NewGuid();
        template.Status = DocumentStatus.Draft;
        template.Number = null;
        template.Seller = null;
        template.PaidOn = null;
        template.Reminders = [];
        template.ServiceTo = null;
        template.CancelledByNumber = null;
        return template;
    }

    private void Fill()
    {
        List.ItemsSource = App.Billing.AllSeries().Select(s => new SeriesRow(s)).ToList();
        Empty.Show(List.Items.Count == 0);
    }

    private void OnEdit(object sender, RoutedEventArgs e) => App.Shell.EditTemplate(sender.Item<SeriesRow>().Series);

    private void OnToggle(object sender, RoutedEventArgs e)
    {
        var series = sender.Item<SeriesRow>().Series;
        series.Active = !series.Active;
        // Do not make up for the invoices of the pause when resuming
        while (series.Active && series.Next < App.Today)
            series.Created++;
        App.Store.Save(series);
        Fill();
    }

    private async void OnDelete(object sender, RoutedEventArgs e)
    {
        var series = sender.Item<SeriesRow>().Series;
        if (!await App.Shell.AskAsync(Strings.DeleteSeriesQuestion.With(series.Name), Strings.DeleteSeriesHint, Strings.Delete, isDanger: true))
            return;
        App.Store.Delete(series);
        Fill();
    }
}
