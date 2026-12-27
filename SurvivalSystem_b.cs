using System.Numerics;
using Raylib_cs;
using static Raylib_cs.Raylib;

namespace VoxelEngine;

public partial class SurvivalSystem
{
    public void OpenCrafting(bool table)
    {
        CraftingOpen = true;
        UsingTable = table;
        EnableCursor();
    }

    public void CloseCrafting()
    {
        if (!CraftingOpen) return;
        CraftingOpen = false;
        UsingTable = false;

        if (CursorStack.Id != ItemId.None)
        {
            AddItem(CursorStack.Id, CursorStack.Count);
            CursorStack = default;
        }
        for (int i = 0; i < 9; i++)
        {
            if (CraftGrid[i].Id != ItemId.None)
            {
                AddItem(CraftGrid[i].Id, CraftGrid[i].Count);
                CraftGrid[i] = default;
            }
        }
        DisableCursor();
    }

    private ItemStack EvaluateRecipe()
    {
        int minR = 3, maxR = -1, minC = 3, maxC = -1, nonEmpty = 0;
        for (int r = 0; r < 3; r++)
        for (int c = 0; c < 3; c++)
        {
            if (CraftGrid[r * 3 + c].Id == ItemId.None) continue;
            nonEmpty++;
            if (r < minR) minR = r;
            if (r > maxR) maxR = r;
            if (c < minC) minC = c;
            if (c > maxC) maxC = c;
        }

        if (nonEmpty == 0) return default;
        int h = maxR - minR + 1;
        int w = maxC - minC + 1;

        ItemId At(int r, int c) => (r >= 0 && r < h && c >= 0 && c < w) ? CraftGrid[(minR + r) * 3 + (minC + c)].Id : ItemId.None;

        // 1. Shapeless 1x Log -> 4x Planks
        if (nonEmpty == 1 && At(0, 0) == ItemId.Log)
            return new ItemStack { Id = ItemId.Planks, Count = 4 };

        // 2. 2x1 Vertical Planks -> 4x Sticks
        if (nonEmpty == 2 && h == 2 && w == 1 && At(0, 0) == ItemId.Planks && At(1, 0) == ItemId.Planks)
            return new ItemStack { Id = ItemId.Stick, Count = 4 };

        // 3. 2x1 Planks over Stick -> 4x Torches
        if (nonEmpty == 2 && h == 2 && w == 1 && At(0, 0) == ItemId.Planks && At(1, 0) == ItemId.Stick)
            return new ItemStack { Id = ItemId.Torch, Count = 4 };

        // 4. 2x2 Planks -> 1x Crafting Table
        if (nonEmpty == 4 && h == 2 && w == 2 && At(0, 0) == ItemId.Planks && At(0, 1) == ItemId.Planks && At(1, 0) == ItemId.Planks && At(1, 1) == ItemId.Planks)
            return new ItemStack { Id = ItemId.CraftingTable, Count = 1 };

        // 5. 3x1 Vertical Sword (2 Head + 1 Stick)
        if (nonEmpty == 3 && h == 3 && w == 1 && At(1, 0) == At(0, 0) && At(2, 0) == ItemId.Stick)
        {
            if (At(0, 0) == ItemId.Planks) return new ItemStack { Id = ItemId.WoodSword, Count = 1 };
            if (At(0, 0) == ItemId.Stone) return new ItemStack { Id = ItemId.StoneSword, Count = 1 };
            if (At(0, 0) == ItemId.CopperIngot) return new ItemStack { Id = ItemId.CopperSword, Count = 1 };
        }

        // 6. 3x3 Pickaxe (3 top Head + 2 vertical Sticks)
        if (nonEmpty == 5 && h == 3 && w == 3 && At(0, 1) == At(0, 0) && At(0, 2) == At(0, 0) && At(1, 1) == ItemId.Stick && At(2, 1) == ItemId.Stick)
        {
            if (At(0, 0) == ItemId.Planks) return new ItemStack { Id = ItemId.WoodPickaxe, Count = 1 };
            if (At(0, 0) == ItemId.Stone) return new ItemStack { Id = ItemId.StonePickaxe, Count = 1 };
            if (At(0, 0) == ItemId.CopperIngot) return new ItemStack { Id = ItemId.CopperPickaxe, Count = 1 };
        }

        // 7. 3x2 Axe (Left or Right facing)
        if (nonEmpty == 5 && h == 3 && w == 2)
        {
            ItemId mat = At(0, 0);
            bool leftAxe = mat != ItemId.None && At(0, 1) == mat && At(1, 0) == mat && At(1, 1) == ItemId.Stick && At(2, 1) == ItemId.Stick;
            bool rightAxe = At(0, 1) != ItemId.None && mat == At(0, 1) && At(1, 1) == At(0, 1) && At(1, 0) == ItemId.Stick && At(2, 0) == ItemId.Stick;
            if (leftAxe || rightAxe)
            {
                if (mat == ItemId.Planks) return new ItemStack { Id = ItemId.WoodAxe, Count = 1 };
                if (mat == ItemId.Stone) return new ItemStack { Id = ItemId.StoneAxe, Count = 1 };
                if (mat == ItemId.CopperIngot) return new ItemStack { Id = ItemId.CopperAxe, Count = 1 };
            }
        }

        // 8. 3x3 Hollow Ring of Stone -> 1x Furnace
        if (nonEmpty == 8 && h == 3 && w == 3 && At(1, 1) == ItemId.None)
        {
            bool allStone = true;
            for (int r = 0; r < 3; r++)
            for (int c = 0; c < 3; c++)
                if (!(r == 1 && c == 1) && At(r, c) != ItemId.Stone) allStone = false;

            if (allStone) return new ItemStack { Id = ItemId.Furnace, Count = 1 };
        }

        // 9. 3x3 Hollow Ring of Planks -> 1x Chest
        if (nonEmpty == 8 && h == 3 && w == 3 && At(1, 1) == ItemId.None)
        {
            bool allPlanks = true;
            for (int r = 0; r < 3; r++)
            for (int c = 0; c < 3; c++)
                if (!(r == 1 && c == 1) && At(r, c) != ItemId.Planks) allPlanks = false;

            if (allPlanks) return new ItemStack { Id = ItemId.Chest, Count = 1 };
        }

        return default;
    }

