using Application.Auth;
using Application.Comps;
using Application.Discord;
using Application.GameData;
using Application.Rendering;
using Infrastructure.Auth;
using Infrastructure.Comps;
using Infrastructure.Discord;
using Infrastructure.GameData;
using Infrastructure.Persistence;
using Infrastructure.Rendering;
using Infrastructure.Spotchecks;
using Infrastructure.Tierlists;
using Application.Spotchecks;
using Application.Tierlists;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Infrastructure;

public static class DependencyInjection
{
    /// <summary>
    /// Registers Infrastructure services (Dapper connection factory, DbUp migrator).
    /// Connection string comes from configuration key "ConnectionStrings:MySql"
    /// (env var ConnectionStrings__MySql), never hard-coded (see CLAUDE.md).
    /// </summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration config)
    {
        string connectionString = config.GetConnectionString("MySql")
            ?? throw new InvalidOperationException(
                "Missing connection string 'MySql' (set ConnectionStrings__MySql).");

        services.AddSingleton<IDbConnectionFactory>(new MySqlConnectionFactory(connectionString));
        services.AddSingleton(sp => new DatabaseMigrator(
            connectionString, sp.GetRequiredService<ILogger<DatabaseMigrator>>()));

        // Game-data sync (ADR 0003 + ADR 0012). GameDataSource = the single PBE/live switch;
        // CommunityDragon = where downloaded icons live on disk.
        services.Configure<CommunityDragonOptions>(config.GetSection("CommunityDragon"));
        services.Configure<GameDataSourceOptions>(config.GetSection("GameDataSource"));
        services.AddHttpClient<IGameDataSource, CDragonTeamplannerSource>();
        services.AddHttpClient<IconDownloader>();
        services.AddScoped<GameDataRepository>();
        services.AddScoped<IGameDataReadRepository, GameDataReadRepository>();
        services.AddScoped<IGameDataSyncService, GameDataSyncService>();

        // Discord auth (Prompt n°1). Options come from flat env vars, never hard-coded (CLAUDE.md).
        services.Configure<DiscordOAuthOptions>(o =>
        {
            o.ClientId = config["DISCORD_CLIENT_ID"] ?? "";
            o.ClientSecret = config["DISCORD_CLIENT_SECRET"] ?? "";
            o.RedirectUri = config["DISCORD_REDIRECT_URI"] ?? "";
        });
        services.AddHttpClient<IDiscordOAuthClient, DiscordOAuthClient>();
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<LoginWithDiscord>();
        services.AddScoped<ChangeUserRole>();

        // Comps hub (ADR 0007).
        services.AddScoped<ICompRepository, CompRepository>();
        services.AddScoped<IConditionRepository, ConditionRepository>();
        services.AddScoped<IEarlyBoardRepository, EarlyBoardRepository>();
        services.AddScoped<IHoldingRepository, HoldingRepository>();

        // Tier List tab (ADR 0009).
        services.AddScoped<IAugmentTierRepository, AugmentTierRepository>();
        services.AddScoped<IItemTierRepository, ItemTierRepository>();

        // Discord bot gateway + image rendering (ADR 0010).
        services.AddScoped<IDiscordMappingRepository, DiscordMappingRepository>();
        services.AddScoped<IBotDataRepository, BotDataRepository>();
        services.AddSingleton<IImageRenderService, ImageRenderService>();

        // Spotcheck — augment choice mini-game (ADR 0011).
        services.AddScoped<ISpotcheckRepository, SpotcheckRepository>();
        services.AddSingleton<IImageUploadService, ImageUploadService>();

        return services;
    }
}
