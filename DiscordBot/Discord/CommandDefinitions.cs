using global::Discord;

namespace Bot.Discord;

/// <summary>Builds the slash commands (ADR 0010). English command names (Discord-valid), French
/// descriptions. Registered in bulk so stale commands are pruned.</summary>
public static class CommandDefinitions
{
    public static ApplicationCommandProperties[] All() =>
    [
        Board(),
        Tierlist(),
        AugmentLookup(),
        ItemLookup(),
        Compos(),
        Spotcheck(),
    ];

    private static ApplicationCommandProperties Board() =>
        new SlashCommandBuilder()
            .WithName("board")
            .WithDescription("Affiche un board TFT (ou un scénario) à partir de son URL.")
            .AddOption("url", ApplicationCommandOptionType.String, "URL du board / scénario partagé", isRequired: true)
            .Build();

    private static ApplicationCommandProperties Tierlist() =>
        new SlashCommandBuilder()
            .WithName("tierlist")
            .WithDescription("Poste l'image d'une tier list dans son salon dédié.")
            .AddOption(new SlashCommandOptionBuilder()
                .WithName("type")
                .WithDescription("Quelle tier list poster")
                .WithType(ApplicationCommandOptionType.String)
                .WithRequired(true)
                .AddChoice("Compositions", "compos")
                .AddChoice("Augments", "augments")
                .AddChoice("Objets composables", "items-craftable")
                .AddChoice("Emblèmes", "items-emblem")
                .AddChoice("Objets forgés", "items-forged"))
            .AddOption(new SlashCommandOptionBuilder()
                .WithName("rarete")
                .WithDescription("Filtre de rareté (augments uniquement)")
                .WithType(ApplicationCommandOptionType.String)
                .WithRequired(false)
                .AddChoice("Toutes", "all")
                .AddChoice("Argent", "1")
                .AddChoice("Or", "2")
                .AddChoice("Prismatique", "3"))
            .Build();

    private static ApplicationCommandProperties AugmentLookup()
    {
        var b = new SlashCommandBuilder()
            .WithName("augment")
            .WithDescription("Donne le tier défini pour 1 à 3 augments.");
        for (int i = 1; i <= 3; i++)
            b.AddOption(new SlashCommandOptionBuilder()
                .WithName($"augment{i}")
                .WithDescription($"Augment n°{i}")
                .WithType(ApplicationCommandOptionType.String)
                .WithRequired(i == 1)
                .WithAutocomplete(true));
        return b.Build();
    }

    private static ApplicationCommandProperties ItemLookup()
    {
        var b = new SlashCommandBuilder()
            .WithName("item")
            .WithDescription("Donne le tier défini pour 1 à 3 objets.");
        for (int i = 1; i <= 3; i++)
            b.AddOption(new SlashCommandOptionBuilder()
                .WithName($"item{i}")
                .WithDescription($"Objet n°{i}")
                .WithType(ApplicationCommandOptionType.String)
                .WithRequired(i == 1)
                .WithAutocomplete(true));
        return b.Build();
    }

    private static ApplicationCommandProperties Spotcheck() =>
        new SlashCommandBuilder()
            .WithName("spotcheck")
            .WithDescription("Affiche un spotcheck (choix d'augments) pour en débattre.")
            .AddOption("id", ApplicationCommandOptionType.Integer, "Identifiant du spotcheck", isRequired: true)
            .Build();

    private static ApplicationCommandProperties Compos() =>
        new SlashCommandBuilder()
            .WithName("compos")
            .WithDescription("Synchronise les guides de compos (un salon par compo).")
            .AddOption(new SlashCommandOptionBuilder()
                .WithName("sync")
                .WithDescription("Crée uniquement les salons de compos manquants (incrémental).")
                .WithType(ApplicationCommandOptionType.SubCommand))
            .AddOption(new SlashCommandOptionBuilder()
                .WithName("rebuild")
                .WithDescription("Rafraîchit les guides, ou une seule compo (Admin/Contributeur).")
                .WithType(ApplicationCommandOptionType.SubCommand)
                .AddOption(new SlashCommandOptionBuilder()
                    .WithName("compo")
                    .WithDescription("Rebuild d'une seule compo (laisser vide = toutes).")
                    .WithType(ApplicationCommandOptionType.String)
                    .WithRequired(false)
                    .WithAutocomplete(true)))
            .Build();
}
