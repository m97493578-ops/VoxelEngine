using System.Numerics;
using Raylib_cs;

namespace VoxelEngine;

// Cows will be back later
public class VoxelWorld : IDisposable
{
    private readonly Dictionary<(int X, int Z), VoxelChunk> _chunks = new();
    private const int RenderDistance = 2;

    public int LoadedChunkCount => _chunks.Count;
    public IEnumerable<VoxelChunk> GetModifiedChunks() => _chunks.Values.Where(c => c.IsModified);

    public void LoadSavedChunk(int cx, int cz, byte[] rawBlocks)
    {
        var chunk = new VoxelChunk(cx, cz);
        chunk.LoadRawBlocks(rawBlocks);
        _chunks[(cx, cz)] = chunk;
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

            MarkDirty(cx - 1, cz); MarkDirty(cx + 1, cz);
            MarkDirty(cx, cz - 1); MarkDirty(cx, cz + 1);
        }

        if (!added) return;

        // Only unload unmodified chunks so your builds stay in memory until saved
        foreach (var key in _chunks.Keys.Where(k => !_chunks[k].IsModified && (Math.Abs(k.X - pcx) > RenderDistance + 1 || Math.Abs(k.Z - pcz) > RenderDistance + 1)).ToList())
        {
            _chunks[key].Dispose();
            _chunks.Remove(key);
        }
    }

    private void MarkDirty(int cx, int cz)
    {
        if (_chunks.TryGetValue((cx, cz), out var c)) c.IsDirty = true;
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

    public bool IsSolid(int wx, int wy, int wz) => GetBlock(wx, wy, wz) != 0;

    public bool IsNearBlock(Vector3 pos, byte targetBlockId, int radius = 4)
    {
        int px = (int)MathF.Floor(pos.X), py = (int)MathF.Floor(pos.Y), pz = (int)MathF.Floor(pos.Z);
        for (int x = px - radius; x <= px + radius; x++)
        for (int y = py - radius; y <= py + radius; y++)
        for (int z = pz - radius; z <= pz + radius; z++)
            if (GetBlock(x, y, z) == targetBlockId) return true;
        return false;
    }

    public void SetBlock(int wx, int wy, int wz, byte id)
    {
        var (chunk, lx, lz) = GetChunkAndLocal(wx, wy, wz);
        if (chunk == null) return;

        chunk.SetLocalBlock(lx, wy, lz, id);
        if (lx == 0) MarkDirty(chunk.ChunkX - 1, chunk.ChunkZ);
        if (lx == VoxelChunk.Width - 1) MarkDirty(chunk.ChunkX + 1, chunk.ChunkZ);
        if (lz == 0) MarkDirty(chunk.ChunkX, chunk.ChunkZ - 1);
        if (lz == VoxelChunk.Width - 1) MarkDirty(chunk.ChunkX, chunk.ChunkZ + 1);
    }

    public void RebuildDirtyChunks()
    {
        foreach (var chunk in _chunks.Values) chunk.RebuildIfDirty(IsSolid);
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
