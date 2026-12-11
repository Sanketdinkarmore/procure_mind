using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace ProcureMind.Infrastructure.Documents;

/// <summary>
/// Shared corporate styling for every generated procurement document, so a purchase
/// order, an RFQ and a report all read as coming from the same company.
/// </summary>
internal static class CorporateDocumentTheme
{
    public const string CompanyName = "ProcureMind AI";
    public const string Tagline = "Procurement & Vendor Intelligence Platform";

    public const string Navy = "#0B2447";
    public const string NavyLight = "#19376D";
    public const string Accent = "#1C64F2";
    public const string Ink = "#101828";
    public const string Muted = "#667085";
    public const string Line = "#D0D5DD";
    public const string Surface = "#F4F6FA";
    public const string Success = "#027A48";

    public static TextStyle Body() =>
        TextStyle.Default.FontFamily(Fonts.Lato).FontSize(9.5f).FontColor(Ink);

    public static void ComposeHeader(
        IContainer container,
        string documentTitle,
        string documentNumber)
    {
        container
            .Background(Navy)
            .PaddingHorizontal(36)
            .PaddingVertical(26)
            .Row(row =>
            {
                row.RelativeItem().Column(column =>
                {
                    column.Item()
                        .Text(CompanyName)
                        .FontFamily(Fonts.Lato)
                        .FontSize(22)
                        .Bold()
                        .FontColor(Colors.White);

                    column.Item()
                        .PaddingTop(2)
                        .Text(Tagline)
                        .FontFamily(Fonts.Lato)
                        .FontSize(8.5f)
                        .FontColor("#A9BBD4");
                });

                row.ConstantItem(230).AlignRight().Column(column =>
                {
                    column.Item()
                        .AlignRight()
                        .Text(documentTitle.ToUpperInvariant())
                        .FontFamily(Fonts.Lato)
                        .FontSize(15)
                        .SemiBold()
                        .FontColor(Colors.White)
                        .LetterSpacing(0.08f);

                    column.Item()
                        .AlignRight()
                        .PaddingTop(3)
                        .Text(documentNumber)
                        .FontFamily(Fonts.Lato)
                        .FontSize(9.5f)
                        .FontColor("#A9BBD4");
                });
            });
    }

    public static void ComposeFooter(IContainer container)
    {
        container
            .PaddingHorizontal(36)
            .PaddingBottom(18)
            .Column(column =>
            {
                column.Item().PaddingBottom(8).LineHorizontal(0.8f).LineColor(Line);

                column.Item().Row(row =>
                {
                    row.RelativeItem()
                        .Text($"{CompanyName} · procurement@procuremind.ai · Generated electronically — no signature required.")
                        .FontFamily(Fonts.Lato)
                        .FontSize(7.5f)
                        .FontColor(Muted);

                    row.ConstantItem(110).AlignRight().Text(text =>
                    {
                        text.DefaultTextStyle(style => style
                            .FontFamily(Fonts.Lato)
                            .FontSize(7.5f)
                            .FontColor(Muted));
                        text.Span("Page ");
                        text.CurrentPageNumber();
                        text.Span(" of ");
                        text.TotalPages();
                    });
                });
            });
    }

    public static void SectionTitle(IContainer container, string title) =>
        container
            .PaddingBottom(6)
            .Text(title.ToUpperInvariant())
            .FontFamily(Fonts.Lato)
            .FontSize(9)
            .Bold()
            .FontColor(Navy)
            .LetterSpacing(0.06f);

    public static void LabelValue(IContainer container, string label, string? value) =>
        container.PaddingBottom(4).Row(row =>
        {
            row.ConstantItem(112)
                .Text(label)
                .FontFamily(Fonts.Lato)
                .FontSize(8.5f)
                .FontColor(Muted);

            row.RelativeItem()
                .Text(string.IsNullOrWhiteSpace(value) ? "—" : value)
                .FontFamily(Fonts.Lato)
                .FontSize(9)
                .FontColor(Ink);
        });

    public static void Panel(IContainer container, Action<IContainer> content) =>
        container
            .Border(0.8f)
            .BorderColor(Line)
            .Background(Surface)
            .Padding(14)
            .Element(content);
}
