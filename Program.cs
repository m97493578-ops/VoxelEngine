using System.Numerics;
#if BROWSER
using System.Runtime.InteropServices.JavaScript;
#endif
using Raylib_cs;
using static Raylib_cs.Raylib;

namespace VoxelEngine;

partial class Program
{
    static readonly VoxelWorld world = new();
    static readonly SurvivalSystem survival = new();
    static readonly FurnaceSystem furnaces = new();
    static readonly ChestSystem chests = new();
    static readonly PlayerController player = new();

    static Camera3D camera = new() { Up = Vector3.UnitY, FovY = 70f, Projection = CameraProjection.Perspective };
    static Material material;
    static Texture2D atlas;

    static float timeOfDay = 0.50f;
    static float saveToastTimer = 0f;
    static float lastDayFactor = 1f;
    const float DayLengthSeconds = 180f;

    static void Main()
    {
#if !BROWSER
        InitGame();
        while (!WindowShouldClose())
            UpdateFrame();

        survival.CloseCrafting();
        furnaces.Close(survival);
        chests.Close(survival);
        SaveGame();
        UnloadTexture(atlas);
        world.Dispose();
        CloseWindow();
#endif
    }

#if BROWSER
    [JSExport]
#endif
    public static void InitGame()
    {
        InitWindow(1280, 720, "C# Voxel Game - Copper Smelting & Furnaces");
        SetTargetFPS(144);
#if !BROWSER
        DisableCursor();
#endif

        if (WorldStorage.TryLoad(world, player, survival, furnaces, chests, ref timeOfDay))
            saveToastTimer = 2.5f;

        world.UpdateChunksAround(player.Pos);

        material = LoadMaterialDefault();
        atlas = AssetPacker.LoadAtlasFromPack();
        SetMaterialTexture(ref material, MaterialMapIndex.Albedo, atlas);
    }

#if BROWSER
    [JSExport]
#endif
    public static bool IsGuiOpen() => survival.CraftingOpen || furnaces.IsOpen || chests.IsOpen;

#if BROWSER
    [JSExport]
#endif
    public static void SaveGame()
    {
        WorldStorage.Save(world, player, survival, furnaces, chests, timeOfDay);
    }

#if BROWSER
    [JSExport]
#endif
    public static void UpdateFrame()
    {
        float dt = MathF.Min(GetFrameTime(), 0.05f);
        if (saveToastTimer > 0f) saveToastTimer -= dt;

        bool typing = UpdateChat(dt);

        if (!typing && IsKeyPressed(KeyboardKey.F5))
        {
            SaveGame();
            saveToastTimer = 2.0f;
        }

        UpdateDayNightCycle(dt, out float dayFactor, out Color skyColor, out Vector3 sunPos, out Vector3 moonPos);
        furnaces.Update(dt, world);

        if (MathF.Abs(dayFactor - lastDayFactor) > 0.03f)
        {
            lastDayFactor = dayFactor;
            world.MarkAllDirty();
        }

        bool anyGuiOpen = IsGuiOpen();

        if (!typing && IsKeyPressed(KeyboardKey.E) && !player.IsCreative)
        {
            if (chests.IsOpen) chests.Close(survival);
            else if (furnaces.IsOpen) furnaces.Close(survival);
            else if (survival.CraftingOpen) survival.CloseCrafting();
            else survival.OpenCrafting(table: false);
            anyGuiOpen = IsGuiOpen();
        }

        if (!anyGuiOpen && !typing)
            player.Update(dt, world, survival, ref camera);

        world.UpdateChunksAround(player.Pos);

        Vector3 forward = Vector3.Normalize(camera.Target - camera.Position);
        float reach = player.IsCreative ? 10f : 6f;
        bool hit = VoxelPhysics.Raycast(world.IsTargetable, camera.Position, forward, reach, out Vector3 hitBlock, out Vector3 hitNormal);

        if (!anyGuiOpen && !typing)
            HandleBlockInteraction(dt, hit, hitBlock, hitNormal);

        world.RebuildDirtyChunks(dayFactor, furnaces.IsFurnaceBurning, (x, y, z) =>
            world.GetBlock(x, y, z) == (byte)ItemId.Chest ? chests.GetFacing(x, y, z) : furnaces.GetFacing(x, y, z));

        BeginDrawing();
        ClearBackground(skyColor);

        BeginMode3D(camera);
        DrawCube(player.Pos + sunPos, 6f, 6f, 6f, new Color(255, 240, 150, 255));
        DrawCube(player.Pos + moonPos, 4.5f, 4.5f, 4.5f, new Color(210, 225, 255, 255));
        world.DrawChunks(material);

        if (hit)
        {
            DrawCubeWires(hitBlock + new Vector3(0.5f), 1.01f, 1.01f, 1.01f, Color.Black);
            if (survival.BreakProgress > 0f)
            {
                float s = 1.02f * survival.BreakProgress;
                DrawCube(hitBlock + new Vector3(0.5f), s, s, s, new Color(0, 0, 0, 110));
            }
        }
        EndMode3D();

        DrawHUD(atlas);
        survival.DrawCraftingGUI(atlas);
        furnaces.DrawGUI(atlas, survival);
        chests.DrawGUI(atlas, survival);
        DrawChat();
        EndDrawing();
    }

