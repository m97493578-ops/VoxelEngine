using System.Numerics;
using Raylib_cs;
using static Raylib_cs.Raylib;

namespace VoxelEngine;

public class Cow
{
    public Vector3 Pos;
    public Vector3 Vel;
    public float Yaw;
    public float MoveTimer;
    public bool IsWalking;
}

public class VoxelWorld : IDisposable
{
    private readonly Dictionary<(int X, int Z), VoxelChunk> _chunks = new();
    private readonly List<Cow> _cows = new();
    private readonly Random _rng = new(1337);
    private const int RenderDistance = 2; // 5x5 chunks around player

    public int LoadedChunkCount => _chunks.Count;
    public int CowCount => _cows.Count;

    public void UpdateChunksAround(Vector3 playerPos)
    {
        int pcx = (int)MathF.Floor(playerPos.X / VoxelChunk.Size);
        int pcz = (int)MathF.Floor(playerPos.Z / VoxelChunk.Size);

        bool addedNew = false;
        for (int cx = pcx - RenderDistance; cx <= pcx + RenderDistance; cx++)
        for (int cz = pcz - RenderDistance; cz <= pcz + RenderDistance; cz++)
        {
            if (!_chunks.ContainsKey((cx, cz)))
            {
                var chunk = new VoxelChunk(cx, cz);
                chunk.GenerateTerrain();
                _chunks[(cx, cz)] = chunk;
                addedNew = true;

                MarkChunkDirty(cx - 1, cz);
                MarkChunkDirty(cx + 1, cz);
                MarkChunkDirty(cx, cz - 1);
                MarkChunkDirty(cx, cz + 1);
            }
        }

        if (addedNew)
        {
            var toRemove = new List<(int, int)>();
            foreach (var key in _chunks.Keys)
            {
                if (Math.Abs(key.X - pcx) > RenderDistance + 1 || Math.Abs(key.Z - pcz) > RenderDistance + 1)
                    toRemove.Add(key);
            }
            foreach (var key in toRemove)
            {
                _chunks[key].Dispose();
                _chunks.Remove(key);
            }
        }
    }

    private void MarkChunkDirty(int cx, int cz)
    {
        if (_chunks.TryGetValue((cx, cz), out var c))
            c.IsDirty = true;
    }

    public bool IsSolid(int wx, int wy, int wz)
    {
        if (wy < 0 || wy >= VoxelChunk.Size) return false;
        int cx = (int)MathF.Floor((float)wx / VoxelChunk.Size);
        int cz = (int)MathF.Floor((float)wz / VoxelChunk.Size);
        if (!_chunks.TryGetValue((cx, cz), out var chunk)) return false;

        int lx = ((wx % VoxelChunk.Size) + VoxelChunk.Size) % VoxelChunk.Size;
        int lz = ((wz % VoxelChunk.Size) + VoxelChunk.Size) % VoxelChunk.Size;
        return chunk.GetLocalBlock(lx, wy, lz) != 0;
    }

    public void SetBlock(int wx, int wy, int wz, byte id)
    {
        if (wy < 0 || wy >= VoxelChunk.Size) return;
        int cx = (int)MathF.Floor((float)wx / VoxelChunk.Size);
        int cz = (int)MathF.Floor((float)wz / VoxelChunk.Size);
        if (!_chunks.TryGetValue((cx, cz), out var chunk)) return;

        int lx = ((wx % VoxelChunk.Size) + VoxelChunk.Size) % VoxelChunk.Size;
        int lz = ((wz % VoxelChunk.Size) + VoxelChunk.Size) % VoxelChunk.Size;
        chunk.SetLocalBlock(lx, wy, lz, id);

        if (lx == 0) MarkChunkDirty(cx - 1, cz);
        if (lx == VoxelChunk.Size - 1) MarkChunkDirty(cx + 1, cz);
        if (lz == 0) MarkChunkDirty(cx, cz - 1);
        if (lz == VoxelChunk.Size - 1) MarkChunkDirty(cx, cz + 1);
    }

