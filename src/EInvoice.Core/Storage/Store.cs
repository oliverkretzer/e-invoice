using EInvoice.Core.Resources;
using Microsoft.Data.Sqlite;

namespace EInvoice.Core;

/// <summary>All data in a single SQLite file. Objects are stored as JSON, document numbers are unique.</summary>
public sealed class Store : IDisposable
{
    /// <summary>
    /// Increase this when older versions of the app cannot read the data or would lose a part of it when saving.
    /// 0: up to version 1.4.0, 1: new tax case, 2: order number.
    /// </summary>
    public const int SchemaVersion = 2;

    private const int FirstCustomerNumber = 10001;

    private readonly SqliteConnection connection;

    /// <exception cref="InvalidOperationException">The data was written by a newer version of the app. It stays unchanged.</exception>
    public Store(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        connection = Connect(path, SqliteOpenMode.ReadWriteCreate);
        if (VersionOf(connection) > SchemaVersion)
        {
            connection.Dispose();
            throw new InvalidOperationException(Messages.DataFromNewerVersion);
        }
        Execute($"""
            PRAGMA synchronous=FULL;
            CREATE TABLE IF NOT EXISTS items(type TEXT NOT NULL, id TEXT NOT NULL, json TEXT NOT NULL, PRIMARY KEY(type,id));
            CREATE TABLE IF NOT EXISTS docs(id TEXT PRIMARY KEY, number TEXT UNIQUE, json TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS counters(key TEXT PRIMARY KEY, next INTEGER NOT NULL);
            CREATE TABLE IF NOT EXISTS files(doc TEXT NOT NULL, name TEXT NOT NULL, created TEXT NOT NULL, data BLOB NOT NULL, PRIMARY KEY(doc,name));
            PRAGMA user_version={SchemaVersion};
            """);
    }

    public Company? LoadCompany() => Items<Company>().FirstOrDefault();
    public void Save(Company company) => SaveItem(Guid.Empty, company);

    public List<Customer> Customers() => [.. Items<Customer>().OrderBy(c => c.Name, German.Comparer)];
    public void Delete(Customer customer) => DeleteItem<Customer>(customer.Id);
    public void Save(Customer customer)
    {
        if (string.IsNullOrWhiteSpace(customer.Number))
            customer.Number = NextCustomerNumber().ToString();
        SaveItem(customer.Id, customer);
    }

    public List<Article> Articles() => [.. Items<Article>().OrderBy(a => a.Name, German.Comparer)];
    public void Save(Article article) => SaveItem(article.Id, article);
    public void Delete(Article article) => DeleteItem<Article>(article.Id);

    public List<Job> Jobs() => [.. Items<Job>().OrderBy(j => j.Name, German.Comparer).ThenBy(j => j.Activity, German.Comparer)];
    public void Save(Job job) => SaveItem(job.Id, job);

    public List<TimeEntry> TimeEntries() => [.. Items<TimeEntry>().OrderByDescending(e => e.Date).ThenByDescending(e => e.Span)];
    public void Save(TimeEntry entry) => SaveItem(entry.Id, entry);
    public void Delete(TimeEntry entry) => DeleteItem<TimeEntry>(entry.Id);

    public List<Series> AllSeries() => [.. Items<Series>().OrderBy(s => s.Next)];
    public void Save(Series series) => SaveItem(series.Id, series);
    public void Delete(Series series) => DeleteItem<Series>(series.Id);

    /// <summary>All documents, newest first. On the same day drafts come before issued documents.</summary>
    public List<BillingDocument> Documents() =>
        [.. Query<BillingDocument>("SELECT json FROM docs").OrderByDescending(d => d.IssueDate).ThenByDescending(d => d.Number ?? "~")];

    public BillingDocument? Document(Guid id) =>
        Query<BillingDocument>("SELECT json FROM docs WHERE id=$1", id.ToString()).FirstOrDefault();

    /// <summary>Saves a document. The content of issued documents must not change, only payment status and reminders.</summary>
    public void Save(BillingDocument document)
    {
        if (Document(document.Id) is { IsLocked: true } issued && Fingerprint(issued) != Fingerprint(document))
            throw new InvalidOperationException(Messages.IssuedCannotBeChanged.With(issued.Number));
        Execute(
            "INSERT INTO docs VALUES($1,$2,$3) ON CONFLICT(id) DO UPDATE SET number=excluded.number, json=excluded.json",
            document.Id.ToString(), document.Number, Json.Serialize(document));
    }

    public void Delete(BillingDocument document)
    {
        if (Document(document.Id) is { IsLocked: true, Kind: not DocumentKind.Quote })
            throw new InvalidOperationException(Messages.IssuedCannotBeDeleted);
        Execute("DELETE FROM docs WHERE id=$1", document.Id.ToString());
    }

    /// <summary>The next counter value for documents of this kind.</summary>
    public int PeekCounter(DocumentKind kind, string pattern, DateOnly date) =>
        Convert.ToInt32(Scalar("SELECT next FROM counters WHERE key=$1", CounterKey(kind, pattern, date)) ?? 1);

