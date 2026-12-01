using Application.Comps;
using Application.Tierlists;

namespace Application.Rendering;

/// <summary>
/// Renders PNG snapshots from local CommunityDragon icons (ADR 0010). Lives behind a port so the API
/// stays thin and the same rendering can be reused by the web later. No win rates ever (charter §11).
/// </summary>
public interface IImageRenderService
{
    /// <summary>S→X rows of the augment tierlist, each entry = icon + name.</summary>
    byte[] RenderAugmentTierlist(IReadOnlyList<AugmentTierDto> augments, string title);

    /// <summary>S→X rows of an item-category tierlist, each entry = icon + name.</summary>
    byte[] RenderItemTierlist(IReadOnlyList<ItemTierDto> items, string title);

    /// <summary>S→X rows of the comps tierlist, each entry = comp icon + name.</summary>
    byte[] RenderCompTierlist(IReadOnlyList<CompListItemDto> comps, string title);

    /// <summary>A single hexagonal board for a comp: units, stars, carry highlighted, items per carry.</summary>
    byte[] RenderCompBoard(CompDetailDto comp);

    /// <summary>The comp's own augment tierlist (S→X) as an image.</summary>
    byte[] RenderCompAugmentTierlist(CompDetailDto comp);

    /// <summary>The comp's own item tierlist (S→X) as an image.</summary>
    byte[] RenderCompItemTierlist(CompDetailDto comp);
}
