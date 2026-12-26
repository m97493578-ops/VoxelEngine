using System.Numerics;
using Raylib_cs;
using static Raylib_cs.Raylib;

namespace VoxelEngine;

class Program
{
    static readonly VoxelWorld world = new();

    static Vector3 playerPos = new(8f, 20f, 8f);
    static Vector3 lastSafePos = new(8f, 20f, 8f);
    static Vector3 playerVel = Vector3.Zero;
    static bool isGrounded = false;
    static bool isCreative = false;
    static float yaw = 0f;
    static float pitch = 0f;
    static byte selectedBlock = 1;

    static float timeOfDay = 0.22f;
    const float DayLengthSeconds = 120f;

    const float PlayerWidth = 0.6f;
    const float PlayerHeight = 1.8f;
    const float EyeHeight = 1.62f;
    const float MoveSpeed = 6.0f;
    const float CreativeSpeed = 14.0f;
    const float JumpForce = 8.5f;
    const float Gravity = 24.0f;

    static void Main()
    {
        InitWindow(1280, 720, "C# Voxel Game - Survival & Creative");
        SetTargetFPS(144);
        DisableCursor();

        Camera3D camera = new() { Up = Vector3.UnitY, FovY = 70f, Projection = CameraProjection.Perspective };
        world.UpdateChunksAround(playerPos);

        Material material = LoadMaterialDefault();
        Texture2D atlas = AssetPacker.LoadAtlasFromPack();
        SetMaterialTexture(ref material, MaterialMapIndex.Albedo, atlas);

        while (!WindowShouldClose())
        {
            float dt = MathF.Min(GetFrameTime(), 0.05f);
            UpdateDayNightCycle(dt, ref material, out Color skyColor, out Vector3 sunPos, out Vector3 moonPos);
            HandleInput();
            UpdatePlayer(dt, ref camera);
            world.UpdateChunksAround(playerPos);

            Vector3 forward = Vector3.Normalize(camera.Target - camera.Position);
            float reach = isCreative ? 10f : 6f;
            bool hit = VoxelPhysics.Raycast(world.IsSolid, camera.Position, forward, reach, out Vector3 hitBlock, out Vector3 hitNormal);

            if (hit)
            {
                if (IsMouseButtonPressed(MouseButton.Left))
                    world.SetBlock((int)hitBlock.X, (int)hitBlock.Y, (int)hitBlock.Z, 0);
                else if (IsMouseButtonPressed(MouseButton.Right))
                {
                    Vector3 placePos = hitBlock + hitNormal;
                    if (isCreative || !IntersectsPlayer((int)placePos.X, (int)placePos.Y, (int)placePos.Z))
                        world.SetBlock((int)placePos.X, (int)placePos.Y, (int)placePos.Z, selectedBlock);
                }
            }

            world.RebuildDirtyChunks();

            BeginDrawing();
            ClearBackground(skyColor);

            BeginMode3D(camera);
            DrawCube(playerPos + sunPos, 6f, 6f, 6f, new Color(255, 240, 150, 255));
            DrawCube(playerPos + moonPos, 4.5f, 4.5f, 4.5f, new Color(210, 225, 255, 255));

            world.DrawChunks(material);
            if (hit) DrawCubeWires(hitBlock + new Vector3(0.5f), 1.01f, 1.01f, 1.01f, Color.Black);
            EndMode3D();

            DrawHUD(atlas);
            EndDrawing();
        }

        UnloadTexture(atlas);
        world.Dispose();
        CloseWindow();
    }

    static unsafe void UpdateDayNightCycle(float dt, ref Material material, out Color skyColor, out Vector3 sunPos, out Vector3 moonPos)
    {
        float speedMult = IsKeyDown(KeyboardKey.T) ? 20f : 1f;
        timeOfDay = (timeOfDay + (dt * speedMult) / DayLengthSeconds) % 1f;

        float angle = timeOfDay * MathF.PI * 2f;
        float sunHeight = MathF.Sin(angle);

        sunPos = new Vector3(MathF.Cos(angle) * 65f, sunHeight * 65f, 15f);
        moonPos = -sunPos;

        float dayFactor = Math.Clamp((sunHeight + 0.25f) / 0.6f, 0f, 1f);
        float sunsetFactor = MathF.Max(0f, 1f - MathF.Abs(sunHeight) * 4f);

        byte skyR = (byte)Math.Clamp(12 + dayFactor * 123 + sunsetFactor * 95, 0, 255);
        byte skyG = (byte)Math.Clamp(16 + dayFactor * 190 + sunsetFactor * 35, 0, 255);
        byte skyB = (byte)Math.Clamp(32 + dayFactor * 203, 0, 255);
        skyColor = new Color(skyR, skyG, skyB, (byte)255);

        byte light = (byte)(55 + dayFactor * 200);
        byte warmR = (byte)Math.Clamp(light + sunsetFactor * 35, 0, 255);
        material.Maps[(int)MaterialMapIndex.Albedo].Color = new Color(warmR, light, light, (byte)255);
    }

