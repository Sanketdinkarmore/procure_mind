using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using ProcureMind.Application.Procurement;

namespace ProcureMind.Infrastructure.Documents;

/// <summary>Renders a request for quotation to a corporate PDF sent to invited vendors.</summary>
public class QuestRfqDocumentGenerator : IRfqDocumentGenerator
{
    static QuestRfqDocumentGenerator()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public Task<byte[]> GenerateAsync(RfqDocumentContext context, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var document = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(0);
                page.DefaultTextStyle(CorporateDocumentTheme.Body());

                page.Header().Element(header => CorporateDocumentTheme.ComposeHeader(
                    header,
                    "Request for Quotation",
                    $"No. {context.RfqNumber}"));

                page.Content().Padding(36).Column(column =>
                {
                    column.Spacing(14);

                    column.Item().Element(box => CorporateDocumentTheme.Panel(box, panel =>
                    {
                        panel.Column(inner =>
                        {
                            CorporateDocumentTheme.SectionTitle(inner.Item(), "Invitation to quote");

                            inner.Item().Text(
                                    "You are invited to submit a written quotation for the items listed below. "
                                    + "Please state unit prices, total price, delivery lead time, warranty, payment terms "
                                    + "and how long your quotation remains valid.")
                                .FontFamily(Fonts.Lato).FontSize(9).LineHeight(1.45f);

                            inner.Item().PaddingTop(10).Row(row =>
                            {
                                row.RelativeItem().Column(left =>
                                {
                                    CorporateDocumentTheme.LabelValue(
                                        left.Item(), "Issue date", context.IssueDate.ToString("dd MMM yyyy"));
                                    CorporateDocumentTheme.LabelValue(
                                        left.Item(), "Closing date", context.ClosingDate.ToString("dd MMM yyyy"));
                                });

                                row.RelativeItem().Column(right =>
                                {
                                    CorporateDocumentTheme.LabelValue(right.Item(), "Currency", context.CurrencyCode);
                                    CorporateDocumentTheme.LabelValue(
                                        right.Item(), "Prepared by", context.CreatedByName);
                                });
                            });

                            inner.Item().PaddingTop(4).Row(row =>
                            {
                                row.RelativeItem().Column(left =>
                                {
                                    CorporateDocumentTheme.LabelValue(
                                        left.Item(),
                                        "Source request",
                                        $"{context.RequestNumber} — {context.RequestTitle}");
                                });

                                row.RelativeItem().Column(right =>
                                {
                                    CorporateDocumentTheme.LabelValue(right.Item(), "Buyer", "ProcureMind AI");
                                });
                            });
                        });
                    }));

                    if (!string.IsNullOrWhiteSpace(context.Description))
                    {
                        column.Item().Element(box => CorporateDocumentTheme.SectionTitle(box, "Scope"));
                        column.Item()
                            .BorderLeft(3)
                            .BorderColor(CorporateDocumentTheme.Accent)
                            .PaddingLeft(10)
                            .Text(context.Description)
                            .FontFamily(Fonts.Lato).FontSize(8.5f)
                            .FontColor(CorporateDocumentTheme.Muted)
                            .LineHeight(1.4f);
                    }

                    column.Item().Element(box => CorporateDocumentTheme.SectionTitle(box, "Requested items"));
                    column.Item().Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            columns.ConstantColumn(28);
                            columns.RelativeColumn(4);
                            columns.RelativeColumn(1);
                            columns.RelativeColumn(1);
                            columns.RelativeColumn(1.5f);
                            columns.RelativeColumn(1.5f);
                        });

                        table.Header(header =>
                        {
                            foreach (var title in new[]
                                     {
                                         "#", "Description", "Qty", "Unit", "Target price", "Estimated total"
                                     })
                            {
                                header.Cell()
                                    .Background(CorporateDocumentTheme.Navy)
                                    .PaddingVertical(7)
                                    .PaddingHorizontal(6)
                                    .Text(title)
                                    .FontFamily(Fonts.Lato)
                                    .FontSize(8)
                                    .Bold()
                                    .FontColor(Colors.White);
                            }
                        });

                        var index = 1;
                        foreach (var item in context.Items)
                        {
                            var shade = index % 2 == 0 ? CorporateDocumentTheme.Surface : "#FFFFFF";

                            table.Cell().Background(shade).PaddingVertical(6).PaddingHorizontal(6)
                                .Text(index.ToString()).FontSize(8.5f)
                                .FontColor(CorporateDocumentTheme.Muted);
                            table.Cell().Background(shade).PaddingVertical(6).PaddingHorizontal(6)
                                .Text(item.Description).FontSize(9);
                            table.Cell().Background(shade).PaddingVertical(6).PaddingHorizontal(6)
                                .AlignRight().Text(item.Quantity.ToString("0.###")).FontSize(9);
                            table.Cell().Background(shade).PaddingVertical(6).PaddingHorizontal(6)
                                .Text(item.UnitOfMeasure).FontSize(9);
                            table.Cell().Background(shade).PaddingVertical(6).PaddingHorizontal(6)
                                .AlignRight().Text(item.TargetUnitPrice.ToString("N2")).FontSize(9);
                            table.Cell().Background(shade).PaddingVertical(6).PaddingHorizontal(6)
                                .AlignRight().Text(item.EstimatedLineTotal.ToString("N2")).FontSize(9);

                            index += 1;
                        }
                    });

                    column.Item().Element(box => CorporateDocumentTheme.SectionTitle(box, "Invited suppliers"));
                    column.Item().Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            columns.RelativeColumn(3);
                            columns.RelativeColumn(3.4f);
                            columns.RelativeColumn(1.4f);
                        });

                        table.Header(header =>
                        {
                            foreach (var title in new[] { "Supplier", "Contact email", "Code" })
                            {
                                header.Cell()
                                    .BorderBottom(1)
                                    .BorderColor(CorporateDocumentTheme.Line)
                                    .PaddingVertical(6)
                                    .Text(title)
                                    .FontFamily(Fonts.Lato).FontSize(8).Bold()
                                    .FontColor(CorporateDocumentTheme.Muted);
                            }
                        });

                        foreach (var vendor in context.Vendors)
                        {
                            table.Cell().PaddingVertical(6).Text(vendor.LegalName).FontSize(9);
                            table.Cell().PaddingVertical(6).Text(vendor.Email).FontSize(9);
                            table.Cell().PaddingVertical(6).Text(vendor.VendorCode).FontSize(9)
                                .FontColor(CorporateDocumentTheme.Muted);
                        }
                    });

                    column.Item().PaddingTop(8).Row(row =>
                    {
                        row.RelativeItem().Column(inner =>
                        {
                            inner.Item().Text("Buyer").FontFamily(Fonts.Lato)
                                .FontSize(8).FontColor(CorporateDocumentTheme.Muted);
                            inner.Item().PaddingTop(18).LineHorizontal(0.8f)
                                .LineColor(CorporateDocumentTheme.Line);
                            inner.Item().PaddingTop(4).Text(context.CreatedByName)
                                .FontFamily(Fonts.Lato).FontSize(9);
                        });

                        row.ConstantItem(40);

                        row.RelativeItem().Column(inner =>
                        {
                            inner.Item().Text("Quotation submitted by").FontFamily(Fonts.Lato)
                                .FontSize(8).FontColor(CorporateDocumentTheme.Muted);
                            inner.Item().PaddingTop(18).LineHorizontal(0.8f)
                                .LineColor(CorporateDocumentTheme.Line);
                            inner.Item().PaddingTop(4).Text("Supplier name, signature and date")
                                .FontFamily(Fonts.Lato).FontSize(9);
                        });
                    });
                });

                page.Footer().Element(CorporateDocumentTheme.ComposeFooter);
            });
        });

        return Task.FromResult(document.GeneratePdf());
    }
}
