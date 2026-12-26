using System.Numerics;
using Raylib_cs;
using static Raylib_cs.Raylib;

namespace VoxelEngine;

class Program
{
    const int ChunkSize = 16;
    static byte[,,] blocks = new byte[ChunkSize, ChunkSize, ChunkSize];
    static Mesh chunkMesh;
    static bool meshDirty = false;

    static readonly Vector3[] Normals = {
        new(0, 1, 0), new(0, -1, 0), new(-1, 0, 0),
        new(1, 0, 0), new(0, 0, 1),  new(0, 0, -1)
    };

    static readonly Vector3[,] FaceVerts = {
        { new(0,1,0), new(0,1,1), new(1,1,1), new(1,1,0) },
        { new(0,0,1), new(0,0,0), new(1,0,0), new(1,0,1) },
        { new(0,0,0), new(0,0,1), new(0,1,1), new(0,1,0) },
        { new(1,0,1), new(1,0,0), new(1,1,0), new(1,1,1) },
        { new(0,0,1), new(1,0,1), new(1,1,1), new(0,1,1) },
        { new(1,0,0), new(0,0,0), new(0,1,0), new(1,1,0) }
    };

    static readonly byte[] FaceShade = { 255, 130, 190, 210, 230, 170 };

    static void Main()
    {
        InitWindow(1280, 720, "C# Voxel Game");
        SetTargetFPS(144);
        DisableCursor();

        Camera3D camera = new()
        {
            Position = new Vector3(20f, 16f, 20f),
            Target = new Vector3(8f, 6f, 8f),
            Up = new Vector3(0f, 1f, 0f),
            FovY = 70f,
            Projection = CameraProjection.Perspective
        };

        GenerateTerrain();
        RebuildMesh(firstTime: true);
        Material material = LoadMaterialDefault();

        while (!WindowShouldClose())
        {
            UpdateCamera(ref camera, CameraMode.Free);

            // Raycast up to 8 blocks ahead from camera
            Vector3 forward = Vector3.Normalize(camera.Target - camera.Position);
            bool hit = RaycastVoxel(camera.Position, forward, 8f, out Vector3 hitBlock, out Vector3 hitNormal);

            if (hit)
            {
                if (IsMouseButtonPressed(MouseButton.Left))
                {
                    SetBlock((int)hitBlock.X, (int)hitBlock.Y, (int)hitBlock.Z, 0);
                }
                else if (IsMouseButtonPressed(MouseButton.Right))
                {
                    Vector3 placePos = hitBlock + hitNormal;
                    SetBlock((int)placePos.X, (int)placePos.Y, (int)placePos.Z, 1);
                }
            }

            if (meshDirty)
            {
                RebuildMesh(firstTime: false);
                meshDirty = false;
            }

            BeginDrawing();
            ClearBackground(new Color(135, 206, 235, 255));

            BeginMode3D(camera);
            DrawMesh(chunkMesh, material, Matrix4x4.Identity);
            if (hit)
                DrawCubeWires(hitBlock + new Vector3(0.5f), 1.01f, 1.01f, 1.01f, Color.Black);
            EndMode3D();

            // Center crosshair
            DrawLine(640 - 8, 360, 640 + 8, 360, Color.White);
            DrawLine(640, 360 - 8, 640, 360 + 8, Color.White);

            DrawFPS(10, 10);
            DrawText("LMB: Break | RMB: Place | WASD + Mouse: Fly", 10, 35, 20, Color.DarkGray);
            EndDrawing();
        }

        UnloadMesh(chunkMesh);
        CloseWindow();
    }

    static void SetBlock(int x, int y, int z, byte id)
    {
        if (x < 0 || y < 0 || z < 0 || x >= ChunkSize || y >= ChunkSize || z >= ChunkSize) return;
        blocks[x, y, z] = id;
        meshDirty = true;
    }

    // Fast Voxel Traversal (Amanatides & Woo DDA)
    static bool RaycastVoxel(Vector3 origin, Vector3 dir, float maxDist, out Vector3 hitPos, out Vector3 hitNormal)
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

    static void GenerateTerrain()
    {
        for (int x = 0; x < ChunkSize; x++)
        for (int z = 0; z < ChunkSize; z++)
        {
            int height = (int)(MathF.Sin(x * 0.35f) * 3f + MathF.Cos(z * 0.35f) * 3f) + 6;
            for (int y = 0; y < ChunkSize; y++)
                blocks[x, y, z] = y < height ? (byte)2 : (y == height ? (byte)1 : (byte)0);
        }
    }

    static void RebuildMesh(bool firstTime)
    {
        if (!firstTime) UnloadMesh(chunkMesh);

        var verts = new List<Vector3>();
        var norms = new List<Vector3>();
        var colors = new List<Color>();
        int[] triOrder = { 0, 1, 2, 0, 2, 3 };

        for (int x = 0; x < ChunkSize; x++)
        for (int y = 0; y < ChunkSize; y++)
        for (int z = 0; z < ChunkSize; z++)
        {
            byte block = blocks[x, y, z];
            if (block == 0) continue;

            for (int f = 0; f < 6; f++)
            {
                int nx = x + (int)Normals[f].X;
                int ny = y + (int)Normals[f].Y;
                int nz = z + (int)Normals[f].Z;
                if (IsSolid(nx, ny, nz)) continue;

                byte shade = FaceShade[f];
                Color baseCol = (block == 1 && f == 0)
                    ? new Color((byte)(70 * shade / 255), (byte)(180 * shade / 255), (byte)(70 * shade / 255), (byte)255)
                    : new Color((byte)(150 * shade / 255), (byte)(105 * shade / 255), (byte)(70 * shade / 255), (byte)255);

                Vector3 blockPos = new(x, y, z);
                foreach (int idx in triOrder)
                {
                    verts.Add(blockPos + FaceVerts[f, idx]);
                    norms.Add(Normals[f]);
                    colors.Add(baseCol);
                }
            }
        }

        chunkMesh = new Mesh(verts.Count, verts.Count / 3);
        chunkMesh.AllocVertices();
        chunkMesh.AllocNormals();
        chunkMesh.AllocColors();

        verts.CopyTo(chunkMesh.VerticesAs<Vector3>());
        norms.CopyTo(chunkMesh.NormalsAs<Vector3>());
        colors.CopyTo(chunkMesh.ColorsAs<Color>());

        UploadMesh(ref chunkMesh, false);
    }

    static bool IsSolid(int x, int y, int z)
    {
        if (x < 0 || y < 0 || z < 0 || x >= ChunkSize || y >= ChunkSize || z >= ChunkSize)
            return false;
        return blocks[x, y, z] != 0;
    }
}
