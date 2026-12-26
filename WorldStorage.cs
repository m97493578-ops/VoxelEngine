using System.Numerics;

namespace VoxelEngine;

public static class WorldStorage
{
    private const string SaveFile = "world.dat";
    private const uint MagicHeader = 0x564F5831; // "VOX1"

    public static void Save(VoxelWorld world, PlayerController player, SurvivalSystem survival, float timeOfDay)
    {
        using var fs = File.Create(SaveFile);
        using var bw = new BinaryWriter(fs);

        bw.Write(MagicHeader);
        bw.Write(player.Pos.X);
        bw.Write(player.Pos.Y);
        bw.Write(player.Pos.Z);
        bw.Write(player.Yaw);
        bw.Write(player.Pitch);
        bw.Write(player.IsCreative);
        bw.Write(timeOfDay);

        // Save 9-slot Survival Hotbar
        for (int i = 0; i < 9; i++)
        {
            bw.Write((byte)survival.Hotbar[i].Id);
            bw.Write(survival.Hotbar[i].Count);
        }

        // Only save chunks where blocks were actually placed/broken
        var modifiedChunks = world.GetModifiedChunks().ToList();
        bw.Write(modifiedChunks.Count);

        foreach (var chunk in modifiedChunks)
        {
            bw.Write(chunk.ChunkX);
            bw.Write(chunk.ChunkZ);
            bw.Write(chunk.GetRawBlocks());
        }
    }

    public static bool TryLoad(VoxelWorld world, PlayerController player, SurvivalSystem survival, ref float timeOfDay)
    {
        if (!File.Exists(SaveFile)) return false;

        using var fs = File.OpenRead(SaveFile);
        using var br = new BinaryReader(fs);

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

        return true;
    }
}
