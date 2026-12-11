using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using ProcureMind.Application.Procurement;

namespace ProcureMind.Infrastructure.Documents;

/// <summary>Renders a purchase order to a corporate PDF. Values come only from the stored order.</summary>
public class QuestPurchaseOrderDocumentGenerator : IPurchaseOrderDocumentGenerator
{
    static QuestPurchaseOrderDocumentGenerator()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public Task<byte[]> GenerateAsync(
        PurchaseOrderDocumentContext context,
        CancellationToken cancellationToken = default)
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
                    "Purchase Order",
                    $"No. {context.PoNumber} · Revision {context.RevisionNumber}"));

                page.Content().Padding(36).Column(column =>
                {
                    column.Spacing(14);

                    column.Item().Row(row =>
                    {
                        row.RelativeItem(1.15f).Element(box => CorporateDocumentTheme.Panel(box, panel =>
                        {
                            panel.Column(inner =>
                            {
                                CorporateDocumentTheme.SectionTitle(inner.Item(), "Supplier");
                                inner.Item().Text(context.VendorName)
                                    .FontFamily(Fonts.Lato).FontSize(12).Bold()
                                    .FontColor(CorporateDocumentTheme.Ink);
                                inner.Item().PaddingTop(2).Text(context.VendorCode)
                                    .FontFamily(Fonts.Lato).FontSize(8.5f)
                                    .FontColor(CorporateDocumentTheme.Muted);
                                inner.Item().PaddingTop(6).Text(context.VendorEmail)
                                    .FontFamily(Fonts.Lato).FontSize(9);

                                if (!string.IsNullOrWhiteSpace(context.VendorAddress))
                                {
                                    inner.Item().PaddingTop(2).Text(context.VendorAddress)
                                        .FontFamily(Fonts.Lato).FontSize(9)
                                        .FontColor(CorporateDocumentTheme.Muted);
                                }
                            });
                        }));

                        row.ConstantItem(18);

                        row.RelativeItem(1).Element(box => CorporateDocumentTheme.Panel(box, panel =>
                        {
                            panel.Column(inner =>
                            {
                                CorporateDocumentTheme.SectionTitle(inner.Item(), "Order details");
                                CorporateDocumentTheme.LabelValue(
                                    inner.Item(), "Issue date", context.IssueDate.ToString("dd MMM yyyy"));
                                CorporateDocumentTheme.LabelValue(
                                    inner.Item(),
                                    "Expected delivery",
                                    context.ExpectedDeliveryDate?.ToString("dd MMM yyyy"));
                                CorporateDocumentTheme.LabelValue(inner.Item(), "Currency", context.CurrencyCode);
                                CorporateDocumentTheme.LabelValue(inner.Item(), "Payment terms", context.PaymentTerms);
                                CorporateDocumentTheme.LabelValue(inner.Item(), "Status", Humanise(context.Status));
                                CorporateDocumentTheme.LabelValue(inner.Item(), "Prepared by", context.CreatedByName);
                                CorporateDocumentTheme.LabelValue(
                                    inner.Item(), "Source request", $"{context.RequestNumber} — {context.RequestTitle}");
                                CorporateDocumentTheme.LabelValue(inner.Item(), "RFQ", context.RfqNumber);
                            });
                        }));
                    });

                    column.Item().Element(box => CorporateDocumentTheme.SectionTitle(box, "Order lines"));
                    column.Item().Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            columns.ConstantColumn(28);
                            columns.RelativeColumn(4);
                            columns.RelativeColumn(1);
                            columns.RelativeColumn(1.1f);
                            columns.RelativeColumn(1.4f);
                            columns.RelativeColumn(1.5f);
                        });

                        table.Header(header =>
                        {
                            foreach (var title in new[] { "#", "Description", "Qty", "Unit", "Unit price", "Line total" })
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
                                .AlignRight().Text(item.UnitPrice.ToString("N2")).FontSize(9);
                            table.Cell().Background(shade).PaddingVertical(6).PaddingHorizontal(6)
                                .AlignRight().Text(item.LineTotal.ToString("N2")).FontSize(9);

                            index += 1;
                        }
                    });

                    column.Item().AlignRight().Width(250).Column(totals =>
                    {
                        totals.Item().Border(0.8f).BorderColor(CorporateDocumentTheme.Line).Padding(12).Column(inner =>
                        {
                            TotalRow(inner, "Subtotal", context.Subtotal, context.CurrencyCode);
                            TotalRow(inner, "Tax", context.TaxTotal, context.CurrencyCode);
                            TotalRow(inner, "Discount", context.DiscountTotal, context.CurrencyCode);

                            inner.Item().PaddingVertical(6).LineHorizontal(0.8f)
                                .LineColor(CorporateDocumentTheme.Line);

                            inner.Item().Row(row =>
                            {
                                row.RelativeItem().Text("Grand total")
                                    .FontFamily(Fonts.Lato).FontSize(10.5f).Bold()
                                    .FontColor(CorporateDocumentTheme.Navy);
                                row.ConstantItem(130).AlignRight()
                                    .Text($"{context.GrandTotal:N2} {context.CurrencyCode}")
                                    .FontFamily(Fonts.Lato).FontSize(12).Bold()
                                    .FontColor(CorporateDocumentTheme.Navy);
                            });
                        });
                    });

                    if (!string.IsNullOrWhiteSpace(context.TermsAndConditions))
                    {
                        column.Item().Element(box => CorporateDocumentTheme.SectionTitle(box, "Terms and conditions"));
                        column.Item()
                            .BorderLeft(3)
                            .BorderColor(CorporateDocumentTheme.Accent)
                            .PaddingLeft(10)
                            .Text(context.TermsAndConditions)
                            .FontFamily(Fonts.Lato).FontSize(8.5f)
                            .FontColor(CorporateDocumentTheme.Muted)
                            .LineHeight(1.4f);
                    }

                    column.Item().PaddingTop(10).Row(row =>
                    {
                        row.RelativeItem().Column(inner =>
                        {
                            inner.Item().Text("Prepared by").FontFamily(Fonts.Lato)
                                .FontSize(8).FontColor(CorporateDocumentTheme.Muted);
                            inner.Item().PaddingTop(18).LineHorizontal(0.8f)
                                .LineColor(CorporateDocumentTheme.Line);
                            inner.Item().PaddingTop(4).Text(context.CreatedByName)
                                .FontFamily(Fonts.Lato).FontSize(9);
                        });

                        row.ConstantItem(40);

                        row.RelativeItem().Column(inner =>
                        {
                            inner.Item().Text("Authorised by").FontFamily(Fonts.Lato)
                                .FontSize(8).FontColor(CorporateDocumentTheme.Muted);
                            inner.Item().PaddingTop(18).LineHorizontal(0.8f)
                                .LineColor(CorporateDocumentTheme.Line);
                            inner.Item().PaddingTop(4).Text("Finance / Procurement approval")
                                .FontFamily(Fonts.Lato).FontSize(9);
                        });
                    });
                });

                page.Footer().Element(CorporateDocumentTheme.ComposeFooter);
            });
        });

        return Task.FromResult(document.GeneratePdf());
    }

    private static void TotalRow(ColumnDescriptor column, string label, decimal amount, string currency) =>
        column.Item().PaddingVertical(1.5f).Row(row =>
        {
            row.RelativeItem().Text(label)
                .FontFamily(Fonts.Lato).FontSize(9).FontColor(CorporateDocumentTheme.Muted);
            row.ConstantItem(130).AlignRight().Text($"{amount:N2} {currency}")
                .FontFamily(Fonts.Lato).FontSize(9);
        });

    private static string Humanise(string status) =>
        string.Join(' ', status.Replace('_', ' ').ToLowerInvariant()
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(word => char.ToUpperInvariant(word[0]) + word[1..]));
}
