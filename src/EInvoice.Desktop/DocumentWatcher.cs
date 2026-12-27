using System.Collections.Specialized;
using System.ComponentModel;
using System.Windows.Threading;
using EInvoice.Core;

namespace EInvoice.Desktop;

/// <summary>Reports every change to a document, its customer and its lines, and once more after a short pause.</summary>
public sealed class DocumentWatcher
{
    private readonly BillingDocument document;
    private readonly Action changed;
    private readonly Action settled;
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(250) };
    private Customer buyer;
    private List<DocumentLine> lines = [];

    /// <param name="document">The document to watch.</param>
    /// <param name="changed">Called immediately after each change.</param>
    /// <param name="settled">Called when no further change has followed for a moment.</param>
    public DocumentWatcher(BillingDocument document, Action changed, Action settled)
    {
        this.document = document;
        this.changed = changed;
        this.settled = settled;
        buyer = document.Buyer;
        document.PropertyChanged += OnDocumentChanged;
        buyer.PropertyChanged += OnChanged;
        document.Lines.CollectionChanged += OnLinesChanged;
        WatchLines(document.Lines);
        timer.Tick += (_, _) => Flush();
    }

    /// <summary>Stops watching. A pending change is still reported.</summary>
    public void Stop()
    {
        Flush();
        document.PropertyChanged -= OnDocumentChanged;
        buyer.PropertyChanged -= OnChanged;
        document.Lines.CollectionChanged -= OnLinesChanged;
        WatchLines([]);
    }

    private void Flush()
    {
        if (!timer.IsEnabled)
            return;
        timer.Stop();
        settled();
    }

    private void WatchLines(IEnumerable<DocumentLine> current)
    {
        foreach (var line in lines)
            line.PropertyChanged -= OnChanged;
        lines = [.. current];
        foreach (var line in lines)
            line.PropertyChanged += OnChanged;
    }

    private void OnDocumentChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(BillingDocument.Buyer))
        {
            buyer.PropertyChanged -= OnChanged;
            buyer = document.Buyer;
            buyer.PropertyChanged += OnChanged;
        }
        OnChanged(sender, e);
    }

    private void OnLinesChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        WatchLines(document.Lines);
        OnChanged(sender, e);
    }

    private void OnChanged(object? sender, EventArgs e)
    {
        changed();
        timer.Stop();
        timer.Start();
    }
}
