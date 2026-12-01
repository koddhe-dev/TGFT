using Application.Spotchecks;
using Domain.Spotchecks;

namespace Api.Spotchecks;

/// <summary>Stateless validation for spotcheck create/attempt payloads (ADR 0011). No is_correct:
/// the only rules are structural (a real spot, 3 slots, an author pick among the offered options).</summary>
public static class SpotcheckValidation
{
    /// <summary>Null when the create payload is valid, else a French error message.</summary>
    public static string? ValidateCreate(SpotcheckWriteDto dto)
    {
        if (!SpotcheckStage.IsValid(dto.Stage))
            return "Stage invalide (2-1, 3-2 ou 4-2).";

        if (dto.ImagePaths.Count == 0 || dto.ImagePaths.Any(string.IsNullOrWhiteSpace))
            return "Au moins une image du spot est requise.";

        if (dto.Slots.Count != 3)
            return "Trois slots d'augments sont requis.";

        var indices = dto.Slots.Select(s => s.SlotIndex).OrderBy(i => i).ToList();
        if (!indices.SequenceEqual([1, 2, 3]))
            return "Les slots doivent être indexés 1, 2 et 3.";

        if (dto.Slots.Any(s => s.FirstAugmentId <= 0))
            return "Chaque slot doit référencer un augment de premier choix.";

        if (string.IsNullOrWhiteSpace(dto.AuthorJustification))
            return "La justification de l'auteur est requise.";

        if (dto.AuthorPickAugmentId <= 0 || !OptionIds(dto).Contains(dto.AuthorPickAugmentId))
            return "Le pick de l'auteur doit être l'un des augments proposés (premier choix ou reroll renseigné).";

        return null;
    }

    /// <summary>Augment ids the author/players may pick: every first choice + each filled reroll.</summary>
    public static HashSet<long> OptionIds(SpotcheckWriteDto dto)
    {
        var ids = new HashSet<long>();
        foreach (SpotcheckSlotWriteDto s in dto.Slots)
        {
            ids.Add(s.FirstAugmentId);
            if (s.SecondAugmentId is long second) ids.Add(second);
        }
        return ids;
    }
}
