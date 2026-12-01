using System.Collections.Concurrent;
using Application.Comps;
using Application.Rendering;
using Application.Tierlists;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using SixLabors.Fonts;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Drawing;
using SixLabors.ImageSharp.Drawing.Processing;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;

namespace Infrastructure.Rendering;

/// <summary>
/// ImageSharp renderer for tierlist snapshots and comp boards (ADR 0010). Icons come from the shared
/// images volume (CommunityDragon sync, <c>image_path</c>). Text uses a system font
/// (fonts-dejavu-core in the API image); if none is found we degrade to icons only. No win rates (§11).
/// </summary>
public sealed class ImageRenderService : IImageRenderService
{
    private readonly string _imagesPath;
    private readonly ILogger<ImageRenderService> _logger;
    private readonly ConcurrentDictionary<string, Image<Rgba32>?> _iconCache = new();
    private readonly FontFamily? _fontFamily;

    // Palette — shares the site's "War Table / Hextech Gold" mood.
    private static readonly Color Background = Color.ParseHex("0c1320");
    private static readonly Color Panel = Color.ParseHex("141d2e");
    private static readonly Color PanelLine = Color.ParseHex("2a3350");
    private static readonly Color TextColor = Color.ParseHex("e8ecf4");
    private static readonly Color MutedText = Color.ParseHex("9aa4b2");
    private static readonly Color Gold = Color.ParseHex("f0c040");
    private static readonly Color EmptyHex = Color.ParseHex("1a2233");
    private static readonly Color FilledHex = Color.ParseHex("232f47");
    private static readonly Color HexLine = PanelLine; // same slate line as the panels

    // Tier rows, always drawn S→X (ADR 0010), each with its own accent colour.
    private static readonly (string Tier, Color Color)[] Tiers =
    {
        ("S", Color.ParseHex("f0c040")),
        ("A", Color.ParseHex("4caf50")),
        ("B", Color.ParseHex("4a90d9")),
        ("C", Color.ParseHex("9aa4b2")),
        ("X", Color.ParseHex("c0392b")),
    };

    public ImageRenderService(IConfiguration config, ILogger<ImageRenderService> logger)
    {
        _logger = logger;
        _imagesPath = config["CommunityDragon:ImagesPath"] ?? "/data/images";
        _fontFamily = ResolveFontFamily(logger);
    }

    // ----- Tierlists ---------------------------------------------------------

    private sealed record Entry(string? IconPath, string Name);

    public byte[] RenderAugmentTierlist(IReadOnlyList<AugmentTierDto> augments, string title) =>
        RenderTierlist(title, augments.Select(a => (a.Tier, new Entry(a.ImagePath, a.Name))));

    public byte[] RenderItemTierlist(IReadOnlyList<ItemTierDto> items, string title) =>
        RenderTierlist(title, items.Select(i => (i.Tier, new Entry(i.ImagePath, i.Name))));

    public byte[] RenderCompTierlist(IReadOnlyList<CompListItemDto> comps, string title) =>
        RenderTierlist(title, comps.Select(c => (c.Tier, new Entry(c.IconImagePath, c.Name))));

    public byte[] RenderCompAugmentTierlist(CompDetailDto comp) =>
        RenderTierlist($"{comp.Name} — Augments", comp.Augments.Select(a => (a.Tier, new Entry(a.ImagePath, a.Name))));

    public byte[] RenderCompItemTierlist(CompDetailDto comp) =>
        RenderTierlist($"{comp.Name} — Objets", comp.ItemTiers.Select(i => (i.Tier, new Entry(i.ImagePath, i.Name))));

    private const int CanvasWidth = 1000;
    private const int Pad = 24;
    private const int TitleH = 64;
    private const int LabelColW = 96;
    private const int IconSize = 64;
    private const int CellW = 84;
    private const int NameH = 34;
    private const int CellH = IconSize + 6 + NameH;
    private const int RowGap = 10;

    private byte[] RenderTierlist(string title, IEnumerable<(string Tier, Entry Entry)> entries)
    {
        var byTier = Tiers.ToDictionary(t => t.Tier, _ => new List<Entry>());
        foreach ((string tier, Entry entry) in entries)
            if (byTier.TryGetValue(tier, out List<Entry>? list)) list.Add(entry);

        int areaW = CanvasWidth - 2 * Pad - LabelColW;
        int perLine = Math.Max(1, areaW / CellW);

        // Pre-compute each row height (at least one line so empty tiers still show).
        var rowHeights = Tiers.Select(t =>
        {
            int count = byTier[t.Tier].Count;
            int lines = Math.Max(1, (count + perLine - 1) / perLine);
            return lines * CellH + 12;
        }).ToArray();

        int height = TitleH + rowHeights.Sum() + RowGap * Tiers.Length + Pad;

        using var image = new Image<Rgba32>(CanvasWidth, height);
        image.Mutate(ctx =>
        {
            ctx.Fill(Background);
            DrawTitle(ctx, title);

            int y = TitleH;
            for (int t = 0; t < Tiers.Length; t++)
            {
                (string tier, Color color) = Tiers[t];
                int rowH = rowHeights[t];
                DrawTierRow(ctx, tier, color, byTier[tier], y, rowH, perLine);
                y += rowH + RowGap;
            }
        });

        return ToPng(image);
    }

