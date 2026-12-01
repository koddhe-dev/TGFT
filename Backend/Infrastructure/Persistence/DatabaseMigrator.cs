using System.Reflection;
using DbUp;
using DbUp.Engine;
using Microsoft.Extensions.Logging;

namespace Infrastructure.Persistence;

/// <summary>
/// Runs the DbUp SQL migrations (embedded from /db/migrations) against MySQL.
/// Invoked once at application startup. Schema changes = new versioned SQL script,
/// never manual SQL (see CLAUDE.md).
/// </summary>
public sealed class DatabaseMigrator(string connectionString, ILogger<DatabaseMigrator> logger)
{
    private const string ScriptPrefix = "TGFT.Migrations.";

    public void Run()
    {
        UpgradeEngine upgrader = DeployChanges.To
            .MySqlDatabase(connectionString)
            .WithScriptsEmbeddedInAssembly(
                Assembly.GetExecutingAssembly(),
                name => name.StartsWith(ScriptPrefix, StringComparison.Ordinal))
            .WithTransactionPerScript()
            .LogToConsole()
            .Build();

        DatabaseUpgradeResult result = upgrader.PerformUpgrade();

        if (!result.Successful)
        {
            logger.LogError(result.Error, "Database migration failed on script {Script}", result.ErrorScript?.Name);
            throw new InvalidOperationException("Database migration failed.", result.Error);
        }

        logger.LogInformation("Database migrations applied: {Count} script(s).", result.Scripts.Count());
    }
}
