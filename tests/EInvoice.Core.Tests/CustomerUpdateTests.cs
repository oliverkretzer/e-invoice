namespace EInvoice.Core.Tests;

/// <summary>Customers, drafts and templates have to stay in step.</summary>
public class CustomerUpdateTests : StoreTestBase
{
    [Fact]
    public void Changing_a_customer_updates_open_drafts()
    {
        var draft = SaveDraftForSavedCustomer();
        var customer = Store.Customers().Single();
        customer.Street = "Neue Straße 9";
        customer.Name = "Schmidt Backwaren GmbH";
        Billing.SaveCustomer(customer);

        var issued = Billing.Issue(Store.Document(draft.Id)!).Document;

        Assert.Equal("Neue Straße 9", issued.Buyer.Street);
        var saved = Store.Customers().Single();
        Assert.Equal(("Schmidt Backwaren GmbH", "Neue Straße 9"), (saved.Name, saved.Street));
    }

    [Fact]
    public void Changing_a_customer_keeps_what_was_changed_in_the_draft()
    {
        var draft = SaveDraftForSavedCustomer();
        draft.Buyer.ContactPerson = "Buchhaltung";
        Store.Save(draft);
        var customer = Store.Customers().Single();
        customer.ContactPerson = "Eva Schmidt";
        customer.City = "Köln";
        Billing.SaveCustomer(customer);

        var buyer = Store.Document(draft.Id)!.Buyer;

        Assert.Equal(("Buchhaltung", "Köln"), (buyer.ContactPerson, buyer.City));
    }

    [Fact]
    public void Changing_a_customer_leaves_issued_invoices_alone()
    {
        var issued = Billing.Issue(Draft()).Document;
        var customer = Store.Customers().Single();
        customer.City = "Köln";

        Billing.SaveCustomer(customer);

        Assert.Equal("Bonn", Store.Document(issued.Id)!.Buyer.City);
    }

    [Fact]
    public void Issuing_with_a_changed_address_updates_other_drafts()
    {
        var other = SaveDraftForSavedCustomer();
        var draft = Billing.CopyAs(other, DocumentKind.Invoice);
        draft.Buyer.City = "Köln";

        Billing.Issue(draft);

        Assert.Equal("Köln", Store.Document(other.Id)!.Buyer.City);
    }

    [Fact]
    public void A_replaced_name_in_a_template_creates_a_new_customer()
    {
        var series = SaveSeriesForSavedCustomer();
        series.Template.Buyer.Name = "Café Lindenhof";
        Billing.SaveTemplate(series);

        Assert.Equal("Café Lindenhof", Assert.Single(Billing.RunSeries()).Buyer.Name);
        Assert.Equal(["Bäckerei Schmidt GmbH", "Café Lindenhof"], Store.Customers().Select(c => c.Name));
    }

    [Fact]
    public void Changed_customer_details_in_a_template_are_used()
    {
        var series = SaveSeriesForSavedCustomer();
        series.Template.Buyer.City = "Köln";
        Billing.SaveTemplate(series);

        Assert.Equal("Köln", Assert.Single(Billing.RunSeries()).Buyer.City);
    }

    [Fact]
    public void Templates_show_the_current_customer()
    {
        SaveSeriesForSavedCustomer();
        var customer = Store.Customers().Single();
        customer.City = "Köln";
        Billing.SaveCustomer(customer);

        var series = Billing.AllSeries().Single();
        Billing.SaveTemplate(series);

        Assert.Equal("Köln", series.Template.Buyer.City);
        Assert.Equal("Köln", Store.Customers().Single().City);
    }

    [Fact]
    public void A_template_without_a_customer_can_be_saved()
    {
        Billing.SaveTemplate(new Series { Name = "Wartung" });

        Assert.Empty(Store.Customers());
        Assert.Single(Billing.AllSeries());
    }

    private BillingDocument SaveDraftForSavedCustomer()
    {
        var draft = Draft();
        Store.Save(draft.Buyer);
        Store.Save(draft);
        return draft;
    }

    private Series SaveSeriesForSavedCustomer()
    {
        var template = Draft();
        Store.Save(template.Buyer);
        var series = new Series { Name = "Wartung", Start = Today, Template = template };
        Store.Save(series);
        return series;
    }
}
