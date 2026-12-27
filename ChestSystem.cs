using System.Numerics;
using Raylib_cs;
using static Raylib_cs.Raylib;

namespace VoxelEngine;

public class ChestState
{
    public readonly ItemStack[] Slots = new ItemStack[27];
    public byte Facing = FurnaceSystem.DefaultFacing;
    public bool IsEmpty => Array.TrueForAll(Slots, s => s.Id == ItemId.None);
}

public class ChestSystem
{
    private readonly Dictionary<(int x, int y, int z), ChestState> _chests = new();
    public (int x, int y, int z)? ActiveChestPos { get; private set; }
    public bool IsOpen => ActiveChestPos.HasValue;

    public IReadOnlyDictionary<(int x, int y, int z), ChestState> AllChests => _chests;

    public void Clear()
    {
        _chests.Clear();
        ActiveChestPos = null;
    }

    public ChestState GetOrCreate(int x, int y, int z)
    {
        if (!_chests.TryGetValue((x, y, z), out var state))
        {
            state = new ChestState();
            _chests[(x, y, z)] = state;
        }
        return state;
    }

    public byte GetFacing(int x, int y, int z) =>
        _chests.TryGetValue((x, y, z), out var c) ? c.Facing : FurnaceSystem.DefaultFacing;

    // A chest can only be broken once empty, so its contents can't be lost.
    public bool HasItems(int x, int y, int z) =>
        _chests.TryGetValue((x, y, z), out var c) && !c.IsEmpty;

    public void Remove(int x, int y, int z) => _chests.Remove((x, y, z));

    public void Open(int x, int y, int z)
    {
        GetOrCreate(x, y, z);
        ActiveChestPos = (x, y, z);
        EnableCursor();
    }

    public void Close(SurvivalSystem survival)
    {
        if (ActiveChestPos is not { } pos) return;

        // Put the held stack away; if the player has no room, leave it in the chest.
        var held = survival.CursorStack;
        if (held.Id != ItemId.None && !survival.AddItem(held.Id, held.Count))
        {
            var slots = GetOrCreate(pos.x, pos.y, pos.z).Slots;
            int free = Array.FindIndex(slots, s => s.Id == ItemId.None);
            if (free >= 0) slots[free] = held;
        }
        survival.CursorStack = default;

        ActiveChestPos = null;
        DisableCursor();
    }

    public void DrawGUI(Texture2D atlas, SurvivalSystem survival)
    {
        if (ActiveChestPos is not { } pos) return;
        var chest = GetOrCreate(pos.x, pos.y, pos.z);

        DrawRectangle(0, 0, 1280, 720, new Color(0, 0, 0, 140));
        Rectangle panel = new(360, 140, 560, 530);
        DrawRectangleRec(panel, new Color(198, 198, 198, 255));
        DrawRectangleLinesEx(panel, 4, new Color(85, 85, 85, 255));

        DrawText("Chest", 390, 162, 24, new Color(55, 55, 55, 255));
        DrawText("LMB: Move Stack | RMB: Place 1 | E: Close", 390, 190, 16, new Color(90, 90, 90, 255));

        Vector2 mouse = GetMousePosition();
        for (int i = 0; i < chest.Slots.Length; i++)
        {
            Rectangle rect = new(392 + (i % 9) * 56, 222 + (i / 9) * 56, 52, 52);
            survival.HandleSlotClick(rect, ref chest.Slots[i], mouse);
            SurvivalSystem.DrawGuiSlot(rect, chest.Slots[i], atlas, mouse);
        }

        survival.DrawInventorySlots(atlas, mouse);
        survival.DrawCursorStack(atlas, mouse);
    }
}