    private void ConsumeCraftIngredients()
    {
        for (int i = 0; i < 9; i++)
        {
            if (CraftGrid[i].Id == ItemId.None) continue;
            CraftGrid[i].Count--;
            if (CraftGrid[i].Count <= 0) CraftGrid[i] = default;
        }
    }

    public void DrawCraftingGUI(Texture2D atlas)
    {
        if (!CraftingOpen) return;

        DrawRectangle(0, 0, 1280, 720, new Color(0, 0, 0, 140));

        Rectangle panel = new(360, 140, 560, 530);
        DrawRectangleRec(panel, new Color(198, 198, 198, 255));
        DrawRectangleLinesEx(panel, 4, new Color(85, 85, 85, 255));

        string title = UsingTable ? "Crafting Table (3x3)" : "Crafting (2x2)";
        DrawText(title, 390, 162, 24, new Color(55, 55, 55, 255));
        DrawText("LMB: Move Stack | RMB: Place 1 | E: Close", 390, 190, 16, new Color(90, 90, 90, 255));

        int gridDim = UsingTable ? 3 : 2;
        int slotSize = 56;
        int gridX = UsingTable ? 410 : 438;
        int gridY = UsingTable ? 230 : 258;
        Vector2 mouse = GetMousePosition();

        for (int r = 0; r < gridDim; r++)
        for (int c = 0; c < gridDim; c++)
        {
            int idx = r * 3 + c;
            Rectangle rect = new(gridX + c * slotSize, gridY + r * slotSize, slotSize - 4, slotSize - 4);
            HandleSlotClick(rect, ref CraftGrid[idx], mouse);
            DrawGuiSlot(rect, CraftGrid[idx], atlas, mouse);
        }

        DrawText("=>", 605, 295, 36, new Color(90, 90, 90, 255));

        ItemStack result = EvaluateRecipe();
        Rectangle outRect = new(685, 282, 64, 64);
        DrawGuiSlot(outRect, result, atlas, mouse);

        if (result.Id != ItemId.None && CheckCollisionPointRec(mouse, outRect) && IsMouseButtonPressed(MouseButton.Left))
        {
            bool canTake = CursorStack.Id == ItemId.None || (CursorStack.Id == result.Id && IsStackable(result.Id));
            if (canTake)
            {
                CursorStack.Id = result.Id;
                CursorStack.Count += result.Count;
                ConsumeCraftIngredients();
            }
        }

        DrawInventorySlots(atlas, mouse);

        if (CursorStack.Id != ItemId.None)
        {
            int tile = GetItemTile(CursorStack.Id);
            Color tint = GetItemTint(CursorStack.Id);
            DrawTexturePro(atlas, new Rectangle(tile * 16f, 0f, 16f, 16f), new Rectangle(mouse.X - 20, mouse.Y - 20, 40, 40), Vector2.Zero, 0f, tint);
            if (CursorStack.Count > 1)
                DrawText(CursorStack.Count.ToString(), (int)mouse.X + 6, (int)mouse.Y + 6, 16, Color.White);
        }
    }

