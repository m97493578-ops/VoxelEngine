using System.Numerics;
using Raylib_cs;

namespace VoxelEngine;

// Cows will be back later
public class VoxelWorld : IDisposable
{
    private readonly Dictionary<(int X, int Z), VoxelChunk> _chunks = new();
    private const int RenderDistance = 2;
    private bool _lightingDirty = true;

    public int LoadedChunkCount => _chunks.Count;
    public IEnumerable<VoxelChunk> GetModifiedChunks() => _chunks.Values.Where(c => c.IsModified);

    public void LoadSavedChunk(int cx, int cz, byte[] rawBlocks)
    {
        var chunk = new VoxelChunk(cx, cz);
        chunk.LoadRawBlocks(rawBlocks);
        _chunks[(cx, cz)] = chunk;
        _lightingDirty = true;
    }

    public void UpdateChunksAround(Vector3 playerPos)
    {
        int pcx = (int)MathF.Floor(playerPos.X / VoxelChunk.Width);
        int pcz = (int)MathF.Floor(playerPos.Z / VoxelChunk.Width);
        bool added = false;

        for (int cx = pcx - RenderDistance; cx <= pcx + RenderDistance; cx++)
        for (int cz = pcz - RenderDistance; cz <= pcz + RenderDistance; cz++)
        {
            if (_chunks.ContainsKey((cx, cz))) continue;

            var chunk = new VoxelChunk(cx, cz);
            chunk.GenerateTerrain();
            _chunks[(cx, cz)] = chunk;
            added = true;
        }

        if (!added) return;

        foreach (var key in _chunks.Keys.Where(k => !_chunks[k].IsModified && (Math.Abs(k.X - pcx) > RenderDistance + 1 || Math.Abs(k.Z - pcz) > RenderDistance + 1)).ToList())
        {
            _chunks[key].Dispose();
            _chunks.Remove(key);
        }

        _lightingDirty = true;
    }

    private (VoxelChunk? chunk, int lx, int lz) GetChunkAndLocal(int wx, int wy, int wz)
    {
        if (wy < 0 || wy >= VoxelChunk.Height) return (null, 0, 0);
        int cx = (int)MathF.Floor((float)wx / VoxelChunk.Width);
        int cz = (int)MathF.Floor((float)wz / VoxelChunk.Width);
        _chunks.TryGetValue((cx, cz), out var chunk);
        int lx = ((wx % VoxelChunk.Width) + VoxelChunk.Width) % VoxelChunk.Width;
        int lz = ((wz % VoxelChunk.Width) + VoxelChunk.Width) % VoxelChunk.Width;
        return (chunk, lx, lz);
    }

    public byte GetBlock(int wx, int wy, int wz)
    {
        var (chunk, lx, lz) = GetChunkAndLocal(wx, wy, wz);
        return chunk?.GetLocalBlock(lx, wy, lz) ?? 0;
    }

    public bool IsTargetable(int wx, int wy, int wz) => GetBlock(wx, wy, wz) != 0;
    public bool IsSolid(int wx, int wy, int wz) { byte b = GetBlock(wx, wy, wz); return b != 0 && b != (byte)ItemId.Torch; }
    public bool IsOpaque(int wx, int wy, int wz) => VoxelChunk.IsOpaque(GetBlock(wx, wy, wz));

    public (byte sky, byte torch) GetLight(int wx, int wy, int wz)
    {
        var (chunk, lx, lz) = GetChunkAndLocal(wx, wy, wz);
        if (chunk == null) return (15, 0);
        return (chunk.GetSkyLight(lx, wy, lz), chunk.GetTorchLight(lx, wy, lz));
    }

    public bool IsNearBlock(Vector3 pos, byte targetBlockId, int radius = 4)
    {
        int px = (int)MathF.Floor(pos.X), py = (int)MathF.Floor(pos.Y), pz = (int)MathF.Floor(pos.Z);
        for (int x = px - radius; x <= px + radius; x++)
        for (int y = py - radius; y <= py + radius; y++)
        for (int z = pz - radius; z <= pz + radius; z++)
            if (GetBlock(x, y, z) == targetBlockId) return true;
        return false;
    }

    public void MarkLightingDirtyAround(int wx, int wy, int wz)
    {
        _lightingDirty = true;
        int cx = (int)MathF.Floor((float)wx / VoxelChunk.Width);
        int cz = (int)MathF.Floor((float)wz / VoxelChunk.Width);
        for (int dx = -1; dx <= 1; dx++)
        for (int dz = -1; dz <= 1; dz++)
        {
            if (_chunks.TryGetValue((cx + dx, cz + dz), out var chunk))
                chunk.IsDirty = true;
        }
    }

