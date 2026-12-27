using EInvoice.Core.Resources;
using QuestPDF;
using QuestPDF.Fluent;
using QuestPDF.Infrastructure;

namespace EInvoice.Core;

/// <summary>Renders documents as PDF/A-3b and as preview images.</summary>
public static class PdfRenderer
{
    private const string AttachmentName = "factur-x.xml";

    static PdfRenderer() => Settings.License = LicenseType.Community;

    public static byte[] Render(BillingDocument document, Company seller) =>
        ArchivablePdf(new InvoiceLayout(document, seller));

    public static byte[] RenderReminder(BillingDocument document, Company seller, Reminder reminder) =>
        ArchivablePdf(new InvoiceLayout(document, seller, reminder));

    /// <summary>ZUGFeRD: a PDF/A-3 with the invoice embedded as factur-x.xml.</summary>
    public static byte[] RenderZugferd(BillingDocument document, Company seller)
    {
        // QuestPDF can only attach files from disk
        var directory = Directory.CreateTempSubdirectory("einvoice-");
        try
        {
            var input = Path.Combine(directory.FullName, "input.pdf");
            var attachment = Path.Combine(directory.FullName, AttachmentName);
            var output = Path.Combine(directory.FullName, "output.pdf");
            File.WriteAllBytes(input, Render(document, seller));
            File.WriteAllBytes(attachment, EInvoiceXml.Create(document, seller, OutputFormat.Zugferd));
            DocumentOperation.LoadFile(input)
                .AddAttachment(new DocumentOperation.DocumentAttachment
                {
                    Key = AttachmentName,
                    AttachmentName = AttachmentName,
                    FilePath = attachment,
                    MimeType = "text/xml",
                    Description = GermanTexts.AttachmentDescription,
                    CreationDate = DateTime.UtcNow,
                    ModificationDate = DateTime.UtcNow,
                    Relationship = DocumentOperation.DocumentAttachmentRelationship.Alternative,
                })
                .ExtendMetadata(FacturXMetadata.Xmp)
                .Save(output);
            return File.ReadAllBytes(output);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    /// <summary>One PNG image per page.</summary>
    public static List<byte[]> PreviewPages(BillingDocument document, Company seller, int dpi = 130) =>
        [.. new InvoiceLayout(document, seller).GenerateImages(new ImageGenerationSettings { RasterDpi = dpi, ImageFormat = ImageFormat.Png })];

    private static byte[] ArchivablePdf(InvoiceLayout layout) => Document.Create(layout.Compose)
        .WithMetadata(layout.GetMetadata())
        .WithSettings(new DocumentSettings { PDFA_Conformance = PDFA_Conformance.PDFA_3B, ImageRasterDpi = 300 })
        .GeneratePdf();
}
