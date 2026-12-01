using Api.Spotchecks;
using Application.Spotchecks;
using Domain.Spotchecks;
using Xunit;

namespace Tests;

/// <summary>Structural validation of the augment Spotcheck create payload (ADR 0011). No is_correct.</summary>
public sealed class SpotcheckValidationTests
{
    // Slots: 1 -> (10, reroll 11), 2 -> (20, no reroll), 3 -> (30, reroll 31). Options = {10,11,20,30,31}.
    private static SpotcheckWriteDto Valid(
        long authorPick = 10, string stage = "2-1", int imageCount = 1, long firstOfSlot1 = 10) =>
        new(
            GameVersionId: 1,
            Stage: stage,
            Title: "t",
            Prompt: null,
            ImagePaths: Enumerable.Range(0, imageCount).Select(i => $"spotchecks/{i}.png").ToList(),
            Slots:
            [
                new SpotcheckSlotWriteDto(1, firstOfSlot1, 11),
                new SpotcheckSlotWriteDto(2, 20, null),
                new SpotcheckSlotWriteDto(3, 30, 31),
            ],
            AuthorPickAugmentId: authorPick,
            AuthorJustification: "because");

    [Fact]
    public void Valid_payload_passes() => Assert.Null(SpotcheckValidation.ValidateCreate(Valid()));

    [Fact]
    public void Author_pick_may_be_a_reroll_second() =>
        Assert.Null(SpotcheckValidation.ValidateCreate(Valid(authorPick: 31)));

    [Fact]
    public void Missing_image_fails() =>
        Assert.NotNull(SpotcheckValidation.ValidateCreate(Valid(imageCount: 0)));

    [Theory]
    [InlineData("1-1")]
    [InlineData("")]
    [InlineData("2_1")]
    public void Invalid_stage_fails(string stage) =>
        Assert.NotNull(SpotcheckValidation.ValidateCreate(Valid(stage: stage)));

    [Fact]
    public void Author_pick_not_in_options_fails() =>
        Assert.NotNull(SpotcheckValidation.ValidateCreate(Valid(authorPick: 999)));

    [Fact]
    public void Missing_first_choice_fails()
    {
        SpotcheckWriteDto dto = Valid(firstOfSlot1: 0);
        Assert.NotNull(SpotcheckValidation.ValidateCreate(dto));
    }

    [Fact]
    public void Wrong_slot_count_fails()
    {
        SpotcheckWriteDto dto = Valid() with { Slots = [new SpotcheckSlotWriteDto(1, 10, null)] };
        Assert.NotNull(SpotcheckValidation.ValidateCreate(dto));
    }

    [Fact]
    public void Empty_justification_fails()
    {
        SpotcheckWriteDto dto = Valid() with { AuthorJustification = "  " };
        Assert.NotNull(SpotcheckValidation.ValidateCreate(dto));
    }

    [Theory]
    [InlineData("2-1", true)]
    [InlineData("3-2", true)]
    [InlineData("4-2", true)]
    [InlineData("5-1", false)]
    [InlineData(null, false)]
    public void Stage_validity(string? stage, bool expected) =>
        Assert.Equal(expected, SpotcheckStage.IsValid(stage));
}
