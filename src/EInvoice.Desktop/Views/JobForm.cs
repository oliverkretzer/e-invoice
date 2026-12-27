using System.Windows.Controls;
using EInvoice.Core;
using EInvoice.Desktop.Controls;
using EInvoice.Desktop.Resources;

namespace EInvoice.Desktop.Views;

/// <summary>Edits a job. A new customer can be created along with it.</summary>
internal sealed class JobForm : DialogForm
{
    private static readonly string[] JobUnits = [Units.Hour, Units.Lesson];

    private readonly Job job;
    private readonly Customer newCustomer = new() { Name = Strings.NewCustomer };

    private readonly TextBox nameBox;
    private readonly ComboBox customerBox;
    private readonly TextBox customerNameBox = new();
    private readonly TextBox streetBox = new();
    private readonly TextBox zipBox = new();
    private readonly TextBox cityBox = new();
    private readonly TextBox activityBox;
    private readonly TextBox rateBox;
    private readonly ComboBox unitBox;
    private readonly CheckBox taxFreeBox;
    private readonly CheckBox closedBox;

    public JobForm(Job job, bool isNew)
    {
        this.job = job;
        var customers = App.Store.Customers();
        nameBox = new TextBox { Text = job.Name };
        customerBox = new ComboBox
        {
            ItemsSource = customers.Prepend(newCustomer).ToList(),
            DisplayMemberPath = nameof(Customer.Display),
            SelectedItem = customers.FirstOrDefault(c => c.Id == job.CustomerId) ?? (customers.Count == 0 ? newCustomer : null),
        };
        activityBox = new TextBox { Text = job.Activity };
        rateBox = new TextBox { Text = job.Rate == 0 ? "" : German.PriceNumber(job.Rate) };
        unitBox = new ComboBox
        {
            ItemsSource = new[] { Strings.UnitHour, Strings.UnitLesson },
            SelectedIndex = Math.Max(0, Array.IndexOf(JobUnits, job.Unit)),
            // Hours recorded in another unit would silently be billed incorrectly
            IsEnabled = !App.Store.TimeEntries().Any(e => e.JobId == job.Id),
        };
        taxFreeBox = new CheckBox { Content = Strings.TaxFreeTeaching, IsChecked = job.TaxFree, FontSize = 14, ToolTip = Strings.TaxFreeTeachingHint };
        closedBox = new CheckBox { Content = Strings.CloseJob, IsChecked = job.Closed, FontSize = 14 };

        var address = new DialogForm()
            .Add(Strings.CustomerName, customerNameBox)
            .Add(Strings.Street, streetBox)
            .AddPair(Strings.Zip, zipBox, 110, Strings.City, cityBox);
        customerBox.SelectionChanged += (_, _) => address.Show(IsNewCustomer);
        address.Show(IsNewCustomer);

        Add(Strings.SchoolOrProject, nameBox);
        Add(Strings.InvoiceGoesTo, customerBox);
        Add(address);
        Add(Strings.ActivityLabel, activityBox);
        AddPair(Strings.RateNet, rateBox, 150, Strings.PerUnit, unitBox);
        if (!App.Billing.Company.SmallBusiness)
            Add(taxFreeBox);
        if (!isNew)
            Add(closedBox);
    }

    private bool IsNewCustomer => customerBox.SelectedItem == newCustomer;

    /// <summary>Saves the job, or shows what is missing and returns false.</summary>
    public bool TrySave()
    {
        if (FindError(out var rate) is { } error)
        {
            Error = error;
            return false;
        }
        var customer = (Customer)customerBox.SelectedItem;
        if (IsNewCustomer)
        {
            newCustomer.Name = customerNameBox.Text.Trim();
            newCustomer.Street = streetBox.Text.Trim();
            newCustomer.Zip = zipBox.Text.Trim();
            newCustomer.City = cityBox.Text.Trim();
            App.Store.Save(newCustomer);
        }
        job.Name = nameBox.Text.Trim();
        job.Activity = activityBox.Text.Trim();
        job.CustomerId = customer.Id;
        job.Rate = rate;
        job.Unit = JobUnits[unitBox.SelectedIndex];
        job.TaxFree = taxFreeBox.IsChecked == true;
        job.Closed = closedBox.IsChecked == true;
        App.Store.Save(job);
        return true;
    }

    private string? FindError(out decimal rate)
    {
        rate = 0;
        if (IsBlank(nameBox))
            return Strings.JobNameMissing;
        if (customerBox.SelectedItem == null)
            return Strings.JobCustomerMissing;
        if (IsNewCustomer && (IsBlank(customerNameBox) || IsBlank(streetBox) || IsBlank(zipBox) || IsBlank(cityBox)))
            return Strings.NewCustomerIncomplete;
        if (IsBlank(activityBox))
            return Strings.ActivityMissing;
        if (!German.TryParseNumber(rateBox.Text, out rate) || rate <= 0)
            return Strings.RateInvalid;
        return null;
    }

    private static bool IsBlank(TextBox box) => string.IsNullOrWhiteSpace(box.Text);
}
