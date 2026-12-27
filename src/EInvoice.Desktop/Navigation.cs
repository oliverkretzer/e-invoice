namespace EInvoice.Desktop;

/// <summary>The areas in the side bar.</summary>
public enum Section { Overview, Hours, Invoices, Quotes, Series, Customers, Settings }

/// <summary>A view that has to clean up or save before another one is shown.</summary>
public interface ILeaveAware
{
    void OnLeaving();
}
