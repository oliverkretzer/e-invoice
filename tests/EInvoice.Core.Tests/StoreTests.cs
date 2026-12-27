using Microsoft.Data.Sqlite;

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

    [Fact]
    public void Data_of_a_newer_version_is_refused_and_not_changed()
    {
        var backup = Path.Combine(TempDirectory, "newer.db");
        Store.Backup(backup);
        Assert.False(Store.IsNewer(backup));
        Execute(backup, $"PRAGMA user_version={Store.SchemaVersion + 1}");
        var before = File.ReadAllBytes(backup);

        Assert.True(Store.IsNewer(backup));
        Assert.Throws<InvalidOperationException>(() => new Store(backup));
        Assert.Equal(before, File.ReadAllBytes(backup));
    }

    [Fact]
    public void Data_without_a_version_is_opened_and_gets_one()
    {
        var backup = Path.Combine(TempDirectory, "older.db");
        Billing.Issue(Draft());
        Store.Backup(backup);
        Execute(backup, "PRAGMA user_version=0");

        using (var opened = new Store(backup))
            Assert.Single(opened.Documents());

        Assert.Equal(Store.SchemaVersion, Convert.ToInt32(Execute(backup, "PRAGMA user_version")));
    }

    private static object? Execute(string path, string sql)
    {
        using var connection = new SqliteConnection($"Data Source={path};Pooling=False");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        return command.ExecuteScalar();
    }
}
