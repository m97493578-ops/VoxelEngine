using System.Numerics;
using Raylib_cs;
using static Raylib_cs.Raylib;

namespace VoxelEngine;

public class VoxelChunk : IDisposable
{
    public const int Size = 16;
    public readonly int ChunkX;
    public readonly int ChunkZ;

    private readonly byte[,,] _blocks = new byte[Size, Size, Size];
    private Mesh _mesh;
    private bool _hasMesh = false;
    public bool IsDirty { get; set; } = true;

    public static readonly string[] BlockNames = { "Air", "Grass", "Stone", "Wood", "Sand", "Copper", "Dirt" };
    public static readonly Color[] BlockColors = {
        Color.Blank,
        new(70, 180, 70, 255),   // 1: Grass
        new(130, 130, 135, 255), // 2: Stone
        new(160, 110, 60, 255),  // 3: Wood
        new(225, 210, 145, 255), // 4: Sand
        new(205, 115, 75, 255),  // 5: Copper
        new(134, 96, 67, 255)    // 6: Dirt
    };

    private static readonly Vector3[] Normals = {
        new(0, 1, 0), new(0, -1, 0), new(-1, 0, 0),
        new(1, 0, 0), new(0, 0, 1),  new(0, 0, -1)
    };

    private static readonly Vector3[,] FaceVerts = {
        { new(0,1,0), new(0,1,1), new(1,1,1), new(1,1,0) },
        { new(0,0,1), new(0,0,0), new(1,0,0), new(1,0,1) },
        { new(0,0,0), new(0,0,1), new(0,1,1), new(0,1,0) },
        { new(1,0,1), new(1,0,0), new(1,1,0), new(1,1,1) },
        { new(0,0,1), new(1,0,1), new(1,1,1), new(0,1,1) },
        { new(1,0,0), new(0,0,0), new(0,1,0), new(1,1,0) }
    };

    private static readonly Vector2[] QuadUVs = {
        new(0f, 1f), new(1f, 1f), new(1f, 0f), new(0f, 0f)
    };

    private static readonly byte[] FaceShade = { 255, 130, 190, 210, 230, 170 };
    private const int AtlasTiles = 8;

    public VoxelChunk(int chunkX, int chunkZ)
    {
        ChunkX = chunkX;
        ChunkZ = chunkZ;
    }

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
                         : ((px == 2 || px == 13) && (py == 2 || py == 13))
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
        SetTextureFilter(tex, TextureFilter.Point);
        return tex;
    }

    private static Color Shade(Color c, int delta) => new(
        (byte)Math.Clamp(c.R + delta, 0, 255),
        (byte)Math.Clamp(c.G + delta, 0, 255),
        (byte)Math.Clamp(c.B + delta, 0, 255),
        (byte)255
    );

    public static int GetTileIndex(byte block, int face) => block switch
    {
        1 => face == 0 ? 0 : (face == 1 ? 2 : 1),
        2 => 3,
        3 => 4,
        4 => 5,
        5 => 6,
        6 => 2,
        _ => 7
    };

    public void GenerateTerrain()
    {
        for (int x = 0; x < Size; x++)
        for (int z = 0; z < Size; z++)
        {
            int wx = ChunkX * Size + x;
            int wz = ChunkZ * Size + z;

            // Layered sine waves for seamless multi-chunk rolling hills
            float h = MathF.Sin(wx * 0.12f) * 3.5f + MathF.Cos(wz * 0.12f) * 3.5f
                    + MathF.Sin((wx + wz) * 0.05f) * 2.5f + 7f;
            int height = Math.Clamp((int)h, 1, Size - 2);

            for (int y = 0; y < Size; y++)
            {
                if (y < height - 2) _blocks[x, y, z] = 2;      // Stone
                else if (y < height) _blocks[x, y, z] = 6;     // Dirt
                else if (y == height) _blocks[x, y, z] = 1;    // Grass
            }
        }
        IsDirty = true;
    }

    public void SetLocalBlock(int x, int y, int z, byte id)
    {
        if (x < 0 || y < 0 || z < 0 || x >= Size || y >= Size || z >= Size) return;
        _blocks[x, y, z] = id;
        IsDirty = true;
    }

    public byte GetLocalBlock(int x, int y, int z)
    {
        if (x < 0 || y < 0 || z < 0 || x >= Size || y >= Size || z >= Size) return 0;
        return _blocks[x, y, z];
    }

    public void RebuildIfDirty(Func<int, int, int, bool> isWorldSolid)
    {
        if (!IsDirty) return;
        if (_hasMesh) UnloadMesh(_mesh);

        var verts = new List<Vector3>();
        var norms = new List<Vector3>();
        var uvs = new List<Vector2>();
        var colors = new List<Color>();
        int[] triOrder = { 0, 1, 2, 0, 2, 3 };
        float tileW = 1f / AtlasTiles;

        int worldOffsetX = ChunkX * Size;
        int worldOffsetZ = ChunkZ * Size;

        for (int x = 0; x < Size; x++)
        for (int y = 0; y < Size; y++)
        for (int z = 0; z < Size; z++)
        {
            byte block = _blocks[x, y, z];
            if (block == 0) continue;

            for (int f = 0; f < 6; f++)
            {
                int wx = worldOffsetX + x + (int)Normals[f].X;
                int wy = y + (int)Normals[f].Y;
                int wz = worldOffsetZ + z + (int)Normals[f].Z;

                // Cull faces across chunk borders too!
                if (isWorldSolid(wx, wy, wz)) continue;

                byte shade = FaceShade[f];
                Color tint = new(shade, shade, shade, (byte)255);
                int tile = GetTileIndex(block, f);
                float uOffset = tile * tileW;

                Vector3 blockPos = new(worldOffsetX + x, y, worldOffsetZ + z);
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

    public void Draw(Material material)
    {
        if (_hasMesh && _mesh.VertexCount > 0)
            DrawMesh(_mesh, material, Matrix4x4.Identity);
    }

    public void Dispose()
    {
        if (_hasMesh)
            UnloadMesh(_mesh);
    }
}