    private void DrawTierRow(IImageProcessingContext ctx, string tier, Color accent, List<Entry> entries,
        int y, int rowH, int perLine)
    {
        // Label cell.
        var labelRect = new RectangularPolygon(Pad, y, LabelColW - 8, rowH);
        ctx.Fill(accent, labelRect);
        DrawCenteredText(ctx, tier, 40, Background,
            Pad + (LabelColW - 8) / 2f, y + rowH / 2f);

        // Entries panel.
        int px = Pad + LabelColW;
        var panelRect = new RectangularPolygon(px, y, CanvasWidth - Pad - px, rowH);
        ctx.Fill(Panel, panelRect);
        ctx.Draw(Pens.Solid(PanelLine, 1f), panelRect);

        for (int i = 0; i < entries.Count; i++)
        {
            int col = i % perLine;
            int line = i / perLine;
            int cx = px + 8 + col * CellW;
            int cy = y + 6 + line * CellH;
            DrawIcon(ctx, entries[i].IconPath, cx + (CellW - IconSize) / 2 - 8, cy, IconSize);
            DrawWrappedName(ctx, entries[i].Name, cx - 8, cy + IconSize + 4, CellW, NameH);
        }
    }

    // ----- Comp board --------------------------------------------------------

    private const int Cols = 7;
    private const int Rows = 4;
    private const int HexW = 96;
    private const int HexH = 104;
    private const int HGap = 6;
    private const int VGap = 6;
    private const int BoardMargin = 20;
    private const int BoardTitleH = 52;
    private static readonly int StepX = HexW + HGap;
    private static readonly int StepY = HexH + VGap;
    private static readonly int HalfStep = StepX / 2;

    public byte[] RenderCompBoard(CompDetailDto comp)
    {
        int width = Cols * HexW + (Cols - 1) * HGap + HalfStep + 2 * BoardMargin;
        int height = BoardTitleH + Rows * HexH + (Rows - 1) * VGap + 2 * BoardMargin;

        // Place units: explicit board_pos first, then fill free cells top-to-bottom.
        var cells = new Dictionary<(int row, int col), CompUnitDto>();
        var unplaced = new List<CompUnitDto>();
        foreach (CompUnitDto u in comp.Units)
        {
            if (TryCell(u.BoardPos, out int c, out int r) && !cells.ContainsKey((r, c)))
                cells[(r, c)] = u;
            else
                unplaced.Add(u);
        }
        if (unplaced.Count > 0)
        {
            var queue = new Queue<CompUnitDto>(unplaced);
            for (int r = 0; r < Rows && queue.Count > 0; r++)
                for (int c = 0; c < Cols && queue.Count > 0; c++)
                    if (!cells.ContainsKey((r, c))) cells[(r, c)] = queue.Dequeue();
        }

        using var image = new Image<Rgba32>(width, height);
        image.Mutate(ctx =>
        {
            ctx.Fill(Background);
            DrawCenteredText(ctx, comp.Name, 30, TextColor, width / 2f, BoardTitleH / 2f + 4);

            for (int row = 0; row < Rows; row++)
            {
                for (int col = 0; col < Cols; col++)
                {
                    (float x, float y) = CellXy(row, col);
                    cells.TryGetValue((row, col), out CompUnitDto? unit);
                    DrawHex(ctx, x, y, unit is not null, unit?.IsCarry ?? false);
                    if (unit is not null) DrawBoardUnit(ctx, x, y, unit);
                }
            }
        });

        return ToPng(image);
    }

    private static (float x, float y) CellXy(int row, int col)
    {
        float x = BoardMargin + col * StepX + (row % 2 == 1 ? HalfStep : 0);
        float y = BoardTitleH + BoardMargin + row * StepY;
        return (x, y);
    }

    private static void DrawHex(IImageProcessingContext ctx, float x, float y, bool filled, bool carry)
    {
        IPath hex = Hexagon(x, y, HexW, HexH);
        ctx.Fill(filled ? FilledHex : EmptyHex, hex);
        ctx.Draw(Pens.Solid(carry ? Gold : HexLine, carry ? 3.5f : 1.5f), hex);
    }

