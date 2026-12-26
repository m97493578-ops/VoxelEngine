using System.Numerics;
using Raylib_cs;
using static Raylib_cs.Raylib;

namespace VoxelEngine;

class Program
{
    static VoxelChunk chunk = new();

    // Survival Player Physics & Hotbar State
    static Vector3 playerPos = new(8f, 14f, 8f);
    static Vector3 playerVel = Vector3.Zero;
    static bool isGrounded = false;
    static float yaw = 0f;
    static float pitch = 0f;
    static byte selectedBlock = 1;

    const float PlayerWidth = 0.6f;
    const float PlayerHeight = 1.8f;
    const float EyeHeight = 1.62f;
    const float MoveSpeed = 5.5f;
    const float JumpForce = 8.5f;
    const float Gravity = 24.0f;

    static void Main()
    {
        InitWindow(1280, 720, "C# Voxel Game - Survival Mode");
        SetTargetFPS(144);
        DisableCursor();

        Camera3D camera = new()
        {
            Up = Vector3.UnitY,
            FovY = 70f,
            Projection = CameraProjection.Perspective
        };

        chunk.GenerateTerrain();
        chunk.RebuildIfDirty();

        Material material = LoadMaterialDefault();
        Texture2D atlas = VoxelChunk.LoadOrGenerateAtlas();
        SetMaterialTexture(ref material, MaterialMapIndex.Albedo, atlas);

        while (!WindowShouldClose())
        {
            float dt = MathF.Min(GetFrameTime(), 0.05f);
            HandleHotbarInput();
            UpdateSurvivalPlayer(dt, ref camera);

            Vector3 forward = Vector3.Normalize(camera.Target - camera.Position);
            bool hit = RaycastVoxel(camera.Position, forward, 6f, out Vector3 hitBlock, out Vector3 hitNormal);

            if (hit)
            {
                if (IsMouseButtonPressed(MouseButton.Left))
                {
                    chunk.SetBlock((int)hitBlock.X, (int)hitBlock.Y, (int)hitBlock.Z, 0);
                }
                else if (IsMouseButtonPressed(MouseButton.Right))
                {
                    Vector3 placePos = hitBlock + hitNormal;
                    if (!IntersectsPlayer((int)placePos.X, (int)placePos.Y, (int)placePos.Z))
                        chunk.SetBlock((int)placePos.X, (int)placePos.Y, (int)placePos.Z, selectedBlock);
                }
            }

            chunk.RebuildIfDirty();

            BeginDrawing();
            ClearBackground(new Color(135, 206, 235, 255));

            BeginMode3D(camera);
            chunk.Draw(material, Matrix4x4.Identity);
            if (hit)
                DrawCubeWires(hitBlock + new Vector3(0.5f), 1.01f, 1.01f, 1.01f, Color.Black);
            EndMode3D();

            DrawHUD(atlas);
            EndDrawing();
        }

        UnloadTexture(atlas);
        chunk.Dispose();
        CloseWindow();
    }

    static void HandleHotbarInput()
    {
        if (IsKeyPressed(KeyboardKey.One)) selectedBlock = 1;
        if (IsKeyPressed(KeyboardKey.Two)) selectedBlock = 2;
        if (IsKeyPressed(KeyboardKey.Three)) selectedBlock = 3;
        if (IsKeyPressed(KeyboardKey.Four)) selectedBlock = 4;
        if (IsKeyPressed(KeyboardKey.Five)) selectedBlock = 5;
        if (IsKeyPressed(KeyboardKey.Six)) selectedBlock = 6;

        float wheel = GetMouseWheelMove();
        if (wheel > 0) selectedBlock = (byte)(selectedBlock == 1 ? 6 : selectedBlock - 1);
        else if (wheel < 0) selectedBlock = (byte)(selectedBlock == 6 ? 1 : selectedBlock + 1);
    }

    static void DrawHUD(Texture2D atlas)
    {
        DrawLine(640 - 8, 360, 640 + 8, 360, Color.White);
        DrawLine(640, 360 - 8, 640, 360 + 8, Color.White);

        DrawFPS(10, 10);
        DrawText("WASD: Walk | SPACE: Jump | LMB: Break | RMB: Place | 1-6 / Scroll: Block", 10, 35, 20, Color.DarkGray);

        int slotSize = 54;
        int startX = 640 - (6 * slotSize) / 2;
        int y = 645;

        for (byte i = 1; i <= 6; i++)
        {
            int x = startX + (i - 1) * slotSize;
            DrawRectangle(x, y, slotSize - 4, slotSize - 4, new Color(25, 25, 28, 190));

            int tileIndex = VoxelChunk.GetTileIndex(i, 2);
            Rectangle src = new(tileIndex * 16f, 0f, 16f, 16f);
            Rectangle dest = new(x + 7, y + 7, slotSize - 18, slotSize - 18);
            DrawTexturePro(atlas, src, dest, Vector2.Zero, 0f, Color.White);

            DrawText(i.ToString(), x + 4, y + 3, 12, Color.LightGray);

            if (i == selectedBlock)
                DrawRectangleLinesEx(new Rectangle(x - 2, y - 2, slotSize, slotSize), 3, Color.White);
        }

        string label = VoxelChunk.BlockNames[selectedBlock];
        DrawText(label, 640 - MeasureText(label, 20) / 2, y - 28, 20, Color.White);
    }