    static ItemId GetCreativeItem(int slotIndex) => slotIndex switch
    {
        7 => ItemId.Torch,
        8 => ItemId.Furnace,
        _ => (ItemId)(slotIndex + 1)
    };

    static void HandleBlockInteraction(float dt, bool hit, Vector3 hitBlock, Vector3 hitNormal)
    {
        if (player.IsCreative)
        {
            if (hit && IsMouseButtonPressed(MouseButton.Left))
            {
                int bx = (int)hitBlock.X, by = (int)hitBlock.Y, bz = (int)hitBlock.Z;
                if (chests.HasItems(bx, by, bz))
                {
                    ShowChatMessage("Empty the chest first");
                    return;
                }
                chests.Remove(bx, by, bz);
                if (world.GetBlock(bx, by, bz) == (byte)ItemId.Furnace)
                    furnaces.RemoveFurnace(bx, by, bz);
                world.SetBlock(bx, by, bz, 0);
            }
            else if (hit && IsMouseButtonPressed(MouseButton.Right))
            {
                Vector3 p = hitBlock + hitNormal;
                byte placeId = (byte)GetCreativeItem(player.CreativeBlock - 1);
                PlaceBlock((int)p.X, (int)p.Y, (int)p.Z, placeId);
            }
            return;
        }

        byte targetId = hit ? world.GetBlock((int)hitBlock.X, (int)hitBlock.Y, (int)hitBlock.Z) : (byte)0;
        bool breaking = IsMouseButtonDown(MouseButton.Left);
        if (breaking && targetId == (byte)ItemId.Chest && chests.HasItems((int)hitBlock.X, (int)hitBlock.Y, (int)hitBlock.Z))
        {
            ShowChatMessage("Empty the chest first");
            breaking = false;
        }
        if (survival.UpdateMining(dt, breaking, hit, hitBlock, targetId))
        {
            int bx = (int)hitBlock.X, by = (int)hitBlock.Y, bz = (int)hitBlock.Z;
            if (targetId == (byte)ItemId.Furnace)
                furnaces.RemoveFurnace(bx, by, bz, survival);
            chests.Remove(bx, by, bz);
            world.SetBlock(bx, by, bz, 0);
        }

        if (hit && IsMouseButtonPressed(MouseButton.Right))
        {
            if (targetId == (byte)ItemId.CraftingTable)
            {
                survival.OpenCrafting(table: true);
                return;
            }
            if (targetId == (byte)ItemId.Furnace)
            {
                furnaces.Open((int)hitBlock.X, (int)hitBlock.Y, (int)hitBlock.Z);
                return;
            }
            if (targetId == (byte)ItemId.Chest)
            {
                chests.Open((int)hitBlock.X, (int)hitBlock.Y, (int)hitBlock.Z);
                return;
            }

            ItemId held = survival.HeldItem.Id;
            Vector3 p = hitBlock + hitNormal;
            bool canPlace = held == ItemId.Torch || !player.IntersectsBlock((int)p.X, (int)p.Y, (int)p.Z);
            if (SurvivalSystem.IsPlaceableBlock(held) && canPlace && survival.ConsumeSelected())
                PlaceBlock((int)p.X, (int)p.Y, (int)p.Z, (byte)held);
        }
    }

