using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using ProcureMind.Application.Common;
using ProcureMind.Domain.Common;

namespace ProcureMind.API.Errors;

public class AppExceptionHandler : IExceptionHandler
{
    private readonly ILogger<AppExceptionHandler> _logger;

    public AppExceptionHandler(ILogger<AppExceptionHandler> logger)
    {
        _logger = logger;
    }

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var (statusCode, title, detail) = exception switch
        {
            AppException appException => (
                appException.StatusCode,
                ReasonPhrases.GetReasonPhrase(appException.StatusCode),
                appException.Message),
            DbUpdateConcurrencyException => (
                StatusCodes.Status409Conflict,
                ReasonPhrases.GetReasonPhrase(StatusCodes.Status409Conflict),
                "The record was modified by another user. Reload it and try again."),
            _ => (
                StatusCodes.Status500InternalServerError,
                ReasonPhrases.GetReasonPhrase(StatusCodes.Status500InternalServerError),
                "An unexpected error occurred.")
        };

        if (statusCode >= StatusCodes.Status500InternalServerError)
        {
            _logger.LogError(exception, "Unhandled exception for {Path}", httpContext.Request.Path);
        }
        else
        {
            _logger.LogWarning(
                exception,
                "Handled exception {StatusCode} for {Path}",
                statusCode,
                httpContext.Request.Path);
        }

        var problem = new ProblemDetails
        {
            Status = statusCode,
            Title = title,
            Detail = detail,
            Instance = httpContext.Request.Path
        };

        problem.Extensions["traceId"] = httpContext.TraceIdentifier;

        if (httpContext.Items[CorrelationHeaders.ItemKey] is string correlationId)
        {
            problem.Extensions["correlationId"] = correlationId;
        }

        httpContext.Response.StatusCode = statusCode;
        httpContext.Response.ContentType = "application/problem+json";
        await httpContext.Response.WriteAsJsonAsync(problem, cancellationToken);

        return true;
    }
}
