using System.Numerics;
using Raylib_cs;
using static Raylib_cs.Raylib;

namespace VoxelEngine;

public class PlayerController
{
    public Vector3 Pos = new(8f, 26f, 8f);
    public Vector3 LastSafePos = new(8f, 26f, 8f);
    public Vector3 Vel = Vector3.Zero;
    public bool IsGrounded = false;
    public bool IsCreative = false;
    public bool CheatsEnabled = false;
    public float Yaw = 0f;
    public float Pitch = 0f;
    public byte CreativeBlock = 1;

    private const float Width = 0.6f;
    private const float Height = 1.8f;
    private const float EyeHeight = 1.62f;
    private const float MoveSpeed = 6.0f;
    private const float CreativeSpeed = 14.0f;
    private const float JumpForce = 8.5f;
    private const float Gravity = 24.0f;

    public void Update(float dt, VoxelWorld world, SurvivalSystem survival, ref Camera3D camera)
    {
        for (int i = 0; i < 9; i++)
        {
            if (IsKeyPressed(KeyboardKey.One + i))
            {
                if (IsCreative) CreativeBlock = (byte)(i + 1);
                else survival.SelectedSlot = i;
            }
        }

        float wheel = GetMouseWheelMove();
        if (wheel != 0)
        {
            int dir = wheel > 0 ? -1 : 1;
            if (IsCreative) CreativeBlock = (byte)(((CreativeBlock - 1 + dir + 9) % 9) + 1);
            else survival.SelectedSlot = (survival.SelectedSlot + dir + 9) % 9;
        }

        Vector2 mouseDelta = GetMouseDelta();
        Yaw += mouseDelta.X * 0.0025f;
        Pitch = Math.Clamp(Pitch - mouseDelta.Y * 0.0025f, -1.55f, 1.55f);

        Vector3 forwardFlat = new(MathF.Cos(Yaw), 0f, MathF.Sin(Yaw));
        Vector3 rightFlat = new(-MathF.Sin(Yaw), 0f, MathF.Cos(Yaw));

        Vector3 wishDir = Vector3.Zero;
        if (IsKeyDown(KeyboardKey.W)) wishDir += forwardFlat;
        if (IsKeyDown(KeyboardKey.S)) wishDir -= forwardFlat;
        if (IsKeyDown(KeyboardKey.D)) wishDir += rightFlat;
        if (IsKeyDown(KeyboardKey.A)) wishDir -= rightFlat;
        if (wishDir.LengthSquared() > 0) wishDir = Vector3.Normalize(wishDir);

        if (IsCreative)
        {
            float vertical = (IsKeyDown(KeyboardKey.Space) ? 1f : 0f) - (IsKeyDown(KeyboardKey.LeftShift) ? 1f : 0f);
            Pos += (wishDir + new Vector3(0, vertical, 0)) * CreativeSpeed * dt;
        }
        else
        {
            Vel.X = wishDir.X * MoveSpeed;
            Vel.Z = wishDir.Z * MoveSpeed;

            if (IsGrounded && IsKeyDown(KeyboardKey.Space))
            {
                Vel.Y = JumpForce;
                IsGrounded = false;
            }
            Vel.Y -= Gravity * dt;

            VoxelPhysics.MoveBox(world.IsSolid, ref Pos, Width, Height, new Vector3(Vel.X * dt, 0, 0));
            VoxelPhysics.MoveBox(world.IsSolid, ref Pos, Width, Height, new Vector3(0, 0, Vel.Z * dt));

            IsGrounded = false;
            if (VoxelPhysics.MoveBox(world.IsSolid, ref Pos, Width, Height, new Vector3(0, Vel.Y * dt, 0)))
            {
                if (Vel.Y < 0)
                {
                    IsGrounded = true;
                    int bx = (int)MathF.Floor(Pos.X);
                    int by = (int)MathF.Floor(Pos.Y - 0.1f);
                    int bz = (int)MathF.Floor(Pos.Z);
                    if (world.IsSolid(bx, by, bz))
                        LastSafePos = new Vector3(bx + 0.5f, by + 1.05f, bz + 0.5f);
                }
                Vel.Y = 0;
            }

            if (Pos.Y < -15f)
            {
                Pos = LastSafePos;
                Vel = Vector3.Zero;
            }
        }

        Vector3 lookDir = new(MathF.Cos(Pitch) * MathF.Cos(Yaw), MathF.Sin(Pitch), MathF.Cos(Pitch) * MathF.Sin(Yaw));
        camera.Position = Pos + new Vector3(0f, EyeHeight, 0f);
        camera.Target = camera.Position + lookDir;
    }

    public void SetCreative(bool creative)
    {
        if (IsCreative == creative) return;
        IsCreative = creative;
        Vel = Vector3.Zero;
        IsGrounded = false;
    }

    public void DisableCheats()
    {
        CheatsEnabled = false;
        SetCreative(false);
    }

    public bool IntersectsBlock(int bx, int by, int bz)
    {
        float halfW = Width / 2f;
        return Pos.X + halfW > bx && Pos.X - halfW < bx + 1f &&
               Pos.Y + Height > by && Pos.Y < by + 1f &&
               Pos.Z + halfW > bz && Pos.Z - halfW < bz + 1f;
    }
}
