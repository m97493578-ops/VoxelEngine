using System.Numerics;
#if BROWSER
using System.Runtime.InteropServices.JavaScript;
#endif

namespace VoxelEngine;

public static partial class WorldStorage
{
    private const string SaveFile = "world.dat";
    private const uint MagicHeader = 0x564F5832; // "VOX2"

#if BROWSER
    [JSImport("saveWorldBase64", "main.js")]
    private static partial void SaveWorldBase64(string base64);

    [JSImport("loadWorldBase64", "main.js")]
    private static partial string LoadWorldBase64();
#endif

    public static void Save(VoxelWorld world, PlayerController player, SurvivalSystem survival, FurnaceSystem furnaces, ChestSystem chests, float timeOfDay)
    {
        using var ms = new MemoryStream();
        using (var bw = new BinaryWriter(ms))
        {
            bw.Write(MagicHeader);
            bw.Write(player.Pos.X);
            bw.Write(player.Pos.Y);
            bw.Write(player.Pos.Z);
            bw.Write(player.Yaw);
            bw.Write(player.Pitch);
            bw.Write(player.IsCreative);
            bw.Write(timeOfDay);

            for (int i = 0; i < 9; i++)
            {
                bw.Write((byte)survival.Hotbar[i].Id);
                bw.Write(survival.Hotbar[i].Count);
            }

            var modifiedChunks = world.GetModifiedChunks().ToList();
            bw.Write(modifiedChunks.Count);

            foreach (var chunk in modifiedChunks)
            {
                bw.Write(chunk.ChunkX);
                bw.Write(chunk.ChunkZ);
                bw.Write(chunk.GetRawBlocks());
            }

            bw.Write(furnaces.AllFurnaces.Count);
            foreach (var (pos, state) in furnaces.AllFurnaces)
            {
                bw.Write(pos.x);
                bw.Write(pos.y);
                bw.Write(pos.z);

                bw.Write((byte)state.Input.Id);
                bw.Write(state.Input.Count);
                bw.Write((byte)state.Fuel.Id);
                bw.Write(state.Fuel.Count);
                bw.Write((byte)state.Output.Id);
                bw.Write(state.Output.Count);

                bw.Write(state.BurnTimeRemaining);
                bw.Write(state.BurnTimeTotal);
                bw.Write(state.CookProgress);
            }

            bw.Write(player.CheatsEnabled);

            foreach (var stack in survival.Inventory)
            {
                bw.Write((byte)stack.Id);
                bw.Write(stack.Count);
            }

            // Same order as the furnace records above.
            foreach (var state in furnaces.AllFurnaces.Values)
                bw.Write(state.Facing);

            bw.Write(chests.AllChests.Count);
            foreach (var (pos, chest) in chests.AllChests)
            {
                bw.Write(pos.x);
                bw.Write(pos.y);
                bw.Write(pos.z);
                bw.Write(chest.Facing);
                foreach (var stack in chest.Slots)
                {
                    bw.Write((byte)stack.Id);
                    bw.Write(stack.Count);
                }
            }
        }

        byte[] bytes = ms.ToArray();
#if BROWSER
        SaveWorldBase64(Convert.ToBase64String(bytes));
#else
        File.WriteAllBytes(SaveFile, bytes);
#endif
    }

    public static bool TryLoad(VoxelWorld world, PlayerController player, SurvivalSystem survival, FurnaceSystem furnaces, ChestSystem chests, ref float timeOfDay)
    {
#if BROWSER
        string b64 = LoadWorldBase64();
        if (string.IsNullOrEmpty(b64)) return false;
        byte[] raw = Convert.FromBase64String(b64);
        using var ms = new MemoryStream(raw);
#else
        if (!File.Exists(SaveFile)) return false;
        using var ms = File.OpenRead(SaveFile);
#endif
        using var br = new BinaryReader(ms);

        if (br.ReadUInt32() != MagicHeader) return false;

        player.Pos = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
        player.LastSafePos = player.Pos;
        player.Yaw = br.ReadSingle();
        player.Pitch = br.ReadSingle();
        player.IsCreative = br.ReadBoolean();
        timeOfDay = br.ReadSingle();

        for (int i = 0; i < 9; i++)
        {
            survival.Hotbar[i] = new ItemStack
            {
                Id = (ItemId)br.ReadByte(),
                Count = br.ReadInt32()
            };
        }

        int chunkCount = br.ReadInt32();
        int bytesPerChunk = VoxelChunk.Width * VoxelChunk.Height * VoxelChunk.Width;

        for (int i = 0; i < chunkCount; i++)
        {
            int cx = br.ReadInt32();
            int cz = br.ReadInt32();
            byte[] data = br.ReadBytes(bytesPerChunk);
            world.LoadSavedChunk(cx, cz, data);
        }

        furnaces.Clear();
        var loadedFurnaces = new List<FurnaceState>();
        if (ms.Position < ms.Length)
        {
            int furnaceCount = br.ReadInt32();
            for (int i = 0; i < furnaceCount; i++)
            {
                int fx = br.ReadInt32();
                int fy = br.ReadInt32();
                int fz = br.ReadInt32();

                var state = new FurnaceState
                {
                    Input = new ItemStack { Id = (ItemId)br.ReadByte(), Count = br.ReadInt32() },
                    Fuel = new ItemStack { Id = (ItemId)br.ReadByte(), Count = br.ReadInt32() },
                    Output = new ItemStack { Id = (ItemId)br.ReadByte(), Count = br.ReadInt32() },
                    BurnTimeRemaining = br.ReadSingle(),
                    BurnTimeTotal = br.ReadSingle(),
                    CookProgress = br.ReadSingle()
                };
                furnaces.SetFurnaceState(fx, fy, fz, state);
                loadedFurnaces.Add(state);
            }
        }

        // Older saves end before this flag, so they load with cheats off.
        player.CheatsEnabled = ms.Position < ms.Length && br.ReadBoolean();
        if (!player.CheatsEnabled) player.DisableCheats();

        // Older saves have no inventory, so it starts empty.
        Array.Clear(survival.Inventory);
        if (ms.Position < ms.Length)
        {
            for (int i = 0; i < survival.Inventory.Length; i++)
                survival.Inventory[i] = new ItemStack { Id = (ItemId)br.ReadByte(), Count = br.ReadInt32() };
        }

        // Older saves have no facing, so those furnaces keep the default.
        foreach (var state in loadedFurnaces)
            if (ms.Position < ms.Length) state.Facing = br.ReadByte();

        chests.Clear();
        if (ms.Position < ms.Length)
        {
            int chestCount = br.ReadInt32();
            for (int i = 0; i < chestCount; i++)
            {
                var chest = chests.GetOrCreate(br.ReadInt32(), br.ReadInt32(), br.ReadInt32());
                chest.Facing = br.ReadByte();
                for (int s = 0; s < chest.Slots.Length; s++)
                    chest.Slots[s] = new ItemStack { Id = (ItemId)br.ReadByte(), Count = br.ReadInt32() };
            }
        }

        return true;
    }
}
