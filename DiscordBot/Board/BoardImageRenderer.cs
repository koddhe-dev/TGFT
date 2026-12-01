using System.Collections.Concurrent;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Drawing;
using SixLabors.ImageSharp.Drawing.Processing;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;

namespace Bot.Board;

/// <summary>
/// Draws two boards face to face as a single honeycomb (combat orientation), like the site: opponent
/// flipped on top, mine below, front lines interlocking. Static position render only (Riot §11) — no
/// text, so no font dependency. Icons come from the shared images volume (CommunityDragon sync).
/// </summary>
public sealed class BoardImageRenderer(IConfiguration config, ILogger<BoardImageRenderer> logger)
{
    private const int Cols = 7;
    private const int RowsPerBoard = 4;
    private const int HexW = 96;
    private const int HexH = 104;
    private const int HGap = 6;
    private const int VGap = 6;
    private const int Margin = 20;

    private static readonly int StepX = HexW + HGap;
    private static readonly int StepY = HexH + VGap;
    private static readonly int HalfStep = StepX / 2;

    private static readonly Color Background = Color.ParseHex("0c1320");
    private static readonly Color EmptyHex = Color.ParseHex("1a2233");
    private static readonly Color FilledHex = Color.ParseHex("232f47");
    private static readonly Color HexLine = Color.ParseHex("2a3350");
    private static readonly Color Gold = Color.ParseHex("f0c040");

    private readonly string _imagesPath = config["CommunityDragon:ImagesPath"] ?? "/data/images";
    private readonly ConcurrentDictionary<string, Image<Rgba32>?> _iconCache = new();

    public byte[] Render(ResolvedScenario scenario)
    {
        int width = Cols * HexW + (Cols - 1) * HGap + HalfStep + 2 * Margin;
        int height = 2 * RowsPerBoard * HexH + (2 * RowsPerBoard - 1) * VGap + 2 * Margin;

        // Map each unit to a display cell (row 0..7 top->bottom, col 0..6 left->right).
        var cells = new Dictionary<(int row, int col), ResolvedUnit>();
        foreach (ResolvedUnit u in scenario.Opponent)
            if (TryCell(u.Pos, out int c, out int r))
                cells[(RowsPerBoard - r, Cols - 1 - c)] = u; // 180° flip: rows + cols reversed
        foreach (ResolvedUnit u in scenario.Mine)
            if (TryCell(u.Pos, out int c, out int r))
                cells[(RowsPerBoard + (r - 1), c)] = u;

        using var image = new Image<Rgba32>(width, height);
        image.Mutate(ctx =>
        {
            ctx.Fill(Background);
            for (int row = 0; row < 2 * RowsPerBoard; row++)
            {
                for (int col = 0; col < Cols; col++)
                {
                    (float x, float y) = CellXy(row, col);
                    cells.TryGetValue((row, col), out ResolvedUnit? unit);
                    DrawHex(ctx, x, y, unit is not null);
                    if (unit is not null) DrawUnit(ctx, x, y, unit);
                }
            }
        });

        using var ms = new MemoryStream();
        image.SaveAsPng(ms);
        return ms.ToArray();
    }

    private static (float x, float y) CellXy(int row, int col)
    {
        float x = Margin + col * StepX + (row % 2 == 1 ? HalfStep : 0);
        float y = Margin + row * StepY;
        return (x, y);
    }

    private static void DrawHex(IImageProcessingContext ctx, float x, float y, bool filled)
    {
        IPath hex = Hexagon(x, y, HexW, HexH);
        ctx.Fill(filled ? FilledHex : EmptyHex, hex);
        ctx.Draw(Pens.Solid(HexLine, 1.5f), hex);
    }

    private void DrawUnit(IImageProcessingContext ctx, float x, float y, ResolvedUnit unit)
    {
        int size = (int)(HexW * 0.74f);
        int ix = (int)(x + (HexW - size) / 2f);
        int iy = (int)(y + (HexH - size) / 2f);
        DrawIcon(ctx, unit.ImagePath, ix, iy, size);

        // Star pips (gold dots) above the portrait.
        int pips = Math.Clamp(unit.Star, 1, 3);
        float pipR = 4f;
        float totalW = pips * (pipR * 2 + 3) - 3;
        float startX = x + HexW / 2f - totalW / 2f;
        float pipY = y + 12f;
        for (int i = 0; i < pips; i++)
        {
            var c = new PointF(startX + pipR + i * (pipR * 2 + 3), pipY);
            ctx.Fill(Gold, new EllipsePolygon(c, pipR));
        }

        // Item icons along the bottom.
        int itemSize = (int)(HexW * 0.28f);
        int count = Math.Min(unit.ItemImagePaths.Count, 3);
        float itemsW = count * itemSize + (count - 1) * 2;
        float itx = x + HexW / 2f - itemsW / 2f;
        float ity = y + HexH - itemSize - 6;
        for (int i = 0; i < count; i++)
        {
            DrawIcon(ctx, unit.ItemImagePaths[i], (int)(itx + i * (itemSize + 2)), (int)ity, itemSize);
        }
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
                logger.LogWarning(ex, "Icon not found: {Path}", relativePath);
                return null;
            }
        });
    }

    private static IPath Hexagon(float x, float y, float w, float h)
    {
        // Pointy-top hexagon (matches the site clip-path).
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

    private static bool TryCell(string pos, out int col, out int row)
    {
        col = 0;
        row = 0;
        if (string.IsNullOrEmpty(pos) || pos.Length < 2) return false;
        char c = char.ToUpperInvariant(pos[0]);
        if (c < 'A' || c > 'G') return false;
        if (!int.TryParse(pos[1..], out row) || row < 1 || row > RowsPerBoard) return false;
        col = c - 'A';
        return true;
    }
}
