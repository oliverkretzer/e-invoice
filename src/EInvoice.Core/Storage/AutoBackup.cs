using System.Globalization;

namespace EInvoice.Core;

/// <summary>Saves a backup once a day and deletes those that are no longer needed.</summary>
public class AutoBackup(string folder)
{
    public const string Extension = ".einvoice-backup";
    private const string Prefix = "Auto-Backup ";
    private const string DateFormat = "yyyy-MM-dd";
    private const int KeptDays = 7;
    private const int KeptMonths = 12;

    /// <summary>The day of the last backup, or null if there is none.</summary>
    public DateOnly? Latest => Backups().Select(b => (DateOnly?)b.Date).FirstOrDefault();

    /// <returns>True if a backup was saved, false if there already is one for today.</returns>
    public bool Run(Store store, DateOnly today)
    {
        var target = Path.Combine(folder, $"{Prefix}{today.ToString(DateFormat, CultureInfo.InvariantCulture)}{Extension}");
        if (File.Exists(target))
            return false;
        Directory.CreateDirectory(folder);
        // An interrupted backup must not look like a complete one
        var unfinished = target + ".tmp";
        try
        {
            store.Backup(unfinished);
            File.Move(unfinished, target);
        }
        catch
        {
            File.Delete(unfinished);
            throw;
        }
        DeleteOld();
        return true;
    }

    private void DeleteOld()
    {
        var backups = Backups();
        var kept = backups.Take(KeptDays)
            .Concat(backups.GroupBy(b => (b.Date.Year, b.Date.Month)).Take(KeptMonths).Select(month => month.First()))
            .ToHashSet();
        foreach (var backup in backups.Where(b => !kept.Contains(b)))
            File.Delete(backup.Path);
    }

    /// <summary>The automatic backups, newest first. Other files in the folder are ignored.</summary>
    private List<(DateOnly Date, string Path)> Backups()
    {
        if (!Directory.Exists(folder))
            return [];
        var backups = new List<(DateOnly Date, string Path)>();
        foreach (var path in Directory.GetFiles(folder, $"{Prefix}*{Extension}"))
        {
            var date = Path.GetFileName(path)[Prefix.Length..^Extension.Length];
            if (DateOnly.TryParseExact(date, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
                backups.Add((day, path));
        }
        return [.. backups.OrderByDescending(b => b.Date)];
    }
}
