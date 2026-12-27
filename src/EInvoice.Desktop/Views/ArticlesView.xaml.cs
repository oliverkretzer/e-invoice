using System.Windows;
using System.Windows.Controls;
using EInvoice.Core;
using EInvoice.Desktop.Resources;

namespace EInvoice.Desktop.Views;

public partial class ArticlesView : UserControl
{
    public ArticlesView()
    {
        InitializeComponent();
        VatField.Show(!App.Billing.Company.SmallBusiness);
        Fill();
    }

    private Article Current => (Article)Form.DataContext;

    private void Fill(Guid? select = null)
    {
        var articles = App.Store.Articles();
        List.ItemsSource = articles;
        List.SelectedItem = articles.FirstOrDefault(a => a.Id == select);
        Empty.Show(articles.Count == 0);
    }

    /// <summary>Edits a copy, so that nothing changes until it is saved.</summary>
    private void Edit(Article article)
    {
        Form.DataContext = article;
        Form.Show(true);
    }

    private void OnSelected(object sender, SelectionChangedEventArgs e)
    {
        if (List.SelectedItem is Article article)
            Edit(Json.Clone(article));
    }

    private void OnNew(object sender, RoutedEventArgs e)
    {
        List.SelectedItem = null;
        Edit(new Article());
        Dispatcher.BeginInvoke(NameBox.Focus);
    }

    private void OnSave(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(Current.Name))
        {
            App.Shell.Toast(Strings.ArticleNameMissing);
            return;
        }
        App.Store.Save(Current);
        Fill(Current.Id);
        App.Shell.Toast(Strings.ArticleSaved);
    }

    private async void OnDelete(object sender, RoutedEventArgs e)
    {
        if (!await App.Shell.AskAsync(Strings.DeleteNamed.With(Current.Name), Strings.DeleteArticleHint, Strings.Delete, isDanger: true))
            return;
        App.Store.Delete(Current);
        Form.Show(false);
        Fill();
    }
}
