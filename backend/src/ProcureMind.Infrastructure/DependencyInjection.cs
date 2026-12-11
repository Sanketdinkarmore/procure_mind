using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using ProcureMind.Application.Audit;
using ProcureMind.Application.Auth;
using ProcureMind.Application.Common;
using ProcureMind.Application.Departments;
using ProcureMind.Application.Notifications;
using ProcureMind.Application.Procurement;
using ProcureMind.Application.Users;
using ProcureMind.Infrastructure.Ai;
using ProcureMind.Infrastructure.Audit;
using ProcureMind.Infrastructure.Auth;
using ProcureMind.Infrastructure.Identity;
using ProcureMind.Infrastructure.Notifications;
using ProcureMind.Infrastructure.Persistence;
using ProcureMind.Infrastructure.Procurement;
using ProcureMind.Infrastructure.Files;
using ProcureMind.Infrastructure.Documents;

namespace ProcureMind.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException(
                "Connection string 'DefaultConnection' is not configured.");

        services.Configure<JwtOptions>(configuration.GetSection(JwtOptions.SectionName));
        services.Configure<AdminBootstrapOptions>(configuration.GetSection(AdminBootstrapOptions.SectionName));
        services.Configure<FrontendOptions>(configuration.GetSection(FrontendOptions.SectionName));

        services.AddDbContext<ProcureMindDbContext>(options =>
            options.UseSqlServer(connectionString));

        services
            .AddIdentity<ApplicationUser, ApplicationRole>(options =>
            {
                options.Password.RequiredLength = 8;
                options.Password.RequireDigit = true;
                options.Password.RequireLowercase = true;
                options.Password.RequireUppercase = true;
                options.Password.RequireNonAlphanumeric = true;
                options.User.RequireUniqueEmail = true;
                options.SignIn.RequireConfirmedAccount = false;
            })
            .AddEntityFrameworkStores<ProcureMindDbContext>()
            .AddDefaultTokenProviders();

        var jwt = configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>()
            ?? throw new InvalidOperationException("Jwt configuration section is missing.");

        if (string.IsNullOrWhiteSpace(jwt.SigningKey) || jwt.SigningKey.Length < 32)
        {
            throw new InvalidOperationException(
                "Jwt:SigningKey must be configured and at least 32 characters long.");
        }

        services
            .AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
                options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
            })
            .AddJwtBearer(options =>
            {
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateIssuerSigningKey = true,
                    ValidateLifetime = true,
                    ValidIssuer = jwt.Issuer,
                    ValidAudience = jwt.Audience,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.SigningKey)),
                    ClockSkew = TimeSpan.FromMinutes(1)
                };
            });

        services.AddAuthorization();

        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUser, CurrentUserService>();
        services.AddScoped<IAuditService, AuditService>();
        services.AddScoped<IAuditLogService, AuditLogService>();
        services.AddScoped<ITokenService, TokenService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IUserService, UserService>();
        services.AddScoped<IDepartmentService, DepartmentService>();
        services.AddScoped<IPurchaseRequestService, PurchaseRequestService>();
        services.AddScoped<IApprovalRuleService, ApprovalRuleService>();
        services.AddScoped<IVendorService, VendorService>();
                services.AddScoped<IRfqService, RfqService>();
        services.AddScoped<IPurchaseOrderService, PurchaseOrderService>();
        services.AddSingleton<IPurchaseOrderDocumentGenerator, QuestPurchaseOrderDocumentGenerator>();
        services.AddScoped<IQuotationService, QuotationService>();
        services.AddScoped<IQuotationDocumentService, QuotationDocumentService>();
        var storageProvider = configuration["Storage:Provider"] ?? "Local";
        if (storageProvider.Equals("S3", StringComparison.OrdinalIgnoreCase))
        {
            services.AddSingleton<IFileStorage, S3FileStorage>();
        }
        else
        {
            services.AddSingleton<IFileStorage, LocalFileStorage>();
        }
        services.AddSingleton<IRfqDocumentGenerator, QuestRfqDocumentGenerator>();
        services.AddScoped<IDocumentTextExtractor, PdfTextExtractor>();

        services.Configure<AiOptions>(configuration.GetSection(AiOptions.SectionName));
        services.Configure<OpenRouterOptions>(configuration.GetSection(OpenRouterOptions.SectionName));
        services.Configure<GeminiOptions>(configuration.GetSection(GeminiOptions.SectionName));
        services.Configure<GroqOptions>(configuration.GetSection(GroqOptions.SectionName));

        services.AddHttpClient<OpenRouterQuotationExtractionProvider>((provider, client) =>
        {
            var options = provider.GetRequiredService<IOptions<OpenRouterOptions>>().Value;
            client.Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds <= 0 ? 90 : options.TimeoutSeconds);
        });

        services.AddHttpClient<GeminiQuotationExtractionProvider>((provider, client) =>
        {
            var options = provider.GetRequiredService<IOptions<GeminiOptions>>().Value;
            client.Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds <= 0 ? 90 : options.TimeoutSeconds);
        });

        services.AddHttpClient<GeminiDocumentOcr>((provider, client) =>
        {
            var options = provider.GetRequiredService<IOptions<GeminiOptions>>().Value;
            client.Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds <= 0 ? 90 : options.TimeoutSeconds);
        });

        services.AddHttpClient<OpenRouterDocumentOcr>((provider, client) =>
        {
            var options = provider.GetRequiredService<IOptions<OpenRouterOptions>>().Value;
            client.Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds <= 0 ? 90 : options.TimeoutSeconds);
        });

        // Gemini OCR first, OpenRouter vision as the fallback.
        services.AddScoped<IDocumentOcr, FallbackDocumentOcr>();

        services.AddHttpClient<GroqQuotationExtractionProvider>((provider, client) =>
        {
            var options = provider.GetRequiredService<IOptions<GroqOptions>>().Value;
            client.Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds <= 0 ? 90 : options.TimeoutSeconds);
        });

        services.AddHttpClient<GroqQuotationComparisonAdvisor>((provider, client) =>
        {
            var options = provider.GetRequiredService<IOptions<GroqOptions>>().Value;
            client.Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds <= 0 ? 90 : options.TimeoutSeconds);
        });

        // One provider chain serves quotation and invoice extraction.
        services.AddScoped<AiQuotationExtractionProvider>();
        services.AddScoped<IQuotationExtractionProvider>(
            provider => provider.GetRequiredService<AiQuotationExtractionProvider>());
        services.AddScoped<IAiJsonExtractor>(
            provider => provider.GetRequiredService<AiQuotationExtractionProvider>());

        services.AddScoped<IInvoiceService, InvoiceService>();
        services.AddScoped<IReportsService, ReportsService>();
        services.AddScoped<IAssistantService, AssistantService>();

        services.AddHttpClient<OpenRouterQuotationComparisonAdvisor>((provider, client) =>
        {
            var options = provider.GetRequiredService<IOptions<OpenRouterOptions>>().Value;
            client.Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds <= 0 ? 90 : options.TimeoutSeconds);
        });

        services.AddHttpClient<GeminiQuotationComparisonAdvisor>((provider, client) =>
        {
            var options = provider.GetRequiredService<IOptions<GeminiOptions>>().Value;
            client.Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds <= 0 ? 90 : options.TimeoutSeconds);
        });

        services.AddScoped<IQuotationComparisonAdvisor, AiQuotationComparisonAdvisor>();
        services.AddScoped<IQuotationComparisonService, QuotationComparisonService>();
        services.AddSingleton<QuotationComparisonQueue>();
        services.AddSingleton<IQuotationComparisonQueue>(
            provider => provider.GetRequiredService<QuotationComparisonQueue>());
        services.AddScoped<QuotationComparisonProcessor>();
        services.AddHostedService<QuotationComparisonWorker>();
        services.AddScoped<IAiUsageService, AiUsageService>();
        services.AddSingleton<QuotationExtractionQueue>();
        services.AddSingleton<IQuotationExtractionQueue>(
            provider => provider.GetRequiredService<QuotationExtractionQueue>());
        services.AddScoped<QuotationExtractionProcessor>();
        services.AddHostedService<QuotationExtractionWorker>();

        services.Configure<EmailOptions>(configuration.GetSection(EmailOptions.SectionName));

        // The documented keys are nested (Email__Smtp__Host), while EmailOptions keeps a
        // flat shape. Apply the nested section when present so both forms work.
        services.PostConfigure<EmailOptions>(options =>
        {
            var smtp = configuration.GetSection("Email:Smtp");

            if (!string.IsNullOrWhiteSpace(smtp["Host"]))
            {
                options.Host = smtp["Host"]!;
            }

            if (!string.IsNullOrWhiteSpace(smtp["Username"]))
            {
                options.Username = smtp["Username"]!;
            }

            if (!string.IsNullOrWhiteSpace(smtp["Password"]))
            {
                options.Password = smtp["Password"]!;
            }

            if (!string.IsNullOrWhiteSpace(smtp["FromAddress"]))
            {
                options.FromAddress = smtp["FromAddress"]!;
            }

            if (int.TryParse(smtp["Port"], out var port) && port > 0)
            {
                options.Port = port;
            }

            if (bool.TryParse(smtp["UseStartTls"], out var useStartTls))
            {
                options.UseStartTls = useStartTls;
            }
        });
        services.AddSingleton<DemoEmailSender>();
        services.AddSingleton<SmtpEmailSender>();
        services.AddScoped<IEmailSender>(provider =>
        {
            var emailOptions = provider.GetRequiredService<IOptions<EmailOptions>>().Value;
            return emailOptions.IsRealMode
                ? provider.GetRequiredService<SmtpEmailSender>()
                : provider.GetRequiredService<DemoEmailSender>();
        });
        services.AddScoped<INotificationService, NotificationService>();

        services.AddScoped<
            ProcureMind.Application.Procurement.IDepartmentBudgetService,
            ProcureMind.Infrastructure.Procurement.DepartmentBudgetService>();
        services.AddScoped<
            ProcureMind.Application.Procurement.IAttachmentService,
            ProcureMind.Infrastructure.Procurement.AttachmentService>();
        services.AddScoped<
            ProcureMind.Application.Procurement.IApprovalDelegationService,
            ProcureMind.Infrastructure.Procurement.ApprovalDelegationService>();
        services.AddScoped<
            ProcureMind.Application.Auth.IProfileService,
            ProcureMind.Infrastructure.Identity.ProfileService>();
        services.AddHostedService<OperationsMonitorService>();

        return services;
    }
}
