using System.Windows;
using System.Windows.Controls;
using EInvoice.Core;
using EInvoice.Desktop.Resources;

namespace EInvoice.Desktop.Views;

public partial class CustomersView : UserControl
{
    public CustomersView()
    {
        InitializeComponent();
        Country.ItemsSource = Countries.All;
        Fill();
    }

    private Customer Current => (Customer)Form.DataContext;

    private void Fill(Guid? select = null)
    {
        var customers = App.Store.Customers();
        var hits = customers.Where(c => c.Matches(Search.Text.Trim())).ToList();
        List.ItemsSource = hits;
        List.SelectedItem = hits.FirstOrDefault(c => c.Id == select);
        Empty.Show(hits.Count == 0);
        Empty.Text = customers.Count > 0 ? Strings.NoCustomerFound : Strings.NoCustomersYet;
    }

    /// <summary>Edits a copy, so that nothing changes until it is saved.</summary>
    private void Edit(Customer customer)
    {
        Form.DataContext = customer;
        Form.Show(true);
    }

    private bool TrySave()
    {
        if (string.IsNullOrWhiteSpace(Current.Name))
        {
            App.Shell.Toast(Strings.CustomerNameMissing);
            return false;
        }
        App.Billing.SaveCustomer(Current);
        return true;
    }

    private void OnSearch(object sender, TextChangedEventArgs e) => Fill();

    private void OnSelected(object sender, SelectionChangedEventArgs e)
    {
        if (List.SelectedItem is Customer customer)
            Edit(Json.Clone(customer));
    }

    private void OnNew(object sender, RoutedEventArgs e)
    {
        List.SelectedItem = null;
        Edit(new Customer());
        Dispatcher.BeginInvoke(NameBox.Focus);
    }

    private void OnSave(object sender, RoutedEventArgs e)
    {
        if (!TrySave())
            return;
        Fill(Current.Id);
        App.Shell.Toast(Strings.CustomerSaved);
    }

    private void OnWriteInvoice(object sender, RoutedEventArgs e)
    {
        if (!TrySave())
            return;
        var draft = App.Billing.New(DocumentKind.Invoice);
        draft.Buyer = Json.Clone(Current);
        App.Shell.Edit(draft);
    }

    private async void OnDelete(object sender, RoutedEventArgs e)
    {
        if (!await App.Shell.AskAsync(Strings.DeleteNamed.With(Current.Name), Strings.DeleteCustomerHint, Strings.Delete, isDanger: true))
            return;
        App.Store.Delete(Current);
        Form.Show(false);
        Fill();
    }
}
