namespace EInvoice.Core.Tests;

public class AutoBackupTests : StoreTestBase
{
    private string Folder => Path.Combine(TempDirectory, "Backup");
    private AutoBackup Backup => new(Folder);
    private string[] Names => [.. Directory.GetFiles(Folder).Select(Path.GetFileName).Order()!];

    [Fact]
    public void Saves_once_a_day()
    {
        Billing.Issue(Draft());

        Assert.Null(Backup.Latest);
        Assert.True(Backup.Run(Store, Today));
        Assert.False(Backup.Run(Store, Today));

        Assert.Equal(["Auto-Backup 2026-12-27.einvoice-backup"], Names);
        Assert.Equal(Today, Backup.Latest);
        using var restored = new Store(Path.Combine(Folder, Names[0]));
        Assert.Single(restored.Documents());
    }

    [Fact]
    public void Keeps_seven_days_and_one_backup_per_month()
    {
        for (var day = new DateOnly(2025, 6, 1); day <= Today; day = day.AddDays(1))
            Create($"Auto-Backup {day:yyyy-MM-dd}.einvoice-backup");

        Backup.Run(Store, Today.AddDays(1));

        // 22 to 28 December, and the last day of January to November
        Assert.Equal(7 + 11, Names.Length);
        Assert.Contains("Auto-Backup 2026-12-22.einvoice-backup", Names);
        Assert.DoesNotContain("Auto-Backup 2026-12-21.einvoice-backup", Names);
        Assert.Contains("Auto-Backup 2026-02-28.einvoice-backup", Names);
        Assert.DoesNotContain("Auto-Backup 2025-12-31.einvoice-backup", Names);
    }

    [Fact]
    public void Never_deletes_other_files()
    {
        string[] others = ["Meine Rechnungen 2020-01-01.einvoice-backup", "Auto-Backup Kopie.einvoice-backup", "notes.txt"];
        foreach (var name in others)
            Create(name);
        for (int i = 1; i < 30; i++)
            Create($"Auto-Backup 2026-11-{i:00}.einvoice-backup");

        Backup.Run(Store, Today);

        Assert.All(others, name => Assert.Contains(name, Names));
    }

    [Fact]
    public void A_failed_backup_leaves_the_older_ones_alone()
    {
        Create("Auto-Backup 2026-12-26.einvoice-backup");
        Store.Dispose();

        Assert.ThrowsAny<Exception>(() => Backup.Run(Store, Today));

        Assert.Equal(["Auto-Backup 2026-12-26.einvoice-backup"], Names);
    }

    private void Create(string name)
    {
        Directory.CreateDirectory(Folder);
        File.WriteAllText(Path.Combine(Folder, name), "");
    }
}
