using System.Numerics;
using Raylib_cs;
using static Raylib_cs.Raylib;

namespace VoxelEngine;

public class FurnaceState
{
    public ItemStack Input;
    public ItemStack Fuel;
    public ItemStack Output;
    public float BurnTimeRemaining;
    public float BurnTimeTotal;
    public float CookProgress;
    public byte Facing = FurnaceSystem.DefaultFacing; // Mesh face index of the front.
    public bool IsBurning => BurnTimeRemaining > 0f;
}

public class FurnaceSystem
{
    private readonly Dictionary<(int x, int y, int z), FurnaceState> _furnaces = new();
    public (int x, int y, int z)? ActiveFurnacePos { get; private set; }
    public bool IsOpen => ActiveFurnacePos.HasValue;

    public const float CookDuration = 4.0f;
    public const byte DefaultFacing = 4; // +Z, where every front pointed before furnaces could turn.

    public IReadOnlyDictionary<(int x, int y, int z), FurnaceState> AllFurnaces => _furnaces;

    public void Clear()
    {
        _furnaces.Clear();
        ActiveFurnacePos = null;
    }

    public void SetFurnaceState(int x, int y, int z, FurnaceState state)
    {
        _furnaces[(x, y, z)] = state;
    }

    public FurnaceState GetOrCreate(int x, int y, int z)
    {
        if (!_furnaces.TryGetValue((x, y, z), out var state))
        {
            state = new FurnaceState();
            _furnaces[(x, y, z)] = state;
        }
        return state;
    }

    public void RemoveFurnace(int x, int y, int z, SurvivalSystem? survival = null)
    {
        if (_furnaces.Remove((x, y, z), out var state) && survival != null)
        {
            if (state.Input.Id != ItemId.None) survival.AddItem(state.Input.Id, state.Input.Count);
            if (state.Fuel.Id != ItemId.None) survival.AddItem(state.Fuel.Id, state.Fuel.Count);
            if (state.Output.Id != ItemId.None) survival.AddItem(state.Output.Id, state.Output.Count);
        }

        if (ActiveFurnacePos == (x, y, z))
            Close(survival);
    }

    public bool IsFurnaceBurning(int x, int y, int z) =>
        _furnaces.TryGetValue((x, y, z), out var f) && f.IsBurning;

    public byte GetFacing(int x, int y, int z) =>
        _furnaces.TryGetValue((x, y, z), out var f) ? f.Facing : DefaultFacing;

    // The front points back at whoever placed it. Faces: 2 = -X, 3 = +X, 4 = +Z, 5 = -Z.
    public static byte FacingTowards(float yaw)
    {
        float x = MathF.Cos(yaw), z = MathF.Sin(yaw);
        if (MathF.Abs(x) > MathF.Abs(z)) return (byte)(x > 0 ? 2 : 3);
        return (byte)(z > 0 ? 5 : 4);
    }

    public void Open(int x, int y, int z)
    {
        GetOrCreate(x, y, z);
        ActiveFurnacePos = (x, y, z);
        EnableCursor();
    }

    public void Close(SurvivalSystem? survival = null)
    {
        if (!IsOpen) return;
        if (survival != null && survival.CursorStack.Id != ItemId.None)
        {
            survival.AddItem(survival.CursorStack.Id, survival.CursorStack.Count);
            survival.CursorStack = default;
        }
        ActiveFurnacePos = null;
        DisableCursor();
    }

    public static ItemId GetSmeltResult(ItemId input) => input switch
    {
        ItemId.Copper => ItemId.CopperIngot,
        _ => ItemId.None
    };

    public static float GetFuelDuration(ItemId fuel) => fuel switch
    {
        ItemId.Log => 8.0f,           // 2 items
        ItemId.Planks => 6.0f,        // 1.5 items
        ItemId.CraftingTable => 6.0f, // 1.5 items
        ItemId.Stick => 2.0f,         // 0.5 items
        _ => 0f
    };

