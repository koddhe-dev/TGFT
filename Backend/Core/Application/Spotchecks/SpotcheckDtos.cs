namespace Application.Spotchecks;

// DTOs for the augment-choice Spotcheck (ADR 0011). No is_correct anywhere: a spot has no single
// right answer — players pick + justify, then compare. Author's pick/justification and other
// players' justifications are exposed ONLY after the caller has played (see the controller gate).

// ---- Read: augment card -----------------------------------------------------

/// <summary>One augment as a TFT choice card: name + effect text + icon (ADR 0011 §3). Rarity drives
/// the card frame tint (1 silver, 2 gold, 3 prismatic), never a win rate (charter §11).</summary>
public sealed record SpotcheckAugmentDto(
    long AugmentId, string DdragonId, string Name, string? EffectText, string? ImagePath, int? Rarity);

/// <summary>A proposed slot: the first-choice augment and its optional reroll (null = "reroll inconnu").</summary>
public sealed record SpotcheckSlotDto(int SlotIndex, SpotcheckAugmentDto First, SpotcheckAugmentDto? Second);

// ---- Read: list & detail ----------------------------------------------------

public sealed record SpotcheckListItemDto(
    long Id, string Stage, string? Title, string? FirstImagePath,
    int AttemptCount, bool Played, DateTime CreatedAt, string? CreatedByName);

/// <summary>The playable view: spot images + stage + the 3 slots. Does NOT include the author pick
/// or any justification — those come from the justifications endpoint, only after playing. When the
/// caller has already played, their own pick + reasoning are echoed back so they can edit them.</summary>
public sealed record SpotcheckDetailDto(
    long Id, long GameVersionId, string Stage, string? Title, string? Prompt,
    IReadOnlyList<string> Images, IReadOnlyList<SpotcheckSlotDto> Slots,
    DateTime CreatedAt, string? CreatedByName, bool Played,
    long? MyChosenAugmentId = null, string? MyJustification = null,
    bool IsOwner = false);

// ---- Read: justifications (post-play) ---------------------------------------

/// <summary>One opinion: an augment pick + the reasoning. The author's is flagged and shown first.</summary>
public sealed record SpotcheckJustificationDto(
    string? UserName, bool IsAuthor, long ChosenAugmentId, string ChosenName,
    string? ChosenImagePath, string Justification, DateTime CreatedAt);

/// <summary>Author first, then every player's attempt. Ordered for the debate view.</summary>
public sealed record SpotcheckJustificationsDto(
    SpotcheckJustificationDto Author, IReadOnlyList<SpotcheckJustificationDto> Others);

// ---- Write ------------------------------------------------------------------

public sealed record SpotcheckSlotWriteDto(int SlotIndex, long FirstAugmentId, long? SecondAugmentId);

public sealed record SpotcheckWriteDto(
    long GameVersionId, string Stage, string? Title, string? Prompt,
    IReadOnlyList<string> ImagePaths, IReadOnlyList<SpotcheckSlotWriteDto> Slots,
    long AuthorPickAugmentId, string AuthorJustification);

public sealed record SpotcheckAttemptWriteDto(long ChosenAugmentId, string Justification);
