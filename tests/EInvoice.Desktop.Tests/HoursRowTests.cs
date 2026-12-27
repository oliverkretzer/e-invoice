using EInvoice.Core;
using EInvoice.Desktop.Views;

namespace EInvoice.Desktop.Tests;

public class HoursRowTests
{
    private readonly Job job = new() { Name = "Gymnasium Nord", Activity = "Förderkurs", Rate = 40 };

    [Fact]
    public void The_job_selection_shows_the_activity()
    {
        Assert.Equal("Gymnasium Nord, Förderkurs (Stadt Köln)", new JobRow(job, "Stadt Köln").Title);
        Assert.Equal("Gymnasium Nord, Förderkurs", new JobRow(job, "Gymnasium Nord").Title);
    }

    [Fact]
    public void An_entry_shows_the_activity_before_time_and_note()
    {
        var entry = new TimeEntry { Span = "8:00–9:30", Note = "Klasse 7" };

        Assert.Equal("Förderkurs, 8:00–9:30, Klasse 7", new HourRow(entry, job, null).Text);
        Assert.False(new HourRow(new TimeEntry(), null, null).HasText);
    }
}