    static void HandleInput()
    {
        if (IsKeyPressed(KeyboardKey.C))
        {
            isCreative = !isCreative;
            playerVel = Vector3.Zero;
            isGrounded = false;
        }

        for (byte i = 1; i <= 6; i++)
            if (IsKeyPressed(KeyboardKey.Zero + i)) selectedBlock = i;

        float wheel = GetMouseWheelMove();
        if (wheel > 0) selectedBlock = (byte)(selectedBlock == 1 ? 6 : selectedBlock - 1);
        else if (wheel < 0) selectedBlock = (byte)(selectedBlock == 6 ? 1 : selectedBlock + 1);
    }

    static void DrawHUD(Texture2D atlas)
    {
        DrawLine(640 - 8, 360, 640 + 8, 360, Color.White);
        DrawLine(640, 360 - 8, 640, 360 + 8, Color.White);

        int hour = (int)(timeOfDay * 24f);
        int minute = (int)((timeOfDay * 24f - hour) * 60f);
        string modeLabel = isCreative ? "CREATIVE (Space: Up | Shift: Down)" : "SURVIVAL";

        DrawFPS(10, 10);
        DrawText($"Mode: {modeLabel} [C] | Time: {hour:D2}:{minute:D2} [T] | Y: {(int)playerPos.Y}/{VoxelChunk.Height}", 10, 35, 20, Color.White);

        int slotSize = 54;
        int startX = 640 - (6 * slotSize) / 2;
        int y = 645;

        for (byte i = 1; i <= 6; i++)
        {
            int x = startX + (i - 1) * slotSize;
            DrawRectangle(x, y, slotSize - 4, slotSize - 4, new Color(25, 25, 28, 190));

            int tileIndex = VoxelChunk.GetTileIndex(i, 2);
            DrawTexturePro(atlas, new Rectangle(tileIndex * 16f, 0f, 16f, 16f), new Rectangle(x + 7, y + 7, slotSize - 18, slotSize - 18), Vector2.Zero, 0f, Color.White);
            DrawText(i.ToString(), x + 4, y + 3, 12, Color.LightGray);

            if (i == selectedBlock)
                DrawRectangleLinesEx(new Rectangle(x - 2, y - 2, slotSize, slotSize), 3, Color.White);
        }

        string label = VoxelChunk.BlockNames[selectedBlock];
        DrawText(label, 640 - MeasureText(label, 20) / 2, y - 28, 20, Color.White);
    }

    static void UpdatePlayer(float dt, ref Camera3D camera)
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

        if (isCreative)
        {
            float vertical = 0f;
            if (IsKeyDown(KeyboardKey.Space)) vertical += 1f;
            if (IsKeyDown(KeyboardKey.LeftShift)) vertical -= 1f;

            playerPos += (wishDir + new Vector3(0, vertical, 0)) * CreativeSpeed * dt;
        }
        else
        {
            playerVel.X = wishDir.X * MoveSpeed;
            playerVel.Z = wishDir.Z * MoveSpeed;

            if (isGrounded && IsKeyDown(KeyboardKey.Space))
            {
                playerVel.Y = JumpForce;
                isGrounded = false;
            }
            playerVel.Y -= Gravity * dt;

            VoxelPhysics.MoveBox(world.IsSolid, ref playerPos, PlayerWidth, PlayerHeight, new Vector3(playerVel.X * dt, 0, 0));
            VoxelPhysics.MoveBox(world.IsSolid, ref playerPos, PlayerWidth, PlayerHeight, new Vector3(0, 0, playerVel.Z * dt));

            isGrounded = false;
            if (VoxelPhysics.MoveBox(world.IsSolid, ref playerPos, PlayerWidth, PlayerHeight, new Vector3(0, playerVel.Y * dt, 0)))
            {
                if (playerVel.Y < 0)
                {
                    isGrounded = true;
                    // Record safe solid ground position away from edges
                    int bx = (int)MathF.Floor(playerPos.X);
                    int by = (int)MathF.Floor(playerPos.Y - 0.1f);
                    int bz = (int)MathF.Floor(playerPos.Z);
                    if (world.IsSolid(bx, by, bz))
                        lastSafePos = new Vector3(bx + 0.5f, by + 1.05f, bz + 0.5f);
                }
                playerVel.Y = 0;
            }

            // Respawn back onto last solid ground instead of above the void hole
            if (playerPos.Y < -15f)
            {
                playerPos = lastSafePos;
                playerVel = Vector3.Zero;
            }
        }

        Vector3 lookDir = new(MathF.Cos(pitch) * MathF.Cos(yaw), MathF.Sin(pitch), MathF.Cos(pitch) * MathF.Sin(yaw));
        camera.Position = playerPos + new Vector3(0f, EyeHeight, 0f);
        camera.Target = camera.Position + lookDir;
    }

    static bool IntersectsPlayer(int bx, int by, int bz)
    {
        float halfW = PlayerWidth / 2f;
        return playerPos.X + halfW > bx && playerPos.X - halfW < bx + 1f &&
               playerPos.Y + PlayerHeight > by && playerPos.Y < by + 1f &&
               playerPos.Z + halfW > bz && playerPos.Z - halfW < bz + 1f;
    }
}