    public void SetCounter(DocumentKind kind, string pattern, DateOnly date, int next) =>
        Execute("INSERT INTO counters VALUES($1,$2) ON CONFLICT(key) DO UPDATE SET next=excluded.next", CounterKey(kind, pattern, date), next);

    /// <summary>Takes the next free number. Call only inside a transaction: if a later step fails, the number is released again.</summary>
    public string TakeNumber(DocumentKind kind, string pattern, DateOnly date)
    {
        int next = PeekCounter(kind, pattern, date);
        string number;
        do
            number = NumberPattern.Format(pattern, date, next++);
        while (Scalar("SELECT 1 FROM docs WHERE number=$1", number) != null);
        SetCounter(kind, pattern, date, next);
        return number;
    }

    /// <summary>Keeps the file exactly as it was issued. An existing file is never overwritten.</summary>
    public void Archive(Guid documentId, ExportFile file) =>
        Execute("INSERT OR IGNORE INTO files VALUES($1,$2,$3,$4)", documentId.ToString(), file.Name, DateTime.UtcNow.ToString("O"), file.Data);

    public byte[]? Archived(Guid documentId, string name) =>
        Scalar("SELECT data FROM files WHERE doc=$1 AND name=$2", documentId.ToString(), name) as byte[];

    public void InTransaction(Action action)
    {
        Execute("BEGIN IMMEDIATE");
        try
        {
            action();
            Execute("COMMIT");
        }
        catch
        {
            Execute("ROLLBACK");
            throw;
        }
    }

    public void Backup(string target)
    {
        File.Delete(target);
        Execute("VACUUM INTO $1", target);
    }

    public static bool IsBackup(string path)
    {
        try
        {
            using var connection = Connect(path, SqliteOpenMode.ReadOnly);
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT count(*) FROM sqlite_master WHERE name IN ('items','docs','counters','files')";
            return Convert.ToInt32(command.ExecuteScalar()) == 4;
        }
        catch (SqliteException)
        {
            return false;
        }
    }

    /// <summary>Whether a backup was written by a newer version of the app and cannot be restored by this one.</summary>
    public static bool IsNewer(string path)
    {
        using var connection = Connect(path, SqliteOpenMode.ReadOnly);
        return VersionOf(connection) > SchemaVersion;
    }

    public void Dispose() => connection.Dispose();

    private static int VersionOf(SqliteConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA user_version";
        return Convert.ToInt32(command.ExecuteScalar());
    }

    private static SqliteConnection Connect(string path, SqliteOpenMode mode)
    {
        var options = new SqliteConnectionStringBuilder { DataSource = path, Mode = mode, Pooling = false };
        var connection = new SqliteConnection(options.ToString());
        connection.Open();
        return connection;
    }

    private static string CounterKey(DocumentKind kind, string pattern, DateOnly date) =>
        $"{(kind == DocumentKind.Quote ? "quote" : "invoice")}:{NumberPattern.Scope(pattern, date)}";

    /// <summary>The content of a document without the parts that may change after it has been issued.</summary>
    private static string Fingerprint(BillingDocument document)
    {
        var copy = Json.Clone(document);
        copy.Status = DocumentStatus.Open;
        copy.PaidOn = null;
        copy.Reminders = [];
        copy.CancelledByNumber = null;
        copy.Format = OutputFormat.Pdf;
        return Json.Serialize(copy);
    }

    private int NextCustomerNumber() =>
        Customers().Select(c => int.TryParse(c.Number, out var number) ? number + 1 : 0).Append(FirstCustomerNumber).Max();

    private List<T> Items<T>() => Query<T>("SELECT json FROM items WHERE type=$1", typeof(T).Name);

    private void SaveItem<T>(Guid id, T item) => Execute(
        "INSERT INTO items VALUES($1,$2,$3) ON CONFLICT(type,id) DO UPDATE SET json=excluded.json",
        typeof(T).Name, id.ToString(), Json.Serialize(item));

    private void DeleteItem<T>(Guid id) => Execute("DELETE FROM items WHERE type=$1 AND id=$2", typeof(T).Name, id.ToString());

    private SqliteCommand Command(string sql, params object?[] args)
    {
        var command = connection.CreateCommand();
        command.CommandText = sql;
        for (int i = 0; i < args.Length; i++)
            command.Parameters.AddWithValue($"${i + 1}", args[i] ?? DBNull.Value);
        return command;
    }

    private void Execute(string sql, params object?[] args)
    {
        using var command = Command(sql, args);
        command.ExecuteNonQuery();
    }

    private object? Scalar(string sql, params object?[] args)
    {
        using var command = Command(sql, args);
        return command.ExecuteScalar();
    }

    private List<T> Query<T>(string sql, params object?[] args)
    {
        using var command = Command(sql, args);
        using var reader = command.ExecuteReader();
        var result = new List<T>();
        while (reader.Read())
            result.Add(Json.Deserialize<T>(reader.GetString(0)));
        return result;
    }
}
