using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ProcureMind.API;
using ProcureMind.API.Errors;
using ProcureMind.API.Filters;
using ProcureMind.API.Middleware;
using ProcureMind.Application;
using ProcureMind.Domain.Common;
using ProcureMind.Infrastructure;
using ProcureMind.Infrastructure.Identity;
using ProcureMind.Infrastructure.Persistence;
using ProcureMind.Infrastructure.Procurement;

// Local development reads the repository root .env file, which dotnet run does not load.
DotEnvLoader.Load();

var builder = WebApplication.CreateBuilder(args);

// In production the API sits behind nginx (the web container or the host proxy).
// Trust its X-Forwarded-* headers so HTTPS redirection and rate limiting see the
// real scheme and client address instead of the internal container hop.
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

builder.Logging.ClearProviders();
builder.Logging.AddConsole();
builder.Logging.AddDebug();

// Production must never fall back to the repository's development signing key.
if (!builder.Environment.IsDevelopment()
    && (string.IsNullOrWhiteSpace(builder.Configuration["Jwt:SigningKey"])
        || builder.Configuration["Jwt:SigningKey"] == "LOCAL_DEV_ONLY_CHANGE_ME_32CHARS_MIN_KEY!"))
{
    throw new InvalidOperationException(
        "Set Jwt__SigningKey to a unique value of at least 32 characters before running outside Development.");
}

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

builder.Services.AddProblemDetails(options =>
{
    options.CustomizeProblemDetails = context =>
    {
        context.ProblemDetails.Extensions["traceId"] = context.HttpContext.TraceIdentifier;

        if (context.HttpContext.Items[CorrelationHeaders.ItemKey] is string correlationId)
        {
            context.ProblemDetails.Extensions["correlationId"] = correlationId;
        }
    };
});

builder.Services.AddExceptionHandler<AppExceptionHandler>();

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    options.AddPolicy(RateLimitPolicies.Auth, httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 20,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));

    options.OnRejected = async (context, cancellationToken) =>
    {
        context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        await context.HttpContext.Response.WriteAsJsonAsync(new ProblemDetails
        {
            Status = StatusCodes.Status429TooManyRequests,
            Title = "Too many requests.",
            Detail = "Too many attempts. Wait a minute and try again.",
            Extensions =
            {
                ["correlationId"] = context.HttpContext.TraceIdentifier
            }
        }, cancellationToken);
    };
});

builder.Services.AddControllers(options => options.Filters.Add<ValidationFilter>())
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(
            new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseUpper));
    });

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new()
    {
        Title = "ProcureMind AI API",
        Version = "v1",
        Description = "Procurement & Vendor Intelligence Platform API. Authenticated endpoints expect header: Authorization: Bearer {accessToken}."
    });
});

builder.Services
    .AddHealthChecks()
    .AddDbContextCheck<ProcureMindDbContext>("database");

builder.Services.AddCors(options =>
{
    options.AddPolicy("Frontend", policy =>
    {
        var origins = builder.Configuration.GetSection("Frontend:AllowedOrigins").Get<string[]>()
            ?? [];

        if (origins.Length == 0)
        {
            // Same-origin deployment: the web container proxies /api, so no
            // cross-origin caller is allowed.
            policy.SetIsOriginAllowed(_ => false);
            return;
        }

        policy.WithOrigins(origins)
            .AllowAnyHeader()
            .AllowAnyMethod();
    });
});

var app = builder.Build();

var logger = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Startup");
logger.LogInformation("ProcureMind AI API starting in {Environment} environment", app.Environment.EnvironmentName);
logger.LogInformation(
    "AI extraction: primary={PrimaryProvider}, GroqKey={GroqConfigured}, OpenRouterKey={OpenRouterConfigured}, GeminiKey={GeminiConfigured}",
    app.Configuration["AI:PrimaryProvider"] ?? "Groq",
    !string.IsNullOrWhiteSpace(app.Configuration["AI:Groq:ApiKey"]),
    !string.IsNullOrWhiteSpace(app.Configuration["AI:OpenRouter:ApiKey"]),
    !string.IsNullOrWhiteSpace(app.Configuration["AI:Gemini:ApiKey"]));

app.UseForwardedHeaders();
app.UseMiddleware<CorrelationIdMiddleware>();
app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/swagger/v1/swagger.json", "ProcureMind AI API v1");
        options.RoutePrefix = "swagger";
    });
}

app.UseCors("Frontend");
app.UseRateLimiter();

if (!app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
}

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapHealthChecks("/health");

app.MapGet("/", () => Results.Ok(new
{
    product = "ProcureMind AI",
    status = "running",
    docs = "/swagger"
}));

await IdentityDataSeeder.SeedAsync(app.Services);
await ApprovalRuleSeeder.SeedAsync(app.Services);
await DemoDataSeeder.SeedAsync(app.Services, app.Configuration);

app.Run();

public partial class Program;
