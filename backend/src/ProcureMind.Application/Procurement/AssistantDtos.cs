namespace ProcureMind.Application.Procurement;

public record AssistantAskRequest(string Question);

public record AssistantResponse(
    string Tool,
    string Answer,
    object? Data);

public interface IAssistantService
{
    Task<AssistantResponse> AskAsync(
        string question,
        CancellationToken cancellationToken = default);
}