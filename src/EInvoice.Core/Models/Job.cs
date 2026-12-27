using CommunityToolkit.Mvvm.ComponentModel;

namespace EInvoice.Core;

/// <summary>Something hours are tracked for, e.g. a school or a software project. A customer can have several jobs.</summary>
public partial class Job : ObservableObject
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CustomerId { get; set; }
    [ObservableProperty] private string name = "";
    /// <summary>Type of service as printed on the invoice, e.g. "Unterricht". Mandatory under § 14 UStG.</summary>
    [ObservableProperty] private string activity = "";
    /// <summary>Net price per unit. Applies to all hours that have not been billed yet.</summary>
    [ObservableProperty] private decimal rate;
    /// <summary><see cref="Units.Hour"/> or <see cref="Units.Lesson"/>.</summary>
    [ObservableProperty] private string unit = Units.Hour;
    /// <summary>Teaching that is VAT-exempt under § 4 No. 21 UStG.</summary>
    [ObservableProperty] private bool taxFree;
    [ObservableProperty] private bool closed;

    /// <summary>"Job, activity". Tells jobs apart that are for the same school or project.</summary>
    public string Label() => string.Join(", ", new[] { Name.Trim(), Activity.Trim() }.Where(t => t != "").Distinct(StringComparer.CurrentCultureIgnoreCase));

    /// <summary>"Activity: job". If the job is named after the customer, the activity alone is enough.</summary>
    public string LineName(string customerName)
    {
        var activityName = Activity.Trim();
        if (activityName == "")
            return Name;
        bool namedAfterCustomer = string.Equals(Name.Trim(), customerName.Trim(), StringComparison.CurrentCultureIgnoreCase);
        return namedAfterCustomer ? activityName : $"{activityName}: {Name.Trim()}";
    }
}
