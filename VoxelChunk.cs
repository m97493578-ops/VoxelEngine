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
        new(70, 180, 70, 255),   // 1: Grass
        new(130, 130, 135, 255), // 2: Stone
        new(160, 110, 60, 255),  // 3: Wood
        new(225, 210, 145, 255), // 4: Sand
        new(205, 115, 75, 255)   // 5: Copper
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

    private static readonly byte[] FaceShade = { 255, 130, 190, 210, 230, 170 };

    public void GenerateTerrain()
    {
        for (int x = 0; x < Size; x++)
        for (int z = 0; z < Size; z++)
        {
            int height = (int)(MathF.Sin(x * 0.35f) * 3f + MathF.Cos(z * 0.35f) * 3f) + 6;
            for (int y = 0; y < Size; y++)
            {
                if (y < height - 2) _blocks[x, y, z] = 2;      // Stone
                else if (y < height) _blocks[x, y, z] = 3;     // Dirt/Wood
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
        var colors = new List<Color>();
        int[] triOrder = { 0, 1, 2, 0, 2, 3 };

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
                Color raw = (block == 1 && f != 0) ? new Color(140, 95, 60, 255) : BlockColors[block];
                Color shaded = new(
                    (byte)(raw.R * shade / 255),
                    (byte)(raw.G * shade / 255),
                    (byte)(raw.B * shade / 255),
                    (byte)255
                );

                Vector3 blockPos = new(x, y, z);
                foreach (int idx in triOrder)
                {
                    verts.Add(blockPos + FaceVerts[f, idx]);
                    norms.Add(Normals[f]);
                    colors.Add(shaded);
                }
            }
        }

        _mesh = new Mesh(verts.Count, verts.Count / 3);
        _mesh.AllocVertices();
        _mesh.AllocNormals();
        _mesh.AllocColors();

        verts.CopyTo(_mesh.VerticesAs<Vector3>());
        norms.CopyTo(_mesh.NormalsAs<Vector3>());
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
