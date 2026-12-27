using System.Numerics;
using System.Runtime.InteropServices;
using Raylib_cs;

namespace VoxelEngine;

public partial class VoxelChunk : IDisposable
{
    public const int Width = 16;
    public const int Height = 64;
    public readonly int ChunkX;
    public readonly int ChunkZ;

    private readonly byte[,,] _blocks = new byte[Width, Height, Width];
    private readonly byte[,,] _torchLight = new byte[Width, Height, Width];
    private readonly byte[,,] _skyLight = new byte[Width, Height, Width];

    private Mesh _mesh;
    private bool _hasMesh = false;
    public bool IsDirty { get; set; } = true;
    public bool IsModified { get; set; } = false;

    public VoxelChunk(int chunkX, int chunkZ)
    {
        ChunkX = chunkX;
        ChunkZ = chunkZ;
    }

    public static bool IsOpaque(byte blockId) => blockId != 0 && blockId != (byte)ItemId.Torch && blockId != (byte)ItemId.Leaves;

    public static int GetBlockTile(byte block, int face, bool isLit = false, int front = FurnaceSystem.DefaultFacing) => block switch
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
        17 => 16,
        23 => face == front ? 24 : 23,
        22 => face == front ? (isLit ? 22 : 20) : 21,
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

    public byte GetTorchLight(int x, int y, int z) => (x >= 0 && y >= 0 && z >= 0 && x < Width && y < Height && z < Width) ? _torchLight[x, y, z] : (byte)0;
    public void SetTorchLight(int x, int y, int z, byte val) { if (x >= 0 && y >= 0 && z >= 0 && x < Width && y < Height && z < Width) _torchLight[x, y, z] = val; }
    public byte GetSkyLight(int x, int y, int z) => (x >= 0 && y >= 0 && z >= 0 && x < Width && y < Height && z < Width) ? _skyLight[x, y, z] : (byte)15;

    public void SetSkyLight(int x, int y, int z, byte val) { if (x >= 0 && y >= 0 && z >= 0 && x < Width && y < Height && z < Width) _skyLight[x, y, z] = val; }

    private readonly byte[,,] _oldTorchLight = new byte[Width, Height, Width];
    private readonly byte[,,] _oldSkyLight = new byte[Width, Height, Width];

    public void SnapshotLight()
    {
        Buffer.BlockCopy(_torchLight, 0, _oldTorchLight, 0, _torchLight.Length);
        Buffer.BlockCopy(_skyLight, 0, _oldSkyLight, 0, _skyLight.Length);
    }

    public bool LightChanged() => !Same(_torchLight, _oldTorchLight) || !Same(_skyLight, _oldSkyLight);

    private static bool Same(byte[,,] a, byte[,,] b) =>
        MemoryMarshal.CreateReadOnlySpan(ref a[0, 0, 0], a.Length)
            .SequenceEqual(MemoryMarshal.CreateReadOnlySpan(ref b[0, 0, 0], b.Length));

    public void ClearLight()
    {
        Array.Clear(_torchLight);
        Array.Clear(_skyLight);
    }

    public void ComputeColumnSkyLight()
    {
        for (int x = 0; x < Width; x++)
        for (int z = 0; z < Width; z++)
        {
            byte light = 15;
            for (int y = Height - 1; y >= 0; y--)
            {
                byte b = _blocks[x, y, z];
                if (IsOpaque(b)) light = 0;
                else if (b == (byte)ItemId.Leaves && light > 3) light -= 3;
                _skyLight[x, y, z] = light;
            }
        }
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

        // Underground Copper Ore veins
        var oreRng = new Random(HashCode.Combine(ChunkX, ChunkZ, 777));
        int veinCount = oreRng.Next(3, 7);
        for (int v = 0; v < veinCount; v++)
        {
            int vx = oreRng.Next(1, Width - 1);
            int vy = oreRng.Next(2, 18);
            int vz = oreRng.Next(1, Width - 1);
            int veinSize = oreRng.Next(3, 7);

            for (int s = 0; s < veinSize; s++)
            {
                if (vx >= 0 && vx < Width && vy >= 1 && vy < Height && vz >= 0 && vz < Width)
                {
                    if (_blocks[vx, vy, vz] == (byte)ItemId.Stone)
                        _blocks[vx, vy, vz] = (byte)ItemId.Copper;
                }
                vx += oreRng.Next(-1, 2);
                vy += oreRng.Next(-1, 2);
                vz += oreRng.Next(-1, 2);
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
}
