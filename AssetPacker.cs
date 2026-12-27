using System.IO.Compression;
using System.Reflection;
using Raylib_cs;
using static Raylib_cs.Raylib;

namespace VoxelEngine;

public static class AssetPacker
{
    private const string PackFile = "assets.pck";
    public const int AtlasTiles = 25;

    public static Texture2D LoadAtlasFromPack()
    {
#if BROWSER
        using Stream? stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(PackFile);
        if (stream != null)
        {
            using var zip = new ZipArchive(stream, ZipArchiveMode.Read);
            var entry = zip.GetEntry("textures/atlas.png");
            if (entry != null)
            {
                using var ms = new MemoryStream();
                using (var entryStream = entry.Open())
                    entryStream.CopyTo(ms);

                Image img = LoadImageFromMemory(".png", ms.ToArray());
                Texture2D tex = LoadTextureFromImage(img);
                UnloadImage(img);
                SetTextureFilter(tex, TextureFilter.Point);
                return tex;
            }
        }

        // Fallback: generate atlas directly in memory if assets.pck wasn't embedded
        Image generated = GenerateAtlasImage();
        Texture2D fallbackTex = LoadTextureFromImage(generated);
        UnloadImage(generated);
        SetTextureFilter(fallbackTex, TextureFilter.Point);
        return fallbackTex;
#else
        if (!File.Exists(PackFile))
            BuildDefaultPack();

        using var fs = File.OpenRead(PackFile);
        using var zip = new ZipArchive(fs, ZipArchiveMode.Read);
        var entry = zip.GetEntry("textures/atlas.png");
        if (entry == null)
        {
            zip.Dispose();
            fs.Dispose();
            File.Delete(PackFile);
            BuildDefaultPack();
            return LoadAtlasFromPack();
        }

        using var ms = new MemoryStream();
        using (var entryStream = entry.Open())
            entryStream.CopyTo(ms);

        Image img = LoadImageFromMemory(".png", ms.ToArray());
        if (img.Width != AtlasTiles * 16)
        {
            UnloadImage(img);
            zip.Dispose();
            fs.Dispose();
            File.Delete(PackFile);
            return LoadAtlasFromPack();
        }
        Texture2D tex = LoadTextureFromImage(img);
        UnloadImage(img);

        SetTextureFilter(tex, TextureFilter.Point);
        return tex;
#endif
    }

    private static Image GenerateAtlasImage()
    {
        Image img = GenImageColor(AtlasTiles * 16, 16, Color.Blank);
        var rng = new Random(42);

        for (int tile = 0; tile < AtlasTiles; tile++)
        for (int px = 0; px < 16; px++)
        for (int py = 0; py < 16; py++)
        {
            int jitter = rng.Next(-14, 15);
            Color c = tile switch
            {
                0 => Shade(new Color(75, 175, 65, 255), jitter),
                1 => py < 4 + rng.Next(0, 3)
                     ? Shade(new Color(75, 175, 65, 255), jitter)
                     : Shade(new Color(134, 96, 67, 255), jitter),
                2 => Shade(new Color(134, 96, 67, 255), jitter),
                3 => Shade(new Color(128, 128, 132, 255), jitter),
                4 => (py % 4 == 0)
                     ? Shade(new Color(110, 75, 40, 255), -5)
                     : Shade(new Color(165, 118, 68, 255), jitter / 2),
                5 => Shade(new Color(225, 210, 145, 255), jitter),
                6 => (px == 0 || px == 15 || py == 0 || py == 15)
                     ? new Color(145, 75, 45, 255)
                     : Shade(new Color(200, 110, 70, 255), jitter / 2),
                7 => (px % 3 == 0)
                     ? Shade(new Color(72, 50, 30, 255), jitter / 2)
                     : Shade(new Color(102, 72, 42, 255), jitter),
                8 => ((px + py) % 3 == 0)
                     ? new Color(40, 115, 35, 255)
                     : Shade(new Color(58, 148, 48, 255), jitter),
                9 => (px % 4 == 0 || py % 4 == 0)
                     ? new Color(85, 55, 30, 255)
                     : Shade(new Color(175, 125, 72, 255), jitter / 2),
                10 => DrawStickPixel(px, py),
                11 => DrawToolPixel(px, py, new Color(165, 118, 68, 255), 0),
                12 => DrawToolPixel(px, py, new Color(165, 118, 68, 255), 1),
                13 => DrawToolPixel(px, py, new Color(165, 118, 68, 255), 2),
                14 => DrawToolPixel(px, py, new Color(135, 135, 142, 255), 0),
                15 => DrawToolPixel(px, py, new Color(135, 135, 142, 255), 1),
                16 => DrawTorchPixel(px, py),
                17 => DrawIngotPixel(px, py, new Color(215, 120, 75, 255)),
                18 => DrawToolPixel(px, py, new Color(215, 120, 75, 255), 0),
                19 => DrawToolPixel(px, py, new Color(215, 120, 75, 255), 1),
                20 => DrawFurnaceFrontPixel(px, py, lit: false),
                21 => DrawFurnaceSidePixel(px, py),
                22 => DrawFurnaceFrontPixel(px, py, lit: true),
                23 => DrawChestPixel(px, py, front: false),
                24 => DrawChestPixel(px, py, front: true),
                _ => Color.Blank
            };
            ImageDrawPixel(ref img, tile * 16 + px, py, c);
        }

        return img;
    }