    public void Update(float dt, VoxelWorld world)
    {
        foreach (var (pos, f) in _furnaces)
        {
            bool wasBurning = f.IsBurning;
            if (f.BurnTimeRemaining > 0f)
                f.BurnTimeRemaining = MathF.Max(0f, f.BurnTimeRemaining - dt);

            ItemId resultId = GetSmeltResult(f.Input.Id);
            bool canSmelt = resultId != ItemId.None &&
                            (f.Output.Id == ItemId.None || f.Output.Id == resultId);

            if (canSmelt && !f.IsBurning)
            {
                float fuelTime = GetFuelDuration(f.Fuel.Id);
                if (fuelTime > 0f)
                {
                    f.BurnTimeRemaining = fuelTime;
                    f.BurnTimeTotal = fuelTime;
                    f.Fuel.Count--;
                    if (f.Fuel.Count <= 0) f.Fuel = default;
                }
            }

            if (canSmelt && f.IsBurning)
            {
                f.CookProgress += dt / CookDuration;
                if (f.CookProgress >= 1f)
                {
                    f.CookProgress = 0f;
                    f.Input.Count--;
                    if (f.Input.Count <= 0) f.Input = default;

                    f.Output.Id = resultId;
                    f.Output.Count++;
                }
            }
            else
            {
                f.CookProgress = 0f;
            }

            if (wasBurning != f.IsBurning)
                world.MarkLightingDirtyAround(pos.x, pos.y, pos.z);
        }
    }

    public void DrawGUI(Texture2D atlas, SurvivalSystem survival)
    {
        if (!ActiveFurnacePos.HasValue) return;
        var f = GetOrCreate(ActiveFurnacePos.Value.x, ActiveFurnacePos.Value.y, ActiveFurnacePos.Value.z);

        DrawRectangle(0, 0, 1280, 720, new Color(0, 0, 0, 140));
        Rectangle panel = new(360, 140, 560, 530);
        DrawRectangleRec(panel, new Color(198, 198, 198, 255));
        DrawRectangleLinesEx(panel, 4, new Color(85, 85, 85, 255));

        DrawText("Furnace", 390, 162, 24, new Color(55, 55, 55, 255));
        DrawText("LMB: Move Stack | RMB: Place 1 | E: Close", 390, 190, 16, new Color(90, 90, 90, 255));

        Vector2 mouse = GetMousePosition();

        // Input Slot (Top-Left)
        Rectangle inRect = new(470, 235, 52, 52);
        survival.HandleSlotClick(inRect, ref f.Input, mouse);
        SurvivalSystem.DrawGuiSlot(inRect, f.Input, atlas, mouse);

        // Flame Indicator
        float burnRatio = f.BurnTimeTotal > 0 ? f.BurnTimeRemaining / f.BurnTimeTotal : 0f;
        DrawRectangle(484, 297, 24, 24, new Color(110, 110, 110, 255));
        if (burnRatio > 0f)
        {
            int h = (int)(24 * burnRatio);
            DrawRectangle(484, 297 + (24 - h), 24, h, new Color(255, 130, 30, 255));
        }

        // Fuel Slot (Bottom-Left)
        Rectangle fuelRect = new(470, 330, 52, 52);
        survival.HandleSlotClick(fuelRect, ref f.Fuel, mouse);
        SurvivalSystem.DrawGuiSlot(fuelRect, f.Fuel, atlas, mouse);

        // Progress Bar
        DrawRectangle(555, 295, 90, 22, new Color(130, 130, 130, 255));
        DrawRectangle(555, 295, (int)(90 * f.CookProgress), 22, new Color(75, 195, 85, 255));

        // Output Slot (Right)
        Rectangle outRect = new(685, 282, 64, 64);
        SurvivalSystem.DrawGuiSlot(outRect, f.Output, atlas, mouse);
        if (f.Output.Id != ItemId.None && CheckCollisionPointRec(mouse, outRect) && IsMouseButtonPressed(MouseButton.Left))
        {
            bool canTake = survival.CursorStack.Id == ItemId.None ||
                           (survival.CursorStack.Id == f.Output.Id && SurvivalSystem.IsStackable(f.Output.Id));
            if (canTake)
            {
                survival.CursorStack.Id = f.Output.Id;
                survival.CursorStack.Count += f.Output.Count;
                f.Output = default;
            }
        }

        survival.DrawInventorySlots(atlas, mouse);

        // Cursor Stack
        if (survival.CursorStack.Id != ItemId.None)
        {
            int tile = SurvivalSystem.GetItemTile(survival.CursorStack.Id);
            Color tint = SurvivalSystem.GetItemTint(survival.CursorStack.Id);
            DrawTexturePro(atlas, new Rectangle(tile * 16f, 0f, 16f, 16f), new Rectangle(mouse.X - 20, mouse.Y - 20, 40, 40), Vector2.Zero, 0f, tint);
            if (survival.CursorStack.Count > 1)
                DrawText(survival.CursorStack.Count.ToString(), (int)mouse.X + 6, (int)mouse.Y + 6, 16, Color.White);
        }
    }
}