    public void RebuildDirtyChunks()
    {
        foreach (var chunk in _chunks.Values)
            chunk.RebuildIfDirty(IsSolid);
    }

    public void DrawChunks(Material material)
    {
        foreach (var chunk in _chunks.Values)
            chunk.Draw(material);
    }

    public void SpawnCows(int count)
    {
        for (int i = 0; i < count; i++)
        {
            _cows.Add(new Cow
            {
                Pos = new Vector3(_rng.Next(-12, 28), 15f, _rng.Next(-12, 28)),
                Yaw = (float)(_rng.NextDouble() * Math.PI * 2),
                MoveTimer = _rng.Next(1, 4),
                IsWalking = true
            });
        }
    }

    public void UpdateCows(float dt, Vector3 playerPos, float gravity)
    {
        foreach (var cow in _cows)
        {
            cow.MoveTimer -= dt;
            if (cow.MoveTimer <= 0f)
            {
                cow.IsWalking = _rng.NextDouble() > 0.35;
                cow.Yaw += (float)(_rng.NextDouble() * 2.4 - 1.2);
                cow.MoveTimer = _rng.Next(2, 5);
            }

            float speed = cow.IsWalking ? 1.8f : 0f;
            cow.Vel.X = MathF.Cos(cow.Yaw) * speed;
            cow.Vel.Z = MathF.Sin(cow.Yaw) * speed;
            cow.Vel.Y -= gravity * dt;

            bool hitWallX = MoveBox(ref cow.Pos, 0.8f, 1.2f, new Vector3(cow.Vel.X * dt, 0, 0));
            bool hitWallZ = MoveBox(ref cow.Pos, 0.8f, 1.2f, new Vector3(0, 0, cow.Vel.Z * dt));

            bool grounded = false;
            if (MoveBox(ref cow.Pos, 0.8f, 1.2f, new Vector3(0, cow.Vel.Y * dt, 0)))
            {
                if (cow.Vel.Y < 0) grounded = true;
                cow.Vel.Y = 0;
            }

            if (grounded && (hitWallX || hitWallZ))
                cow.Vel.Y = 6.8f;

            if (cow.Pos.Y < -10f || Vector3.Distance(cow.Pos, playerPos) > 45f)
            {
                cow.Pos = playerPos + new Vector3(_rng.Next(-14, 15), 8f, _rng.Next(-14, 15));
                cow.Vel = Vector3.Zero;
            }
        }
    }

    public void DrawCows()
    {
        Color cowBrown = new(95, 62, 42, 255);
        Color cowPatch = new(235, 235, 235, 255);
        Color snoutPink = new(220, 175, 170, 255);

        foreach (var cow in _cows)
        {
            Vector3 dir = new(MathF.Cos(cow.Yaw), 0f, MathF.Sin(cow.Yaw));
            Vector3 right = new(-dir.Z, 0f, dir.X);

            DrawCube(cow.Pos + new Vector3(0, 0.65f, 0), 0.75f, 0.65f, 0.75f, cowBrown);
            DrawCube(cow.Pos + new Vector3(0, 0.72f, 0) + right * 0.05f, 0.55f, 0.45f, 0.78f, cowPatch);

            Vector3 headPos = cow.Pos + new Vector3(0, 0.95f, 0) + dir * 0.52f;
            DrawCube(headPos, 0.45f, 0.45f, 0.45f, cowBrown);
            DrawCube(headPos + dir * 0.22f - new Vector3(0, 0.08f, 0), 0.25f, 0.2f, 0.25f, snoutPink);
            DrawCube(headPos + new Vector3(0, 0.26f, 0) + right * 0.22f, 0.08f, 0.14f, 0.08f, cowPatch);
            DrawCube(headPos + new Vector3(0, 0.26f, 0) - right * 0.22f, 0.08f, 0.14f, 0.08f, cowPatch);

            float swing = cow.IsWalking ? MathF.Sin((float)GetTime() * 8f) * 0.12f : 0f;
            Vector3[] legOffsets = {
                dir * 0.25f + right * 0.22f + dir * swing,
                dir * 0.25f - right * 0.22f - dir * swing,
                -dir * 0.25f + right * 0.22f - dir * swing,
                -dir * 0.25f - right * 0.22f + dir * swing
            };
            foreach (var offset in legOffsets)
                DrawCube(cow.Pos + new Vector3(0, 0.2f, 0) + offset, 0.18f, 0.4f, 0.18f, cowBrown);
        }
    }

