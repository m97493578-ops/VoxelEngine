using System.Numerics;
using Raylib_cs;
using static Raylib_cs.Raylib;

namespace VoxelEngine;

public class VoxelChunk : IDisposable
{
    public const int Size = 16;
    private readonly byte[,,] _blocks = new byte[Size, Size, Size];
    private Mesh _mesh;
    private bool _hasMesh = false;
    public bool IsDirty { get; private set; } = true;

    public static readonly string[] BlockNames = { "Air", "Grass", "Stone", "Wood", "Sand", "Copper" };
    public static readonly Color[] BlockColors = {
        Color.Blank,
        new(70, 180, 70, 255),
        new(130, 130, 135, 255),
        new(160, 110, 60, 255),
        new(225, 210, 145, 255),
        new(205, 115, 75, 255)
    };

    private static readonly Vector3[] Normals = {
        new(0, 1, 0), new(0, -1, 0), new(-1, 0, 0),
        new(1, 0, 0), new(0, 0, 1),  new(0, 0, -1)
    };

    private static readonly Vector3[,] FaceVerts = {
        { new(0,1,0), new(0,1,1), new(1,1,1), new(1,1,0) }, // Top (+Y)
        { new(0,0,1), new(0,0,0), new(1,0,0), new(1,0,1) }, // Bottom (-Y)
        { new(0,0,0), new(0,0,1), new(0,1,1), new(0,1,0) }, // Left (-X)
        { new(1,0,1), new(1,0,0), new(1,1,0), new(1,1,1) }, // Right (+X)
        { new(0,0,1), new(1,0,1), new(1,1,1), new(0,1,1) }, // Front (+Z)
        { new(1,0,0), new(0,0,0), new(0,1,0), new(1,1,0) }  // Back (-Z)
    };

    // UV corners matching our FaceVerts winding order (bottom-left, bottom-right, top-right, top-left)
    private static readonly Vector2[] QuadUVs = {
        new(0f, 1f), new(1f, 1f), new(1f, 0f), new(0f, 0f)
    };

    private static readonly byte[] FaceShade = { 255, 130, 190, 210, 230, 170 };
    private const int AtlasTiles = 8;

    public static Texture2D LoadOrGenerateAtlas()
    {
        const string path = "atlas.png";
        if (!File.Exists(path))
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
                    6 => (px == 0 || px == 15 || py == 0 || py == 15)  // Copper Block border
                         ? new Color(145, 75, 45, 255)
                         : ((px == 2 || px == 13) && (py == 2 || py == 13)) // Corner rivets
                           ? new Color(240, 165, 115, 255)
                           : Shade(new Color(200, 110, 70, 255), jitter / 2),
                    _ => Color.White
                };
                ImageDrawPixel(ref img, tile * 16 + px, py, c);
            }

            ExportImage(img, path);
            UnloadImage(img);
        }

        Texture2D tex = LoadTexture(path);
        SetTextureFilter(tex, TextureFilter.Point); // Crisp pixel art, zero blur!
        return tex;
    }

    private static Color Shade(Color c, int delta) => new(
        (byte)Math.Clamp(c.R + delta, 0, 255),
        (byte)Math.Clamp(c.G + delta, 0, 255),
        (byte)Math.Clamp(c.B + delta, 0, 255),
        (byte)255
    );

    private static int GetTileIndex(byte block, int face) => block switch
    {
        1 => face == 0 ? 0 : (face == 1 ? 2 : 1), // Grass: Top=0, Bottom=2, Sides=1
        2 => 3, // Stone
        3 => 4, // Wood
        4 => 5, // Sand
        5 => 6, // Copper
        _ => 7
    };

    public void GenerateTerrain()
    {
        for (int x = 0; x < Size; x++)
        for (int z = 0; z < Size; z++)
        {
            int height = (int)(MathF.Sin(x * 0.35f) * 3f + MathF.Cos(z * 0.35f) * 3f) + 6;
            for (int y = 0; y < Size; y++)
            {
                if (y < height - 2) _blocks[x, y, z] = 3;      // Wood/Sub-layer
                else if (y < height) _blocks[x, y, z] = 2;     // Stone
                else if (y == height) _blocks[x, y, z] = 1;    // Grass
            }
        }
        IsDirty = true;
    }

    public void SetBlock(int x, int y, int z, byte id)
    {
        if (x < 0 || y < 0 || z < 0 || x >= Size || y >= Size || z >= Size) return;
        _blocks[x, y, z] = id;
        IsDirty = true;
    }

    public bool IsSolid(int x, int y, int z)
    {
        if (x < 0 || y < 0 || z < 0 || x >= Size || y >= Size || z >= Size)
            return false;
        return _blocks[x, y, z] != 0;
    }

    public void RebuildIfDirty()
    {
        if (!IsDirty) return;
        if (_hasMesh) UnloadMesh(_mesh);

        var verts = new List<Vector3>();
        var norms = new List<Vector3>();
        var uvs = new List<Vector2>();
        var colors = new List<Color>();
        int[] triOrder = { 0, 1, 2, 0, 2, 3 };
        float tileW = 1f / AtlasTiles;

        for (int x = 0; x < Size; x++)
        for (int y = 0; y < Size; y++)
        for (int z = 0; z < Size; z++)
        {
            byte block = _blocks[x, y, z];
            if (block == 0) continue;

            for (int f = 0; f < 6; f++)
            {
                int nx = x + (int)Normals[f].X;
                int ny = y + (int)Normals[f].Y;
                int nz = z + (int)Normals[f].Z;
                if (IsSolid(nx, ny, nz)) continue;

                byte shade = FaceShade[f];
                Color tint = new(shade, shade, shade, (byte)255);
                int tile = GetTileIndex(block, f);
                float uOffset = tile * tileW;

                Vector3 blockPos = new(x, y, z);
                foreach (int idx in triOrder)
                {
                    verts.Add(blockPos + FaceVerts[f, idx]);
                    norms.Add(Normals[f]);
                    uvs.Add(new Vector2(uOffset + QuadUVs[idx].X * tileW, QuadUVs[idx].Y));
                    colors.Add(tint);
                }
            }
        }

        _mesh = new Mesh(verts.Count, verts.Count / 3);
        _mesh.AllocVertices();
        _mesh.AllocNormals();
        _mesh.AllocTexCoords();
        _mesh.AllocColors();

        verts.CopyTo(_mesh.VerticesAs<Vector3>());
        norms.CopyTo(_mesh.NormalsAs<Vector3>());
        uvs.CopyTo(_mesh.TexCoordsAs<Vector2>());
        colors.CopyTo(_mesh.ColorsAs<Color>());

        UploadMesh(ref _mesh, false);
        _hasMesh = true;
        IsDirty = false;
    }

    public void Draw(Material material, Matrix4x4 transform)
    {
        if (_hasMesh)
            DrawMesh(_mesh, material, transform);
    }

    public void Dispose()
    {
        if (_hasMesh)
            UnloadMesh(_mesh);
    }
}
