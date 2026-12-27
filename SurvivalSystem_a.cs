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
    Torch = 17,
    CopperIngot = 18, CopperPickaxe = 19, CopperAxe = 20, CopperSword = 21,
    Furnace = 22,
    Chest = 23
}

public struct ItemStack
{
    public ItemId Id;
    public int Count;
}

public partial class SurvivalSystem
{
    public readonly ItemStack[] Hotbar = new ItemStack[9];
    public readonly ItemStack[] Inventory = new ItemStack[27];
    public readonly ItemStack[] CraftGrid = new ItemStack[9];
    public ItemStack CursorStack;

    public int SelectedSlot = 0;
    public bool CraftingOpen = false;
    public bool UsingTable = false;
    public float BreakProgress = 0f;
    private Vector3 _breakingBlock = new(-999);

    public ItemStack HeldItem => Hotbar[SelectedSlot];

    public static bool IsPlaceableBlock(ItemId id) =>
        ((byte)id >= 1 && (byte)id <= 9) || id == ItemId.Torch || id == ItemId.Furnace || id == ItemId.Chest;

    public static bool IsStackable(ItemId id) =>
        id != ItemId.None && (((byte)id <= 10) || id == ItemId.Torch || id == ItemId.CopperIngot || id == ItemId.Furnace || id == ItemId.Chest);

    public static Color GetItemTint(ItemId id) => id switch
    {
        ItemId.StoneSword => Color.LightGray,
        ItemId.CopperSword => new Color(225, 130, 85, 255),
        _ => Color.White
    };

    public static int GetItemTile(ItemId id) => id switch
    {
        ItemId.Grass => 1, ItemId.Stone => 3, ItemId.Planks => 4,
        ItemId.Sand => 5, ItemId.Copper => 6, ItemId.Dirt => 2,
        ItemId.Log => 7, ItemId.Leaves => 8, ItemId.CraftingTable => 9,
        ItemId.Stick => 10, ItemId.WoodPickaxe => 11, ItemId.WoodAxe => 12,
        ItemId.WoodSword => 13, ItemId.StonePickaxe => 14, ItemId.StoneAxe => 15,
        ItemId.StoneSword => 13, ItemId.Torch => 16,
        ItemId.CopperIngot => 17, ItemId.CopperPickaxe => 18,
        ItemId.CopperAxe => 19, ItemId.CopperSword => 13,
        ItemId.Furnace => 20,
        ItemId.Chest => 24,
        _ => 0
    };

    public static string GetItemName(ItemId id) => id switch
    {
        ItemId.Grass => "Grass", ItemId.Stone => "Stone", ItemId.Planks => "Wood Planks",
        ItemId.Sand => "Sand", ItemId.Copper => "Copper Ore", ItemId.Dirt => "Dirt",
        ItemId.Log => "Oak Log", ItemId.Leaves => "Oak Leaves", ItemId.CraftingTable => "Crafting Table",
        ItemId.Stick => "Stick", ItemId.WoodPickaxe => "Wooden Pickaxe", ItemId.WoodAxe => "Wooden Axe",
        ItemId.WoodSword => "Wooden Sword", ItemId.StonePickaxe => "Stone Pickaxe",
        ItemId.StoneAxe => "Stone Axe", ItemId.StoneSword => "Stone Sword",
        ItemId.Torch => "Torch",
        ItemId.CopperIngot => "Copper Ingot", ItemId.CopperPickaxe => "Copper Pickaxe",
        ItemId.CopperAxe => "Copper Axe", ItemId.CopperSword => "Copper Sword",
        ItemId.Furnace => "Furnace",
        ItemId.Chest => "Chest",
        _ => "Empty Hand"
    };

    // Fills the hotbar first, then the inventory above it.
    // Returns false if there was no room.
    public bool AddItem(ItemId id, int count)
    {
        if (id == ItemId.None || count <= 0) return true;

        if (IsStackable(id) && (TryStack(Hotbar, id, count) || TryStack(Inventory, id, count))) return true;
        return TryFillEmpty(Hotbar, id, count) || TryFillEmpty(Inventory, id, count);
    }

    private static bool TryStack(ItemStack[] slots, ItemId id, int count)
    {
        for (int i = 0; i < slots.Length; i++)
            if (slots[i].Id == id) { slots[i].Count += count; return true; }
        return false;
    }

    private static bool TryFillEmpty(ItemStack[] slots, ItemId id, int count)
    {
        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i].Id != ItemId.None) continue;
            slots[i] = new ItemStack { Id = id, Count = count };
            return true;
        }
        return false;
    }

    public bool ConsumeSelected(int count = 1)
    {
        if (Hotbar[SelectedSlot].Count < count) return false;
        Hotbar[SelectedSlot].Count -= count;
        if (Hotbar[SelectedSlot].Count <= 0) Hotbar[SelectedSlot] = default;
        return true;
    }

    public float GetBreakDuration(byte blockId)
    {
        ItemId tool = HeldItem.Id;
        return (ItemId)blockId switch
        {
            ItemId.Torch => 0.05f,
            ItemId.Leaves => 0.25f,
            ItemId.Grass or ItemId.Dirt or ItemId.Sand => 0.45f,
            ItemId.Log or ItemId.Planks or ItemId.CraftingTable or ItemId.Chest => tool switch
            {
                ItemId.CopperAxe => 0.22f,
                ItemId.StoneAxe => 0.35f,
                ItemId.WoodAxe => 0.6f,
                _ => 1.5f
            },
            ItemId.Stone or ItemId.Copper or ItemId.Furnace => tool switch
            {
                ItemId.CopperPickaxe => 0.30f,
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
        bool hasPick = tool is ItemId.WoodPickaxe or ItemId.StonePickaxe or ItemId.CopperPickaxe;
        return (ItemId)blockId switch
        {
            ItemId.Grass => ItemId.Dirt,
            ItemId.Stone => hasPick ? ItemId.Stone : ItemId.None,
            ItemId.Copper => hasPick ? ItemId.Copper : ItemId.None,
            ItemId.Furnace => hasPick ? ItemId.Furnace : ItemId.None,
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
}