    private static void BuildDefaultPack()
    {
        Image img = GenerateAtlasImage();
        const string tempPng = "_temp_atlas.png";
        ExportImage(img, tempPng);
        UnloadImage(img);

        using (var fs = File.Create(PackFile))
        using (var zip = new ZipArchive(fs, ZipArchiveMode.Create))
            zip.CreateEntryFromFile(tempPng, "textures/atlas.png", CompressionLevel.Optimal);

        File.Delete(tempPng);
    }

    private static Color DrawIngotPixel(int x, int y, Color col)
    {
        if (x >= 3 && x <= 12 && y >= 5 && y <= 10)
        {
            if (y == 5 || x == 3) return Shade(col, 35);
            if (y == 10 || x == 12) return Shade(col, -35);
            return col;
        }
        return Color.Blank;
    }

    private static Color DrawFurnaceSidePixel(int x, int y)
    {
        int border = (x == 0 || x == 15 || y == 0 || y == 15) ? -25 : 0;
        return Shade(new Color(115, 115, 120, 255), border + ((x + y) % 3 == 0 ? -10 : 5));
    }

    private static Color DrawFurnaceFrontPixel(int x, int y, bool lit)
    {
        if (x >= 4 && x <= 11 && y >= 3 && y <= 6)
            return new Color(35, 35, 38, 255);

        if (x >= 4 && x <= 11 && y >= 10 && y <= 13)
        {
            if (!lit) return new Color(35, 35, 38, 255);
            return y >= 12 ? new Color(255, 215, 90, 255) : new Color(255, 115, 30, 255);
        }

        return DrawFurnaceSidePixel(x, y);
    }

    private static Color DrawChestPixel(int x, int y, bool front)
    {
        if (front && x >= 7 && x <= 8 && y >= 5 && y <= 8) return new Color(200, 200, 205, 255); // Latch
        if (x == 0 || x == 15 || y == 0 || y == 15 || y == 5) return new Color(70, 45, 22, 255);
        return Shade(new Color(160, 105, 45, 255), x % 4 == 0 ? -18 : 0);
    }

    private static Color DrawTorchPixel(int x, int y)
    {
        if (x >= 7 && x <= 8)
        {
            if (y >= 2 && y <= 3) return new Color(255, 245, 140, 255);
            if (y >= 4 && y <= 5) return new Color(255, 140, 30, 255);
            if (y >= 6 && y <= 14) return new Color(135, 92, 48, 255);
        }
        return Color.Blank;
    }

    private static Color DrawStickPixel(int x, int y)
    {
        if (Math.Abs((15 - x) - y) <= 1 && x >= 3 && x <= 12)
            return new Color(130, 90, 48, 255);
        return Color.Blank;
    }

    private static Color DrawToolPixel(int x, int y, Color headCol, int type)
    {
        bool handle = Math.Abs((15 - x) - y) <= 1 && x >= 2 && x <= 10 && y >= 5;
        if (type == 0 && (y == 2 || y == 3) && x >= 4 && x <= 13) return headCol;
        if (type == 1 && x >= 9 && x <= 13 && y >= 2 && y <= 7) return headCol;
        if (type == 2 && Math.Abs((15 - x) - y) <= 1 && x >= 6 && x <= 13) return headCol;
        return handle ? new Color(115, 78, 40, 255) : Color.Blank;
    }

    private static Color Shade(Color c, int delta) => new(
        (byte)Math.Clamp(c.R + delta, 0, 255),
        (byte)Math.Clamp(c.G + delta, 0, 255),
        (byte)Math.Clamp(c.B + delta, 0, 255),
        (byte)255
    );
}