    static void PlaceBlock(int x, int y, int z, byte id)
    {
        world.SetBlock(x, y, z, id);
        if (id == (byte)ItemId.Furnace)
            furnaces.GetOrCreate(x, y, z).Facing = FurnaceSystem.FacingTowards(player.Yaw);
        else if (id == (byte)ItemId.Chest)
            chests.GetOrCreate(x, y, z).Facing = FurnaceSystem.FacingTowards(player.Yaw);
    }

    static void UpdateDayNightCycle(float dt, out float dayFactor, out Color skyColor, out Vector3 sunPos, out Vector3 moonPos)
    {
        timeOfDay = (timeOfDay + dt / DayLengthSeconds) % 1f;

        float angle = (timeOfDay - 0.25f) * MathF.PI * 2f;
        float sunHeight = MathF.Sin(angle);

        sunPos = new Vector3(MathF.Cos(angle) * 65f, sunHeight * 65f, 15f);
        moonPos = -sunPos;

        dayFactor = Math.Clamp((sunHeight + 0.25f) / 0.6f, 0f, 1f);
        float sunsetFactor = MathF.Max(0f, 1f - MathF.Abs(sunHeight) * 4f);

        skyColor = new Color(
            (byte)Math.Clamp(12 + dayFactor * 123 + sunsetFactor * 95, 0, 255),
            (byte)Math.Clamp(16 + dayFactor * 190 + sunsetFactor * 35, 0, 255),
            (byte)Math.Clamp(32 + dayFactor * 203, 0, 255),
            (byte)255
        );
    }

    static void DrawHUD(Texture2D atlas)
    {
        DrawLine(640 - 8, 360, 640 + 8, 360, Color.White);
        DrawLine(640, 360 - 8, 640, 360 + 8, Color.White);

        int hour = (int)(timeOfDay * 24f);
        int minute = (int)((timeOfDay * 24f - hour) * 60f);
        string modeText = player.IsCreative ? "CREATIVE" : "SURVIVAL [E: Craft | RMB Table/Furnace]";

        DrawFPS(10, 10);
        DrawText($"Mode: {modeText} | Time: {hour:D2}:{minute:D2} | Chat [Enter] | Save [F5]", 10, 35, 20, Color.White);

        if (saveToastTimer > 0f)
            DrawText("World Saved", 10, 62, 18, Color.Lime);

        if (IsGuiOpen()) return;

        int slotSize = 54;
        int startX = 640 - (9 * slotSize) / 2;
        int y = 645;

        for (int i = 0; i < 9; i++)
        {
            int x = startX + i * slotSize;
            DrawRectangle(x, y, slotSize - 4, slotSize - 4, new Color(25, 25, 28, 190));

            ItemId id = player.IsCreative ? GetCreativeItem(i) : survival.Hotbar[i].Id;
            int count = player.IsCreative ? 0 : survival.Hotbar[i].Count;

            if (id != ItemId.None)
            {
                int tile = SurvivalSystem.GetItemTile(id);
                Color tint = SurvivalSystem.GetItemTint(id);
                DrawTexturePro(atlas, new Rectangle(tile * 16f, 0f, 16f, 16f), new Rectangle(x + 7, y + 7, slotSize - 18, slotSize - 18), Vector2.Zero, 0f, tint);
                if (!player.IsCreative && count > 1)
                    DrawText(count.ToString(), x + slotSize - 22, y + slotSize - 20, 14, Color.White);
            }

            DrawText((i + 1).ToString(), x + 4, y + 3, 12, Color.LightGray);
            bool selected = player.IsCreative ? (player.CreativeBlock == i + 1) : (survival.SelectedSlot == i);
            if (selected)
                DrawRectangleLinesEx(new Rectangle(x - 2, y - 2, slotSize, slotSize), 3, Color.White);
        }

        ItemId heldId = player.IsCreative ? GetCreativeItem(player.CreativeBlock - 1) : survival.HeldItem.Id;
        string label = SurvivalSystem.GetItemName(heldId);
        DrawText(label, 640 - MeasureText(label, 20) / 2, y - 28, 20, Color.White);
    }
}