    public void SetBlock(int wx, int wy, int wz, byte id)
    {
        var (chunk, lx, lz) = GetChunkAndLocal(wx, wy, wz);
        if (chunk == null) return;

        chunk.SetLocalBlock(lx, wy, lz, id);
        MarkLightingDirtyAround(wx, wy, wz);
    }

    public void RecomputeLightingIfDirty(Func<int, int, int, bool>? isFurnaceLit = null)
    {
        if (!_lightingDirty) return;

        var queue = new Queue<(int x, int y, int z, byte light)>();
        foreach (var chunk in _chunks.Values)
        {
            chunk.ClearLight();
            chunk.ComputeColumnSkyLight();
            chunk.IsDirty = true;

            int ox = chunk.ChunkX * VoxelChunk.Width;
            int oz = chunk.ChunkZ * VoxelChunk.Width;
            for (int x = 0; x < VoxelChunk.Width; x++)
            for (int y = 0; y < VoxelChunk.Height; y++)
            for (int z = 0; z < VoxelChunk.Width; z++)
            {
                byte block = chunk.GetLocalBlock(x, y, z);
                if (block == (byte)ItemId.Torch)
                {
                    chunk.SetTorchLight(x, y, z, 15);
                    queue.Enqueue((ox + x, y, oz + z, 15));
                }
                else if (block == (byte)ItemId.Furnace && isFurnaceLit != null && isFurnaceLit(ox + x, y, oz + z))
                {
                    chunk.SetTorchLight(x, y, z, 13);
                    queue.Enqueue((ox + x, y, oz + z, 13));
                }
            }
        }

        (int dx, int dy, int dz)[] dirs = { (1,0,0), (-1,0,0), (0,1,0), (0,-1,0), (0,0,1), (0,0,-1) };
        while (queue.Count > 0)
        {
            var (x, y, z, light) = queue.Dequeue();
            if (light <= 1) continue;
            byte nextLight = (byte)(light - 1);

            foreach (var (dx, dy, dz) in dirs)
            {
                int nx = x + dx, ny = y + dy, nz = z + dz;
                var (nc, lx, lz) = GetChunkAndLocal(nx, ny, nz);
                if (nc == null || VoxelChunk.IsOpaque(nc.GetLocalBlock(lx, ny, nz))) continue;

                if (nc.GetTorchLight(lx, ny, nz) < nextLight)
                {
                    nc.SetTorchLight(lx, ny, nz, nextLight);
                    queue.Enqueue((nx, ny, nz, nextLight));
                }
            }
        }

        SpreadSkyLight(dirs);

        _lightingDirty = false;
    }

    // Lets daylight flow sideways into doorways, overhangs and caves, losing 1 level per block.
    private void SpreadSkyLight((int dx, int dy, int dz)[] dirs)
    {
        var queue = new Queue<(int x, int y, int z)>();
        foreach (var chunk in _chunks.Values)
        {
            int ox = chunk.ChunkX * VoxelChunk.Width;
            int oz = chunk.ChunkZ * VoxelChunk.Width;
            for (int x = 0; x < VoxelChunk.Width; x++)
            for (int y = 0; y < VoxelChunk.Height; y++)
            for (int z = 0; z < VoxelChunk.Width; z++)
                if (chunk.GetSkyLight(x, y, z) > 1)
                    queue.Enqueue((ox + x, y, oz + z));
        }

        while (queue.Count > 0)
        {
            var (x, y, z) = queue.Dequeue();
            byte nextLight = (byte)(GetLight(x, y, z).sky - 1);

            foreach (var (dx, dy, dz) in dirs)
            {
                int nx = x + dx, ny = y + dy, nz = z + dz;
                var (nc, lx, lz) = GetChunkAndLocal(nx, ny, nz);
                if (nc == null || VoxelChunk.IsOpaque(nc.GetLocalBlock(lx, ny, nz))) continue;

                if (nc.GetSkyLight(lx, ny, lz) < nextLight)
                {
                    nc.SetSkyLight(lx, ny, lz, nextLight);
                    queue.Enqueue((nx, ny, nz));
                }
            }
        }
    }

    public void MarkAllDirty()
    {
        foreach (var chunk in _chunks.Values) chunk.IsDirty = true;
    }

    public void RebuildDirtyChunks(float dayFactor, Func<int, int, int, bool> isFurnaceLit)
    {
        RecomputeLightingIfDirty(isFurnaceLit);
        foreach (var chunk in _chunks.Values)
            chunk.RebuildIfDirty(IsOpaque, GetLight, isFurnaceLit, dayFactor);
    }

    public void DrawChunks(Material material)
    {
        foreach (var chunk in _chunks.Values) chunk.Draw(material);
    }

    public void Dispose()
    {
        foreach (var chunk in _chunks.Values) chunk.Dispose();
    }
}