    public bool MoveBox(ref Vector3 pos, float width, float height, Vector3 delta)
    {
        pos += delta;
        float halfW = width / 2f;

        int minX = (int)MathF.Floor(pos.X - halfW);
        int maxX = (int)MathF.Floor(pos.X + halfW);
        int minY = (int)MathF.Floor(pos.Y);
        int maxY = (int)MathF.Floor(pos.Y + height);
        int minZ = (int)MathF.Floor(pos.Z - halfW);
        int maxZ = (int)MathF.Floor(pos.Z + halfW);

        bool collided = false;
        for (int x = minX; x <= maxX; x++)
        for (int y = minY; y <= maxY; y++)
        for (int z = minZ; z <= maxZ; z++)
        {
            if (!IsSolid(x, y, z)) continue;

            collided = true;
            if (delta.X > 0) pos.X = x - halfW - 0.0001f;
            else if (delta.X < 0) pos.X = x + 1f + halfW + 0.0001f;

            if (delta.Y > 0) pos.Y = y - height - 0.0001f;
            else if (delta.Y < 0) pos.Y = y + 1f;

            if (delta.Z > 0) pos.Z = z - halfW - 0.0001f;
            else if (delta.Z < 0) pos.Z = z + 1f + halfW + 0.0001f;
        }
        return collided;
    }

    public bool Raycast(Vector3 origin, Vector3 dir, float maxDist, out Vector3 hitPos, out Vector3 hitNormal)
    {
        hitPos = Vector3.Zero;
        hitNormal = Vector3.Zero;

        int x = (int)MathF.Floor(origin.X);
        int y = (int)MathF.Floor(origin.Y);
        int z = (int)MathF.Floor(origin.Z);

        int stepX = Math.Sign(dir.X);
        int stepY = Math.Sign(dir.Y);
        int stepZ = Math.Sign(dir.Z);

        float tDeltaX = stepX != 0 ? MathF.Abs(1f / dir.X) : float.MaxValue;
        float tDeltaY = stepY != 0 ? MathF.Abs(1f / dir.Y) : float.MaxValue;
        float tDeltaZ = stepZ != 0 ? MathF.Abs(1f / dir.Z) : float.MaxValue;

        float tMaxX = stepX > 0 ? (x + 1 - origin.X) * tDeltaX : (origin.X - x) * tDeltaX;
        float tMaxY = stepY > 0 ? (y + 1 - origin.Y) * tDeltaY : (origin.Y - y) * tDeltaY;
        float tMaxZ = stepZ > 0 ? (z + 1 - origin.Z) * tDeltaZ : (origin.Z - z) * tDeltaZ;

        float dist = 0f;
        while (dist <= maxDist)
        {
            if (IsSolid(x, y, z))
            {
                hitPos = new Vector3(x, y, z);
                return true;
            }

            if (tMaxX < tMaxY && tMaxX < tMaxZ)
            {
                dist = tMaxX; tMaxX += tDeltaX; x += stepX;
                hitNormal = new Vector3(-stepX, 0, 0);
            }
            else if (tMaxY < tMaxZ)
            {
                dist = tMaxY; tMaxY += tDeltaY; y += stepY;
                hitNormal = new Vector3(0, -stepY, 0);
            }
            else
            {
                dist = tMaxZ; tMaxZ += tDeltaZ; z += stepZ;
                hitNormal = new Vector3(0, 0, -stepZ);
            }
        }
        return false;
    }

    public void Dispose()
    {
        foreach (var chunk in _chunks.Values)
            chunk.Dispose();
    }
}