    // The 3x9 inventory and the hotbar, shared by the crafting and furnace screens.
    public void DrawInventorySlots(Texture2D atlas, Vector2 mouse)
    {
        const int slotSize = 56;
        DrawText("Inventory", 390, 405, 18, new Color(55, 55, 55, 255));

        for (int i = 0; i < Inventory.Length; i++)
        {
            Rectangle rect = new(392 + (i % 9) * slotSize, 428 + (i / 9) * slotSize, slotSize - 4, slotSize - 4);
            HandleSlotClick(rect, ref Inventory[i], mouse);
            DrawGuiSlot(rect, Inventory[i], atlas, mouse);
        }

        for (int i = 0; i < Hotbar.Length; i++)
        {
            Rectangle rect = new(392 + i * slotSize, 604, slotSize - 4, slotSize - 4);
            HandleSlotClick(rect, ref Hotbar[i], mouse);
            DrawGuiSlot(rect, Hotbar[i], atlas, mouse);
        }
    }

    public void DrawCursorStack(Texture2D atlas, Vector2 mouse)
    {
        if (CursorStack.Id == ItemId.None) return;

        DrawTexturePro(atlas, new Rectangle(GetItemTile(CursorStack.Id) * 16f, 0f, 16f, 16f), new Rectangle(mouse.X - 20, mouse.Y - 20, 40, 40), Vector2.Zero, 0f, GetItemTint(CursorStack.Id));
        if (CursorStack.Count > 1)
            DrawText(CursorStack.Count.ToString(), (int)mouse.X + 6, (int)mouse.Y + 6, 16, Color.White);
    }

    public void HandleSlotClick(Rectangle rect, ref ItemStack slot, Vector2 mouse)
    {
        if (!CheckCollisionPointRec(mouse, rect)) return;

        if (IsMouseButtonPressed(MouseButton.Left))
        {
            if (CursorStack.Id != ItemId.None && CursorStack.Id == slot.Id && IsStackable(slot.Id))
            {
                slot.Count += CursorStack.Count;
                CursorStack = default;
            }
            else
            {
                (CursorStack, slot) = (slot, CursorStack);
            }
        }
        else if (IsMouseButtonPressed(MouseButton.Right) && CursorStack.Id != ItemId.None)
        {
            if (slot.Id == ItemId.None || (slot.Id == CursorStack.Id && IsStackable(slot.Id)))
            {
                slot.Id = CursorStack.Id;
                slot.Count++;
                CursorStack.Count--;
                if (CursorStack.Count <= 0) CursorStack = default;
            }
        }
    }

    public static void DrawGuiSlot(Rectangle rect, ItemStack stack, Texture2D atlas, Vector2 mouse)
    {
        bool hovered = CheckCollisionPointRec(mouse, rect);
        DrawRectangleRec(rect, hovered ? new Color(165, 165, 165, 255) : new Color(139, 139, 139, 255));
        DrawRectangleLinesEx(rect, 2, new Color(55, 55, 55, 255));

        if (stack.Id != ItemId.None)
        {
            int tile = GetItemTile(stack.Id);
            Color tint = GetItemTint(stack.Id);
            DrawTexturePro(atlas, new Rectangle(tile * 16f, 0f, 16f, 16f), new Rectangle(rect.X + 7, rect.Y + 7, rect.Width - 14, rect.Height - 14), Vector2.Zero, 0f, tint);
            if (stack.Count > 1)
                DrawText(stack.Count.ToString(), (int)(rect.X + rect.Width - 20), (int)(rect.Y + rect.Height - 18), 15, Color.White);

            if (hovered)
                DrawText(GetItemName(stack.Id), (int)mouse.X + 14, (int)mouse.Y - 18, 16, Color.Black);
        }
    }
}
