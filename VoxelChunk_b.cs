using System.Numerics;
using Raylib_cs;
using static Raylib_cs.Raylib;

namespace VoxelEngine;

public partial class VoxelChunk
{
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

    public void RebuildIfDirty(
        Func<int, int, int, bool> isWorldOpaque,
        Func<int, int, int, (byte sky, byte torch)> getWorldLight,
        Func<int, int, int, bool> isFurnaceLit,
        Func<int, int, int, byte> getFurnaceFacing,
        float dayFactor)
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

            if (block == (byte)ItemId.Torch)
            {
                AddBox(verts, norms, uvs, colors, new Vector3(worldOffsetX + x + 0.43f, y, worldOffsetZ + z + 0.43f), new Vector3(0.14f, 0.62f, 0.14f), 4, tileW, new Color(235, 210, 180, 255));
                AddBox(verts, norms, uvs, colors, new Vector3(worldOffsetX + x + 0.42f, y + 0.62f, worldOffsetZ + z + 0.42f), new Vector3(0.16f, 0.16f, 0.16f), 6, tileW, new Color(255, 220, 110, 255));
                continue;
            }

            bool lit = block == (byte)ItemId.Furnace && isFurnaceLit(worldOffsetX + x, y, worldOffsetZ + z);

            byte front = block is (byte)ItemId.Furnace or (byte)ItemId.Chest ? getFurnaceFacing(worldOffsetX + x, y, worldOffsetZ + z) : FurnaceSystem.DefaultFacing;

            for (int f = 0; f < 6; f++)
            {
                int wx = worldOffsetX + x + (int)Normals[f].X;
                int wy = y + (int)Normals[f].Y;
                int wz = worldOffsetZ + z + (int)Normals[f].Z;
                if (isWorldOpaque(wx, wy, wz)) continue;

                var (sky, torch) = getWorldLight(wx, wy, wz);
                float skyNorm = (sky / 15f) * (0.22f + dayFactor * 0.78f);
                float torchNorm = torch / 15f;
                float brightness = Math.Clamp(MathF.Max(skyNorm, torchNorm), 0.08f, 1.0f);

                byte shade = FaceShade[f];
                byte r = (byte)Math.Clamp(shade * Math.Clamp(brightness + torchNorm * 0.22f, 0.08f, 1.15f), 0, 255);
                byte g = (byte)Math.Clamp(shade * Math.Clamp(brightness + torchNorm * 0.06f, 0.08f, 1.05f), 0, 255);
                byte b = (byte)Math.Clamp(shade * brightness, 0, 255);
                Color tint = new(r, g, b, (byte)255);

                int tile = GetBlockTile(block, f, lit, front);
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

    private static void AddBox(List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs, List<Color> colors, Vector3 min, Vector3 size, int tile, float tileW, Color tint)
    {
        int[] triOrder = { 0, 1, 2, 0, 2, 3 };
        float uOffset = tile * tileW;
        for (int f = 0; f < 6; f++)
        {
            foreach (int idx in triOrder)
            {
                Vector3 v = FaceVerts[f, idx];
                verts.Add(min + new Vector3(v.X * size.X, v.Y * size.Y, v.Z * size.Z));
                norms.Add(Normals[f]);
                uvs.Add(new Vector2(uOffset + QuadUVs[idx].X * tileW, QuadUVs[idx].Y));
                colors.Add(tint);
            }
        }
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
