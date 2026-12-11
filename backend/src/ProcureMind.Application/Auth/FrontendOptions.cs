namespace ProcureMind.Application.Auth;

public class FrontendOptions
{
    public const string SectionName = "Frontend";

    /// <summary>Public origin of the React app, used by links sent in email.</summary>
    public string BaseUrl { get; set; } = "http://localhost:5173";
}