    private void DrawBoardUnit(IImageProcessingContext ctx, float x, float y, CompUnitDto unit)
    {
        int size = (int)(HexW * 0.74f);
        int ix = (int)(x + (HexW - size) / 2f);
        int iy = (int)(y + (HexH - size) / 2f);
        DrawIcon(ctx, unit.ImagePath, ix, iy, size);

        int pips = Math.Clamp(unit.StarLevel, 1, 3);
        const float pipR = 4f;
        float totalW = pips * (pipR * 2 + 3) - 3;
        float startX = x + HexW / 2f - totalW / 2f;
        float pipY = y + 12f;
        for (int i = 0; i < pips; i++)
            ctx.Fill(Gold, new EllipsePolygon(new PointF(startX + pipR + i * (pipR * 2 + 3), pipY), pipR));

        // Items along the bottom (ordered by priority in the DTO).
        int itemSize = (int)(HexW * 0.28f);
        int count = Math.Min(unit.Items.Count, 3);
        float itemsW = count * itemSize + Math.Max(0, count - 1) * 2;
        float itx = x + HexW / 2f - itemsW / 2f;
        float ity = y + HexH - itemSize - 6;
        for (int i = 0; i < count; i++)
            DrawIcon(ctx, unit.Items[i].ImagePath, (int)(itx + i * (itemSize + 2)), (int)ity, itemSize);
    }

    private static IPath Hexagon(float x, float y, float w, float h)
    {
        var points = new PointF[]
        {
            new(x + w / 2f, y),
            new(x + w, y + h * 0.25f),
            new(x + w, y + h * 0.75f),
            new(x + w / 2f, y + h),
            new(x, y + h * 0.75f),
            new(x, y + h * 0.25f),
        };
        return new Polygon(new LinearLineSegment(points));
    }

    private static bool TryCell(string? pos, out int col, out int row)
    {
        col = 0;
        row = 0;
        if (string.IsNullOrEmpty(pos) || pos.Length < 2) return false;
        char c = char.ToUpperInvariant(pos[0]);
        if (c < 'A' || c > 'G') return false;
        if (!int.TryParse(pos[1..], out int r) || r < 1 || r > Rows) return false;
        col = c - 'A';
        row = r - 1;
        return true;
    }

    // ----- Shared drawing helpers -------------------------------------------

    private void DrawTitle(IImageProcessingContext ctx, string title)
    {
        ctx.Fill(Panel, new RectangularPolygon(0, 0, CanvasWidth, TitleH));
        ctx.Draw(Pens.Solid(PanelLine, 1f), new RectangularPolygon(0, 0, CanvasWidth, TitleH));
        if (_fontFamily is null) return;
        var options = new RichTextOptions(_fontFamily.Value.CreateFont(30, FontStyle.Bold))
        {
            Origin = new PointF(Pad, TitleH / 2f),
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        ctx.DrawText(options, title, TextColor);
    }

    private void DrawCenteredText(IImageProcessingContext ctx, string text, float size, Color color, float cx, float cy)
    {
        if (_fontFamily is null) return;
        var options = new RichTextOptions(_fontFamily.Value.CreateFont(size, FontStyle.Bold))
        {
            Origin = new PointF(cx, cy),
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        ctx.DrawText(options, text, color);
    }

    private void DrawWrappedName(IImageProcessingContext ctx, string name, float x, float y, float width, float maxH)
    {
        if (_fontFamily is null) return;
        var options = new RichTextOptions(_fontFamily.Value.CreateFont(14, FontStyle.Regular))
        {
            Origin = new PointF(x + width / 2f, y),
            VerticalAlignment = VerticalAlignment.Top,
            HorizontalAlignment = HorizontalAlignment.Center,
            WrappingLength = width - 4,
            LineSpacing = 1.05f,
        };
        // Cap to keep two lines at most.
        string shown = name.Length > 26 ? name[..25] + "…" : name;
        ctx.DrawText(options, shown, MutedText);
    }

    private void DrawIcon(IImageProcessingContext ctx, string? relativePath, int x, int y, int size)
    {
        if (string.IsNullOrEmpty(relativePath)) return;
        Image<Rgba32>? icon = LoadIcon(relativePath, size);
        if (icon is not null) ctx.DrawImage(icon, new Point(x, y), 1f);
    }

    private Image<Rgba32>? LoadIcon(string relativePath, int size)
    {
        string key = $"{relativePath}@{size}";
        return _iconCache.GetOrAdd(key, _ =>
        {
            try
            {
                string full = System.IO.Path.Combine(_imagesPath, relativePath);
                Image<Rgba32> img = Image.Load<Rgba32>(full);
                img.Mutate(c => c.Resize(size, size));
                return img;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Icon not found for render: {Path}", relativePath);
                return null;
            }
        });
    }

    private static byte[] ToPng(Image<Rgba32> image)
    {
        using var ms = new MemoryStream();
        image.SaveAsPng(ms);
        return ms.ToArray();
    }

    /// <summary>Pick a usable sans-serif system font (DejaVu in the container, common ones on dev).</summary>
    private static FontFamily? ResolveFontFamily(ILogger logger)
    {
        string[] preferred = { "DejaVu Sans", "Noto Sans", "Liberation Sans", "Arial", "Segoe UI" };
        foreach (string name in preferred)
            if (SystemFonts.TryGet(name, out FontFamily family))
                return family;

        var families = SystemFonts.Families.ToList();
        if (families.Count == 0)
        {
            logger.LogWarning("No system font found — rendered images will show icons without text labels.");
            return null;
        }
        return families[0];
    }
}
