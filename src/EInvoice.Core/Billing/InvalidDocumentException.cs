namespace EInvoice.Core;

public class InvalidDocumentException(IReadOnlyList<Issue> issues)
    : Exception(string.Join("\n", issues.Select(i => i.Message)))
{
    public IReadOnlyList<Issue> Issues => issues;
}
