# AGENTS.md — C# VoxelEngine

## Project Overview
A lightweight, dependency-minimal 3D voxel sandbox and mechanical contraption game written in **C# (.NET 8/10)** using **Raylib-cs**. Designed from scratch with zero external game-engine bloat, targeting 144 FPS rendering, Survival physics, infinite multi-chunk terrain, passive mobs, and Create-style rotating/moving voxel sub-grids.

## Build & Run Commands
- **Run locally:** `dotnet run`
- **Build check:** `dotnet build`
- **Self-contained release (Windows):** `dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true`
- **Self-contained release (macOS Apple Silicon):** `dotnet publish -c Release -r osx-arm64 --self-contained true -p:PublishSingleFile=true`
- **Self-contained release (Linux):** `dotnet publish -c Release -r linux-x64 --self-contained true -p:PublishSingleFile=true`

## Architecture & File Map
- `Program.cs`: Entry point, 144 FPS game loop, Survival player camera/input controller, hotbar selection (`1–6` + scroll), and 2D HUD rendering.
- `VoxelWorld.cs`: Manages infinite chunk streaming (`Dictionary<(int X, int Z), VoxelChunk>` with `RenderDistance = 2`), world-space block lookups/edits with border dirty-flagging, axis-independent AABB collision (`MoveBox`), Amanatides & Woo DDA raycasting, and `Cow` entity AI + rendering.
- `VoxelChunk.cs`: 16×16×16 chunk voxel array (`byte[,,]`), world-offset mesh generation with cross-chunk neighbor face culling using safe C# `Span<T>` buffers, and procedural 128×16 `atlas.png` texture generation.
- `atlas.png`: Auto-generated 16×16-per-tile pixel-art texture strip (8 tiles wide). If deleted, `VoxelChunk.LoadOrGenerateAtlas()` regenerates it automatically.

## Coding Conventions & Constraints
- **No `unsafe` Code:** Keep all mesh allocations safe using `mesh.VerticesAs<Vector3>()`, `mesh.NormalsAs<Vector3>()`, `mesh.TexCoordsAs<Vector2>()`, and `mesh.ColorsAs<Color>()`.
- **No Heavy Engines or Java/Luau:** Stick strictly to standard C# and `Raylib-cs` APIs.
- **Mesh & Texture Lifecycle:** Always call `UnloadMesh()` before rebuilding a dirty chunk mesh and when unloading far chunks (`IDisposable`), and always call `UnloadTexture()` before `CloseWindow()`.
- **Coordinate & Winding Order:** Counter-clockwise quad winding (`{ 0, 1, 2, 0, 2, 3 }`) with `TextureFilter.Point` for crisp nearest-neighbor pixel art.
- **Physics Stability:** Clamp frame delta time (`MathF.Min(GetFrameTime(), 0.05f)`) and resolve AABB collisions independently per axis (`X`, `Z`, `Y`) via `VoxelWorld.MoveBox()` to allow smooth wall sliding and 1-block auto-jumping for mobs.

## Block ID Registry
- `0`: Air
- `1`: Grass (Top: tile `0`, Bottom: tile `2`, Sides: tile `1`)
- `2`: Stone (tile `3`)
- `3`: Wood Planks (tile `4`)
- `4`: Sand (tile `5`)
- `5`: Copper (tile `6`)
- `6`: Dirt (tile `2`)

## Planned Architecture (Keep Compatible)
- **Create-Style Contraptions:** Represent rotating gears, windmills, and moving contraptions as separate `VoxelChunk` sub-grids rendered with custom `Matrix4x4` transforms rather than snapping to the world grid.
- **Cow Interactions:** Extend `Cow` entities in `VoxelWorld.cs` with right-click milking into Milk Buckets.
