using System.Numerics;

namespace VoxelEngine;

public static class VoxelPhysics
{
    public static bool MoveBox(Func<int, int, int, bool> isSolid, ref Vector3 pos, float width, float height, Vector3 delta)
    {
        pos += delta;
        float halfW = width / 2f;

        int minX = (int)MathF.Floor(pos.X - halfW), maxX = (int)MathF.Floor(pos.X + halfW);
        int minY = (int)MathF.Floor(pos.Y),         maxY = (int)MathF.Floor(pos.Y + height);
        int minZ = (int)MathF.Floor(pos.Z - halfW), maxZ = (int)MathF.Floor(pos.Z + halfW);

        bool collided = false;
        for (int x = minX; x <= maxX; x++)
        for (int y = minY; y <= maxY; y++)
        for (int z = minZ; z <= maxZ; z++)
        {
            if (!isSolid(x, y, z)) continue;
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

    public static bool Raycast(Func<int, int, int, bool> isSolid, Vector3 origin, Vector3 dir, float maxDist, out Vector3 hitPos, out Vector3 hitNormal)
    {
        hitPos = Vector3.Zero;
        hitNormal = Vector3.Zero;

        int x = (int)MathF.Floor(origin.X), y = (int)MathF.Floor(origin.Y), z = (int)MathF.Floor(origin.Z);
        int stepX = Math.Sign(dir.X), stepY = Math.Sign(dir.Y), stepZ = Math.Sign(dir.Z);

        float tDeltaX = stepX != 0 ? MathF.Abs(1f / dir.X) : float.MaxValue;
        float tDeltaY = stepY != 0 ? MathF.Abs(1f / dir.Y) : float.MaxValue;
        float tDeltaZ = stepZ != 0 ? MathF.Abs(1f / dir.Z) : float.MaxValue;

        float tMaxX = stepX > 0 ? (x + 1 - origin.X) * tDeltaX : (origin.X - x) * tDeltaX;
        float tMaxY = stepY > 0 ? (y + 1 - origin.Y) * tDeltaY : (origin.Y - y) * tDeltaY;
        float tMaxZ = stepZ > 0 ? (z + 1 - origin.Z) * tDeltaZ : (origin.Z - z) * tDeltaZ;

        float dist = 0f;
        while (dist <= maxDist)
        {
            if (isSolid(x, y, z)) { hitPos = new Vector3(x, y, z); return true; }

            if (tMaxX < tMaxY && tMaxX < tMaxZ) { dist = tMaxX; tMaxX += tDeltaX; x += stepX; hitNormal = new(-stepX, 0, 0); }
            else if (tMaxY < tMaxZ)             { dist = tMaxY; tMaxY += tDeltaY; y += stepY; hitNormal = new(0, -stepY, 0); }
            else                                { dist = tMaxZ; tMaxZ += tDeltaZ; z += stepZ; hitNormal = new(0, 0, -stepZ); }
        }
        return false;
    }
}