    static void UpdateSurvivalPlayer(float dt, ref Camera3D camera)
    {
        Vector2 mouseDelta = GetMouseDelta();
        yaw += mouseDelta.X * 0.0025f;
        pitch = Math.Clamp(pitch - mouseDelta.Y * 0.0025f, -1.55f, 1.55f);

        Vector3 forwardFlat = new(MathF.Cos(yaw), 0f, MathF.Sin(yaw));
        Vector3 rightFlat = new(-MathF.Sin(yaw), 0f, MathF.Cos(yaw));

        Vector3 wishDir = Vector3.Zero;
        if (IsKeyDown(KeyboardKey.W)) wishDir += forwardFlat;
        if (IsKeyDown(KeyboardKey.S)) wishDir -= forwardFlat;
        if (IsKeyDown(KeyboardKey.D)) wishDir += rightFlat;
        if (IsKeyDown(KeyboardKey.A)) wishDir -= rightFlat;
        if (wishDir.LengthSquared() > 0) wishDir = Vector3.Normalize(wishDir);

        playerVel.X = wishDir.X * MoveSpeed;
        playerVel.Z = wishDir.Z * MoveSpeed;

        if (isGrounded && IsKeyDown(KeyboardKey.Space))
        {
            playerVel.Y = JumpForce;
            isGrounded = false;
        }
        playerVel.Y -= Gravity * dt;

        MoveAndCollide(new Vector3(playerVel.X * dt, 0, 0));
        MoveAndCollide(new Vector3(0, 0, playerVel.Z * dt));

        isGrounded = false;
        if (MoveAndCollide(new Vector3(0, playerVel.Y * dt, 0)))
        {
            if (playerVel.Y < 0) isGrounded = true;
            playerVel.Y = 0;
        }

        if (playerPos.Y < -15f)
        {
            playerPos = new Vector3(8f, 14f, 8f);
            playerVel = Vector3.Zero;
        }

        Vector3 lookDir = new(
            MathF.Cos(pitch) * MathF.Cos(yaw),
            MathF.Sin(pitch),
            MathF.Cos(pitch) * MathF.Sin(yaw)
        );
        camera.Position = playerPos + new Vector3(0f, EyeHeight, 0f);
        camera.Target = camera.Position + lookDir;
    }

    static bool MoveAndCollide(Vector3 delta)
    {
        playerPos += delta;
        float halfW = PlayerWidth / 2f;

        int minX = (int)MathF.Floor(playerPos.X - halfW);
        int maxX = (int)MathF.Floor(playerPos.X + halfW);
        int minY = (int)MathF.Floor(playerPos.Y);
        int maxY = (int)MathF.Floor(playerPos.Y + PlayerHeight);
        int minZ = (int)MathF.Floor(playerPos.Z - halfW);
        int maxZ = (int)MathF.Floor(playerPos.Z + halfW);

        bool collided = false;
        for (int x = minX; x <= maxX; x++)
        for (int y = minY; y <= maxY; y++)
        for (int z = minZ; z <= maxZ; z++)
        {
            if (!chunk.IsSolid(x, y, z)) continue;

            collided = true;
            if (delta.X > 0) playerPos.X = x - halfW - 0.0001f;
            else if (delta.X < 0) playerPos.X = x + 1f + halfW + 0.0001f;

            if (delta.Y > 0) playerPos.Y = y - PlayerHeight - 0.0001f;
            else if (delta.Y < 0) playerPos.Y = y + 1f;

            if (delta.Z > 0) playerPos.Z = z - halfW - 0.0001f;
            else if (delta.Z < 0) playerPos.Z = z + 1f + halfW + 0.0001f;
        }
        return collided;
    }

    static bool IntersectsPlayer(int bx, int by, int bz)
    {
        float halfW = PlayerWidth / 2f;
        return playerPos.X + halfW > bx && playerPos.X - halfW < bx + 1f &&
               playerPos.Y + PlayerHeight > by && playerPos.Y < by + 1f &&
               playerPos.Z + halfW > bz && playerPos.Z - halfW < bz + 1f;
    }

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
            if (chunk.IsSolid(x, y, z))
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
}
