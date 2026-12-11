using HTC.OrderIntakeAPI.Services;
using Microsoft.EntityFrameworkCore;

namespace HTC.OrderIntakeAPI.Operations.Base.Factories;

public static class PersistenceProviderFactory
{
    public static void Configure(
        DbContextOptionsBuilder options,
        IConfiguration configuration,
        IWebHostEnvironment environment)
    {
        var provider = configuration["Persistence:Provider"] ?? "Sqlite";
        if (provider.Equals("Sqlite", StringComparison.OrdinalIgnoreCase))
        {
            var configuredPath = configuration["Persistence:SqlitePath"] ?? "order-intake.db";
            var databasePath = Path.IsPathRooted(configuredPath)
                ? configuredPath
                : Path.Combine(environment.ContentRootPath, configuredPath);
            var directory = Path.GetDirectoryName(databasePath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            options.UseSqlite($"Data Source={databasePath}");
            return;
        }

        if (provider.Equals("AzureSql", StringComparison.OrdinalIgnoreCase))
        {
            var connectionString = configuration.GetConnectionString("AzureSql");
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                throw new InvalidOperationException(
                    "ConnectionStrings:AzureSql is required when Persistence:Provider is AzureSql.");
            }

            options.UseSqlServer(connectionString);
            return;
        }

        throw new InvalidOperationException(
            $"Unsupported persistence provider '{provider}'. Use 'Sqlite' or 'AzureSql'.");
    }
}
