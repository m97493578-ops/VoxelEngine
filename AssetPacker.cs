using System.IO.Compression;
using Raylib_cs;
using static Raylib_cs.Raylib;

namespace VoxelEngine;

public static class AssetPacker
{
    private const string PackFile = "assets.pck";
    private const int AtlasTiles = 8;

    public static Texture2D LoadAtlasFromPack()
    {
        if (!File.Exists(PackFile))
            BuildDefaultPack();

        using var fs = File.OpenRead(PackFile);
        using var zip = new ZipArchive(fs, ZipArchiveMode.Read);
        var entry = zip.GetEntry("textures/atlas.png")
            ?? throw new FileNotFoundException("textures/atlas.png missing from assets.pck");

        using var ms = new MemoryStream();
        using (var entryStream = entry.Open())
            entryStream.CopyTo(ms);

        byte[] pngBytes = ms.ToArray();
        Image img = LoadImageFromMemory(".png", pngBytes);
        Texture2D tex = LoadTextureFromImage(img);
        UnloadImage(img);

        SetTextureFilter(tex, TextureFilter.Point);
        return tex;
    }

    private static void BuildDefaultPack()
    {
        Image img = GenImageColor(AtlasTiles * 16, 16, Color.Magenta);
        var rng = new Random(42);

        for (int tile = 0; tile < AtlasTiles; tile++)
        for (int px = 0; px < 16; px++)
        for (int py = 0; py < 16; py++)
        {
            int jitter = rng.Next(-14, 15);
            Color c = tile switch
            {
                0 => Shade(new Color(75, 175, 65, 255), jitter), // Grass Top
                1 => py < 4 + rng.Next(0, 3)                     // Grass Side
                     ? Shade(new Color(75, 175, 65, 255), jitter)
                     : Shade(new Color(134, 96, 67, 255), jitter),
                2 => Shade(new Color(134, 96, 67, 255), jitter), // Dirt
                3 => Shade(new Color(128, 128, 132, 255), jitter), // Stone
                4 => (py % 4 == 0)                               // Wood Planks
                     ? Shade(new Color(110, 75, 40, 255), -5)
                     : Shade(new Color(165, 118, 68, 255), jitter / 2),
                5 => Shade(new Color(225, 210, 145, 255), jitter), // Sand
                6 => (px == 0 || px == 15 || py == 0 || py == 15)  // Copper Block
                     ? new Color(145, 75, 45, 255)
                     : ((px == 2 || px == 13) && (py == 2 || py == 13))
                       ? new Color(240, 165, 115, 255)
                       : Shade(new Color(200, 110, 70, 255), jitter / 2),
                _ => Color.White
            };
            ImageDrawPixel(ref img, tile * 16 + px, py, c);
        }

        // Export to a temporary PNG, pack into assets.pck, and clean up the loose PNG
        const string tempPng = "_temp_atlas.png";
        ExportImage(img, tempPng);
        UnloadImage(img);

        using (var fs = File.Create(PackFile))
        using (var zip = new ZipArchive(fs, ZipArchiveMode.Create))
        {
            zip.CreateEntryFromFile(tempPng, "textures/atlas.png", CompressionLevel.Optimal);
        }

        File.Delete(tempPng);
    }

    private static Color Shade(Color c, int delta) => new(
        (byte)Math.Clamp(c.R + delta, 0, 255),
        (byte)Math.Clamp(c.G + delta, 0, 255),
        (byte)Math.Clamp(c.B + delta, 0, 255),
        (byte)255
    );
}
