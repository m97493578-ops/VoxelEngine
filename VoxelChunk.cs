using System.Numerics;
using Raylib_cs;
using static Raylib_cs.Raylib;

namespace VoxelEngine;

public class VoxelChunk : IDisposable
{
    public const int Width = 16;
    public const int Height = 64;
    public readonly int ChunkX;
    public readonly int ChunkZ;

    private readonly byte[,,] _blocks = new byte[Width, Height, Width];
    private Mesh _mesh;
    private bool _hasMesh = false;
    public bool IsDirty { get; set; } = true;
    public bool IsModified { get; set; } = false;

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

    public VoxelChunk(int chunkX, int chunkZ)
    {
        ChunkX = chunkX;
        ChunkZ = chunkZ;
    }

    public static int GetBlockTile(byte block, int face) => block switch
    {
        1 => face == 0 ? 0 : (face == 1 ? 2 : 1),
        2 => 3,
        3 => 4,
        4 => 5,
        5 => 6,
        6 => 2,
        7 => 7,
        8 => 8,
        9 => face == 0 ? 9 : 4,
        _ => 3
    };

    public byte[] GetRawBlocks()
    {
        byte[] flat = new byte[Width * Height * Width];
        Buffer.BlockCopy(_blocks, 0, flat, 0, flat.Length);
        return flat;
    }

    public void LoadRawBlocks(byte[] flat)
    {
        Buffer.BlockCopy(flat, 0, _blocks, 0, flat.Length);
        IsModified = true;
        IsDirty = true;
    }

    public void GenerateTerrain()
    {
        int[,] surfaceHeights = new int[Width, Width];

        for (int x = 0; x < Width; x++)
        for (int z = 0; z < Width; z++)
        {
            int wx = ChunkX * Width + x;
            int wz = ChunkZ * Width + z;

            float h = MathF.Sin(wx * 0.10f) * 4.0f + MathF.Cos(wz * 0.10f) * 4.0f
                    + MathF.Sin((wx + wz) * 0.05f) * 2.5f + 16f;
            int height = Math.Clamp((int)h, 4, Height - 24);
            surfaceHeights[x, z] = height;

            for (int y = 0; y <= height; y++)
            {
                if (y > 1 && y < height - 2)
                {
                    float cave = MathF.Sin(wx * 0.18f) * MathF.Cos(y * 0.25f) + MathF.Sin(wz * 0.18f + y * 0.15f);
                    if (cave > 1.05f) continue;
                }

                if (y < height - 2) _blocks[x, y, z] = (byte)ItemId.Stone;
                else if (y < height) _blocks[x, y, z] = (byte)ItemId.Dirt;
                else _blocks[x, y, z] = (byte)ItemId.Grass;
            }
        }

        var rng = new Random(HashCode.Combine(ChunkX, ChunkZ, 2026));
        int treeAttempts = rng.Next(1, 4);
        for (int t = 0; t < treeAttempts; t++)
        {
            int tx = rng.Next(3, Width - 3);
            int tz = rng.Next(3, Width - 3);
            int ty = surfaceHeights[tx, tz];
            if (_blocks[tx, ty, tz] != (byte)ItemId.Grass) continue;

            int trunkH = rng.Next(4, 6);
            for (int ly = ty + trunkH - 2; ly <= ty + trunkH + 1; ly++)
            {
                int radius = ly > ty + trunkH ? 1 : 2;
                for (int lx = tx - radius; lx <= tx + radius; lx++)
                for (int lz = tz - radius; lz <= tz + radius; lz++)
                {
                    if (Math.Abs(lx - tx) == radius && Math.Abs(lz - tz) == radius && ly == ty + trunkH + 1) continue;
                    if (_blocks[lx, ly, lz] == 0) _blocks[lx, ly, lz] = (byte)ItemId.Leaves;
                }
            }

            for (int y = ty + 1; y <= ty + trunkH; y++)
                _blocks[tx, y, tz] = (byte)ItemId.Log;
        }

        IsDirty = true;
    }

    public void SetLocalBlock(int x, int y, int z, byte id)
    {
        if (x < 0 || y < 0 || z < 0 || x >= Width || y >= Height || z >= Width) return;
        _blocks[x, y, z] = id;
        IsModified = true;
        IsDirty = true;
    }

    public byte GetLocalBlock(int x, int y, int z)
    {
        if (x < 0 || y < 0 || z < 0 || x >= Width || y >= Height || z >= Width) return 0;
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
        float tileW = 1f / AssetPacker.AtlasTiles;

        int worldOffsetX = ChunkX * Width;
        int worldOffsetZ = ChunkZ * Width;

        for (int x = 0; x < Width; x++)
        for (int y = 0; y < Height; y++)
        for (int z = 0; z < Width; z++)
        {
            byte block = _blocks[x, y, z];
            if (block == 0) continue;

            for (int f = 0; f < 6; f++)
            {
                int wx = worldOffsetX + x + (int)Normals[f].X;
                int wy = y + (int)Normals[f].Y;
                int wz = worldOffsetZ + z + (int)Normals[f].Z;
                if (isWorldSolid(wx, wy, wz)) continue;

                byte shade = FaceShade[f];
                Color tint = new(shade, shade, shade, (byte)255);
                int tile = GetBlockTile(block, f);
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
