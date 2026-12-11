using ProcureMind.Application.Procurement;

namespace ProcureMind.UnitTests.Procurement;

public class AiProviderSelectionTests
{
    [Fact]
    public void Uses_groq_then_openrouter_then_gemini_by_default()
    {
        var order = AiProviderSelection.Order(
            null,
            geminiConfigured: true,
            groqConfigured: true,
            openRouterConfigured: true);

        Assert.Equal(
            [
                AiExtractionProviderKind.Groq,
                AiExtractionProviderKind.OpenRouter,
                AiExtractionProviderKind.Gemini
            ],
            order);
    }

    [Fact]
    public void Uses_gemini_then_openrouter_when_both_are_configured()
    {
        var order = AiProviderSelection.Order("Gemini", geminiConfigured: true, openRouterConfigured: true);

        Assert.Equal([AiExtractionProviderKind.Gemini, AiExtractionProviderKind.OpenRouter], order);
    }

    [Fact]
    public void Honours_an_openrouter_primary_setting()
    {
        var order = AiProviderSelection.Order("OpenRouter", geminiConfigured: true, openRouterConfigured: true);

        Assert.Equal([AiExtractionProviderKind.OpenRouter, AiExtractionProviderKind.Gemini], order);
    }

    [Fact]
    public void Falls_back_to_the_configured_provider_when_the_primary_is_missing()
    {
        var order = AiProviderSelection.Order("Gemini", geminiConfigured: false, openRouterConfigured: true);

        Assert.Equal([AiExtractionProviderKind.OpenRouter], order);
    }

    [Fact]
    public void Returns_no_provider_when_no_key_is_configured()
    {
        var order = AiProviderSelection.Order("Gemini", geminiConfigured: false, openRouterConfigured: false);

        Assert.Empty(order);
    }

    [Fact]
    public void Unknown_provider_names_use_groq_first()
    {
        var order = AiProviderSelection.Order(
            "SomethingElse",
            geminiConfigured: true,
            groqConfigured: true,
            openRouterConfigured: true);

        Assert.Equal(AiExtractionProviderKind.Groq, order[0]);
    }

    [Fact]
    public void Uses_gemini_then_groq_then_openrouter_when_gemini_is_the_explicit_primary()
    {
        var order = AiProviderSelection.Order(
            "Gemini",
            geminiConfigured: true,
            groqConfigured: true,
            openRouterConfigured: true);

        Assert.Equal(
            [
                AiExtractionProviderKind.Gemini,
                AiExtractionProviderKind.Groq,
                AiExtractionProviderKind.OpenRouter
            ],
            order);
    }

    [Fact]
    public void Skips_an_unconfigured_groq_and_keeps_openrouter_last()
    {
        var order = AiProviderSelection.Order(
            "Gemini",
            geminiConfigured: false,
            groqConfigured: true,
            openRouterConfigured: true);

        Assert.Equal([AiExtractionProviderKind.Groq, AiExtractionProviderKind.OpenRouter], order);
    }

    [Fact]
    public void Honours_a_groq_primary_setting()
    {
        var order = AiProviderSelection.Order(
            "Groq",
            geminiConfigured: true,
            groqConfigured: true,
            openRouterConfigured: true);

        Assert.Equal(AiExtractionProviderKind.Groq, order[0]);
        Assert.Equal(AiExtractionProviderKind.Gemini, order[^1]);
    }
}
