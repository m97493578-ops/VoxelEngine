using System.Numerics;
using Raylib_cs;
using static Raylib_cs.Raylib;

namespace VoxelEngine;

public enum ItemId : byte
{
    None = 0,
    Grass = 1, Stone = 2, Planks = 3, Sand = 4, Copper = 5, Dirt = 6,
    Log = 7, Leaves = 8, CraftingTable = 9,
    Stick = 10, WoodPickaxe = 11, WoodAxe = 12, WoodSword = 13,
    StonePickaxe = 14, StoneAxe = 15, StoneSword = 16,
    Torch = 17
}

public struct ItemStack
{
    public ItemId Id;
    public int Count;
}

public record Recipe(string Name, ItemId Output, int OutCount, bool NeedsTable, (ItemId Id, int Count)[] Inputs);

public class SurvivalSystem
{
    public readonly ItemStack[] Hotbar = new ItemStack[9];
    public int SelectedSlot = 0;
    public bool CraftingOpen = false;
    public float BreakProgress = 0f;
    private Vector3 _breakingBlock = new(-999);

    public ItemStack HeldItem => Hotbar[SelectedSlot];

    public static readonly Recipe[] Recipes = {
        new("4x Wood Planks (from Log)", ItemId.Planks, 4, false, [(ItemId.Log, 1)]),
        new("4x Sticks (from Planks)", ItemId.Stick, 4, false, [(ItemId.Planks, 2)]),
        new("4x Torches (Stick + Planks)", ItemId.Torch, 4, false, [(ItemId.Stick, 1), (ItemId.Planks, 1)]),
        new("Crafting Table (4 Planks)", ItemId.CraftingTable, 1, false, [(ItemId.Planks, 4)]),
        new("Wooden Pickaxe", ItemId.WoodPickaxe, 1, true, [(ItemId.Planks, 3), (ItemId.Stick, 2)]),
        new("Wooden Axe", ItemId.WoodAxe, 1, true, [(ItemId.Planks, 3), (ItemId.Stick, 2)]),
        new("Wooden Sword", ItemId.WoodSword, 1, true, [(ItemId.Planks, 2), (ItemId.Stick, 1)]),
        new("Stone Pickaxe", ItemId.StonePickaxe, 1, true, [(ItemId.Stone, 3), (ItemId.Stick, 2)]),
        new("Stone Axe", ItemId.StoneAxe, 1, true, [(ItemId.Stone, 3), (ItemId.Stick, 2)]),
        new("Stone Sword", ItemId.StoneSword, 1, true, [(ItemId.Stone, 2), (ItemId.Stick, 1)])
    };

    public static bool IsPlaceableBlock(ItemId id) => ((byte)id >= 1 && (byte)id <= 9) || id == ItemId.Torch;

    public static int GetItemTile(ItemId id) => id switch
    {
        ItemId.Grass => 1, ItemId.Stone => 3, ItemId.Planks => 4,
        ItemId.Sand => 5, ItemId.Copper => 6, ItemId.Dirt => 2,
        ItemId.Log => 7, ItemId.Leaves => 8, ItemId.CraftingTable => 9,
        ItemId.Stick => 10, ItemId.WoodPickaxe => 11, ItemId.WoodAxe => 12,
        ItemId.WoodSword => 13, ItemId.StonePickaxe => 14, ItemId.StoneAxe => 15,
        ItemId.StoneSword => 13, ItemId.Torch => 16,
        _ => 0
    };

    public static string GetItemName(ItemId id) => id switch
    {
        ItemId.Grass => "Grass", ItemId.Stone => "Stone", ItemId.Planks => "Wood Planks",
        ItemId.Sand => "Sand", ItemId.Copper => "Copper", ItemId.Dirt => "Dirt",
        ItemId.Log => "Oak Log", ItemId.Leaves => "Oak Leaves", ItemId.CraftingTable => "Crafting Table",
        ItemId.Stick => "Stick", ItemId.WoodPickaxe => "Wooden Pickaxe", ItemId.WoodAxe => "Wooden Axe",
        ItemId.WoodSword => "Wooden Sword", ItemId.StonePickaxe => "Stone Pickaxe",
        ItemId.StoneAxe => "Stone Axe", ItemId.StoneSword => "Stone Sword",
        ItemId.Torch => "Torch",
        _ => "Empty Hand"
    };

    public void AddItem(ItemId id, int count)
    {
        if (id == ItemId.None || count <= 0) return;
        bool stackable = (byte)id <= 10 || id == ItemId.Torch;

        if (stackable)
        {
            for (int i = 0; i < Hotbar.Length; i++)
                if (Hotbar[i].Id == id) { Hotbar[i].Count += count; return; }
        }

        for (int i = 0; i < Hotbar.Length; i++)
        {
            if (Hotbar[i].Id == ItemId.None)
            {
                Hotbar[i] = new ItemStack { Id = id, Count = count };
                return;
            }
        }
    }

