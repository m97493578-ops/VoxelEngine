# AGENTS.md — C# VoxelEngine

## Project Overview
A lightweight, dependency-minimal 3D Survival & Creative voxel sandbox written in **C# (.NET 11.0)** using **Raylib-cs 8.1.0**. Designed from scratch with zero external game-engine bloat, targeting 144 FPS rendering, Survival AABB physics, Creative free-flight, infinite multi-chunk terrain (`16×64×16` chunks), a dynamic day/night cycle, and external `.pck` asset packaging.

## Build & Run Commands
- **Run locally:** `dotnet run`
- **Build check:** `dotnet build`
- **Self-contained release (Windows):** `dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true`
- **Self-contained release (macOS Apple Silicon):** `dotnet publish -c Release -r osx-arm64 --self-contained true -p:PublishSingleFile=true`
- **Self-contained release (Linux):** `dotnet publish -c Release -r linux-x64 --self-contained true -p:PublishSingleFile=true`

## Architecture & File Map
- `VoxelEngine.csproj`: Targets `net11.0` with `Raylib-cs 8.1.0`, `<AllowUnsafeBlocks>true</AllowUnsafeBlocks>` for material map tinting, and automatic copy-to-output rules for `assets.pck`.
- `Program.cs`: Entry point, 144 FPS game loop, dynamic day/night cycle (`timeOfDay` + orbiting Sun/Moon + albedo material tinting), Survival & Creative mode player controller (`C` toggle, `lastSafePos` void respawn), hotbar selection (`1–6` + scroll), and 2D HUD rendering.
- `VoxelWorld.cs`: Manages infinite chunk streaming (`Dictionary<(int X, int Z), VoxelChunk>` with `RenderDistance = 2`) and world-space block lookups/edits with cross-chunk border dirty-flagging.
- `VoxelPhysics.cs`: Static physics utilities containing axis-independent AABB collision (`MoveBox`) and Amanatides & Woo DDA voxel raycasting (`Raycast`).
- `VoxelChunk.cs`: `16×64×16` (`Width = 16`, `Height = 64`) chunk voxel array (`byte[,,]`) and world-offset mesh generation with cross-chunk neighbor face culling using safe C# `Span<T>` buffers.
- `AssetPacker.cs`: Packs and loads `textures/atlas.png` directly from `assets.pck` into GPU memory via `LoadImageFromMemory`. If `assets.pck` is missing, it procedurally generates the 128×16 pixel-art atlas and creates `assets.pck` automatically.
- `assets.pck`: External compressed asset archive containing `textures/atlas.png` (8 tiles wide, 16×16 pixels per tile).

## Controls
- **`WASD` + Mouse:** Walk / Look
- **`Space`:** Jump (Survival) / Fly Up (Creative)
- **`Left Shift`:** Fly Down (Creative)
- **`C`:** Toggle Survival / Creative Mode
- **`LMB` / `RMB`:** Break / Place block (`6` block reach in Survival, `10` in Creative)
- **`1–6` / Scroll Wheel:** Select block in hotbar
- **`T` (Hold):** Fast-forward Day/Night cycle

## Coding Conventions & Constraints
- **Mesh Buffers:** Keep chunk mesh allocations safe using `mesh.VerticesAs<Vector3>()`, `mesh.NormalsAs<Vector3>()`, `mesh.TexCoordsAs<Vector2>()`, and `mesh.ColorsAs<Color>()`. (`unsafe` is used strictly for `material.Maps` color tinting in `UpdateDayNightCycle`).
- **No Heavy Engines or Java/Luau:** Stick strictly to standard C# and `Raylib-cs` APIs.
- **Mesh & Texture Lifecycle:** Always call `UnloadMesh()` before rebuilding a dirty chunk mesh and when unloading far chunks (`IDisposable`), and always call `UnloadTexture()` before `CloseWindow()`.
- **Coordinate & Winding Order:** Counter-clockwise quad winding (`{ 0, 1, 2, 0, 2, 3 }`) with `TextureFilter.Point` for crisp nearest-neighbor pixel art.
- **Physics Stability:** Clamp frame delta time (`MathF.Min(GetFrameTime(), 0.05f)`), resolve AABB collisions independently per axis (`X`, `Z`, `Y`) via `VoxelPhysics.MoveBox()`, and update `lastSafePos` whenever grounded on a solid block.

## Block ID Registry
- `0`: Air
- `1`: Grass (Top: tile `0`, Bottom: tile `2`, Sides: tile `1`)
- `2`: Stone (tile `3`)
- `3`: Wood Planks (tile `4`)
- `4`: Sand (tile `5`)
- `5`: Copper (tile `6`)
- `6`: Dirt (tile `2`)

## Planned Features (Deferred)
- **Debug World & Mobs:** Re-introduce passive cow entities (`// Cows will be back later` in `VoxelWorld.cs`) inside a fenced Debug World alongside Mr. Cow's memorial monument (`12/25/26 - 12/25/26`).
