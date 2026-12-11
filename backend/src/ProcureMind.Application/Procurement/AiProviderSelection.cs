namespace ProcureMind.Application.Procurement;

public enum AiExtractionProviderKind
{
    Gemini,
    Groq,
    OpenRouter
}

/// <summary>
/// Chooses which configured AI providers run a task and in which order. The default
/// chain is Groq → OpenRouter → Gemini; an explicitly configured primary provider
/// moves to the front and the rest keep that order. Pure logic, so the routing can be
/// unit tested without HTTP.
/// </summary>
public static class AiProviderSelection
{
    private static readonly AiExtractionProviderKind[] DefaultChain =
    [
        AiExtractionProviderKind.Groq,
        AiExtractionProviderKind.OpenRouter,
        AiExtractionProviderKind.Gemini
    ];

    /// <summary>Backward-compatible overload: Groq is treated as not configured.</summary>
    public static IReadOnlyList<AiExtractionProviderKind> Order(
        string? primaryProvider,
        bool geminiConfigured,
        bool openRouterConfigured) =>
        Order(primaryProvider, geminiConfigured, groqConfigured: false, openRouterConfigured);

    public static IReadOnlyList<AiExtractionProviderKind> Order(
        string? primaryProvider,
        bool geminiConfigured,
        bool groqConfigured,
        bool openRouterConfigured)
    {
        var configured = new HashSet<AiExtractionProviderKind>();

        if (geminiConfigured)
        {
            configured.Add(AiExtractionProviderKind.Gemini);
        }

        if (groqConfigured)
        {
            configured.Add(AiExtractionProviderKind.Groq);
        }

        if (openRouterConfigured)
        {
            configured.Add(AiExtractionProviderKind.OpenRouter);
        }

        var preferred = Parse(primaryProvider) ?? AiExtractionProviderKind.Groq;
        var order = new List<AiExtractionProviderKind>(configured.Count);

        if (configured.Contains(preferred))
        {
            order.Add(preferred);
        }

        foreach (var kind in DefaultChain)
        {
            if (kind != preferred && configured.Contains(kind))
            {
                order.Add(kind);
            }
        }

        return order;
    }

    private static AiExtractionProviderKind? Parse(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        foreach (var kind in DefaultChain)
        {
            if (string.Equals(value.Trim(), kind.ToString(), StringComparison.OrdinalIgnoreCase))
            {
                return kind;
            }
        }

        return null;
    }
}