    public bool ConsumeSelected(int count = 1)
    {
        if (Hotbar[SelectedSlot].Count < count) return false;
        Hotbar[SelectedSlot].Count -= count;
        if (Hotbar[SelectedSlot].Count <= 0) Hotbar[SelectedSlot] = default;
        return true;
    }

    public int CountItem(ItemId id) => Hotbar.Where(s => s.Id == id).Sum(s => s.Count);

    public bool CanCraft(Recipe r, bool nearTable)
    {
        if (r.NeedsTable && !nearTable) return false;
        return r.Inputs.All(req => CountItem(req.Id) >= req.Count);
    }

    public void Craft(Recipe r, bool nearTable)
    {
        if (!CanCraft(r, nearTable)) return;
        foreach (var (id, needed) in r.Inputs)
        {
            int rem = needed;
            for (int i = 0; i < Hotbar.Length && rem > 0; i++)
            {
                if (Hotbar[i].Id != id) continue;
                int take = Math.Min(Hotbar[i].Count, rem);
                Hotbar[i].Count -= take;
                rem -= take;
                if (Hotbar[i].Count <= 0) Hotbar[i] = default;
            }
        }
        AddItem(r.Output, r.OutCount);
    }

    public float GetBreakDuration(byte blockId)
    {
        ItemId tool = HeldItem.Id;
        return (ItemId)blockId switch
        {
            ItemId.Torch => 0.05f,
            ItemId.Leaves => 0.25f,
            ItemId.Grass or ItemId.Dirt or ItemId.Sand => 0.45f,
            ItemId.Log or ItemId.Planks or ItemId.CraftingTable => tool switch
            {
                ItemId.StoneAxe => 0.35f,
                ItemId.WoodAxe => 0.6f,
                _ => 1.5f
            },
            ItemId.Stone or ItemId.Copper => tool switch
            {
                ItemId.StonePickaxe => 0.5f,
                ItemId.WoodPickaxe => 0.95f,
                _ => 3.5f
            },
            _ => 0.5f
        };
    }

    public ItemId GetBlockDrop(byte blockId)
    {
        ItemId tool = HeldItem.Id;
        bool hasPick = tool is ItemId.WoodPickaxe or ItemId.StonePickaxe;
        return (ItemId)blockId switch
        {
            ItemId.Grass => ItemId.Dirt,
            ItemId.Stone => hasPick ? ItemId.Stone : ItemId.None,
            ItemId.Copper => hasPick ? ItemId.Copper : ItemId.None,
            ItemId.Leaves => ItemId.None,
            _ => (ItemId)blockId
        };
    }

    public bool UpdateMining(float dt, bool isHoldingBreak, bool hit, Vector3 hitBlock, byte blockId)
    {
        if (!isHoldingBreak || !hit || blockId == 0)
        {
            BreakProgress = 0f;
            _breakingBlock = new(-999);
            return false;
        }

        if (hitBlock != _breakingBlock)
        {
            _breakingBlock = hitBlock;
            BreakProgress = 0f;
        }

        BreakProgress += dt / GetBreakDuration(blockId);
        if (BreakProgress >= 1f)
        {
            BreakProgress = 0f;
            AddItem(GetBlockDrop(blockId), 1);
            return true;
        }
        return false;
    }

    public void DrawCraftingOverlay(bool nearTable)
    {
        if (!CraftingOpen) return;

        DrawRectangle(340, 95, 600, 520, new Color(20, 22, 26, 235));
        DrawRectangleLines(340, 95, 600, 520, Color.White);

        string header = nearTable ? "CRAFTING TABLE (Press 1-9 / 0 to Craft | E to Close)" : "HAND CRAFTING (Place & Stand Near Table for Tools | E to Close)";
        DrawText(header, 360, 115, 17, nearTable ? Color.Lime : Color.Gold);

        for (int i = 0; i < Recipes.Length; i++)
        {
            Recipe r = Recipes[i];
            int y = 152 + i * 44;
            bool ok = CanCraft(r, nearTable);
            Color rowCol = ok ? Color.White : Color.Gray;

            int keyNum = (i + 1) % 10;
            KeyboardKey key = i == 9 ? KeyboardKey.Zero : (KeyboardKey.One + i);

            string reqText = string.Join(" + ", r.Inputs.Select(x => $"{x.Count}x {GetItemName(x.Id)}"));
            DrawText($"[{keyNum}] {r.Name}", 365, y, 18, rowCol);
            DrawText(reqText, 665, y + 2, 15, ok ? Color.LightGray : Color.DarkGray);

            if (IsKeyPressed(key) && ok)
                Craft(r, nearTable);
        }
    }
}
