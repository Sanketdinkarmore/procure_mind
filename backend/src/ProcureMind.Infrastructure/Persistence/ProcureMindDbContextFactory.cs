using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace ProcureMind.Infrastructure.Persistence;

/// <summary>
/// Used only by EF Core tooling (dotnet ef) so migrations can be scaffolded or
/// applied without starting the API. The connection string is read from the API
/// project's appsettings files so tooling and the running API use the same database.
/// </summary>
public class ProcureMindDbContextFactory : IDesignTimeDbContextFactory<ProcureMindDbContext>
{
    public ProcureMindDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<ProcureMindDbContext>()
            .UseSqlServer(ReadConnectionString())
            .Options;

        return new ProcureMindDbContext(options);
    }

    private static string ReadConnectionString()
    {
        var fromEnvironment = Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection");
        if (!string.IsNullOrWhiteSpace(fromEnvironment))
        {
            return fromEnvironment;
        }

        var apiDirectory = ResolveApiDirectory();
        var connectionString = ReadAppSettings(Path.Combine(apiDirectory, "appsettings.Development.json"))
            ?? ReadAppSettings(Path.Combine(apiDirectory, "appsettings.json"));

        return connectionString
            ?? throw new InvalidOperationException(
                "Could not read ConnectionStrings:DefaultConnection from ProcureMind.API appsettings files. "
                + "Set the ConnectionStrings__DefaultConnection environment variable instead.");
    }

    private static string? ReadAppSettings(string path)
    {
        if (!File.Exists(path))
        {
            return null;
        }

        using var document = JsonDocument.Parse(File.ReadAllText(path));
        return document.RootElement.TryGetProperty("ConnectionStrings", out var connectionStrings)
            && connectionStrings.TryGetProperty("DefaultConnection", out var value)
                ? value.GetString()
                : null;
    }

    private static string ResolveApiDirectory()
    {
        var directory = new DirectoryInfo(Directory.GetCurrentDirectory());

        while (directory is not null)
        {
            var candidate = Path.Combine(directory.FullName, "src", "ProcureMind.API");
            if (File.Exists(Path.Combine(candidate, "appsettings.json")))
            {
                return candidate;
            }

            if (File.Exists(Path.Combine(directory.FullName, "ProcureMind.API.csproj")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException(
            "Could not locate the ProcureMind.API project for design-time configuration.");
    }
}
