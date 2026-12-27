namespace EInvoice.Core.Tests;

public class StoreTests : StoreTestBase
{
    [Fact]
    public void Backups_contain_all_data()
    {
        Billing.Issue(Draft());
        var backup = Path.Combine(TempDirectory, "backup.db");

        Store.Backup(backup);

        Assert.True(Store.IsBackup(backup));
        using var restored = new Store(backup);
        Assert.Single(restored.Documents());
    }

    [Fact]
    public void Other_files_are_not_accepted_as_backups()
    {
        var file = Path.Combine(TempDirectory, "notes.txt");
        File.WriteAllText(file, "This is not a database.");
        Assert.False(Store.IsBackup(file));
    }

    [Fact]
    public void A_failed_transaction_leaves_no_trace()
    {
        Assert.Throws<InvalidOperationException>(() => Store.InTransaction(() =>
        {
            Store.Save(TestData.Buyer());
            throw new InvalidOperationException();
        }));
        Assert.Empty(Store.Customers());
    }
}
