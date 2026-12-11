using ProcureMind.Domain.Common;

namespace ProcureMind.Domain.Procurement;

/// <summary>
/// One AI comparison run for an RFQ. The stored JSON is only ever the model's
/// explanation and recommendation; every number shown to users comes from the
/// deterministic comparison instead.
/// </summary>
public class AiRecommendation : EntityBase
{
    public Guid RfqId { get; set; }

    public AiRecommendationStatus Status { get; set; } = AiRecommendationStatus.Pending;

    public string? RecommendationJson { get; set; }

    public string? Provider { get; set; }

    public string? Model { get; set; }

    public string PromptVersion { get; set; } = string.Empty;

    public string? ErrorMessage { get; set; }

    public Guid GeneratedByUserId { get; set; }

    public int? InputTokens { get; set; }

    public int? OutputTokens { get; set; }

    public int ProcessingDurationMs { get; set; }

    public DateTime? StartedAtUtc { get; set; }

    public DateTime? CompletedAtUtc { get; set; }
}
