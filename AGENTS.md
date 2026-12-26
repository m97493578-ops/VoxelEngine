# AGENTS.md — C# VoxelEngine

## Project Overview
A lightweight, dependency-minimal 3D Survival & Creative voxel sandbox written in **C# (.NET 11.0)** using **Raylib-cs 8.1.0**. Designed from scratch with zero external game-engine bloat, targeting 144 FPS rendering, Survival progression (empty starting inventory, tool-tiered mining, crafting), Creative free-flight, infinite multi-chunk terrain (`16×64×16` chunks with oak trees and 3D caves), a dynamic day/night cycle, external `.pck` asset packaging, and binary world persistence (`world.dat`).

## Build & Run Commands
- **Run locally:** `dotnet run`
- **Build check:** `dotnet build`
- **Self-contained release (Windows):** `dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true`
- **Self-contained release (macOS Apple Silicon):** `dotnet publish -c Release -r osx-arm64 --self-contained true -p:PublishSingleFile=true`
- **Self-contained release (Linux):** `dotnet publish -c Release -r linux-x64 --self-contained true -p:PublishSingleFile=true`

## Architecture & File Map
- `VoxelEngine.csproj`: Targets `net11.0` with `Raylib-cs 8.1.0`, `<AllowUnsafeBlocks>true</AllowUnsafeBlocks>` for material map tinting, and automatic copy-to-output rules for `assets.pck`.
- `Program.cs`: Entry point, 144 FPS game loop, dynamic day/night cycle (`0.50` = `12:00` noon, `0.00` = `00:00` midnight + orbiting Sun/Moon + albedo material tinting), block interaction routing, and 2D HUD rendering.
- `PlayerController.cs`: Manages player position, `LastSafePos` solid-ground void respawn, Survival AABB movement/jumping, Creative free-flight (`C` toggle), camera look, and hotbar/scroll input.
- `SurvivalSystem.cs`: Holds the 9-slot Survival hotbar (starts empty), block break timers & tool speed multipliers, block drops, and the `E`-key hand/Crafting Table recipe menu.
- `WorldStorage.cs`: Serializes and deserializes `world.dat` (`VOX1` binary format), saving player state, hotbar stacks, time of day, and only modified chunks (`IsModified`).
- `VoxelWorld.cs`: Manages infinite chunk streaming (`Dictionary<(int X, int Z), VoxelChunk>` with `RenderDistance = 2`), keeps modified chunks loaded in memory, and handles world-space block lookups/edits with cross-chunk border dirty-flagging.
- `VoxelPhysics.cs`: Static physics utilities containing axis-independent AABB collision (`MoveBox`) and Amanatides & Woo DDA voxel raycasting (`Raycast`).
- `VoxelChunk.cs`: `16×64×16` (`Width = 16`, `Height = 64`) chunk voxel array (`byte[,,]`), deterministic rolling hills, 3D underground caves, oak tree generation, and cross-chunk neighbor face-culled mesh generation using safe C# `Span<T>` buffers.
- `AssetPacker.cs`: Packs and loads `textures/atlas.png` directly from `assets.pck` into GPU memory via `LoadImageFromMemory`. If `assets.pck` is missing, it procedurally generates the 256×16 (16-tile) pixel-art atlas and creates `assets.pck` automatically.
- `assets.pck`: External compressed asset archive containing `textures/atlas.png` (16 tiles wide, 16×16 pixels per tile).
- `world.dat`: Local binary save file (gitignored).

## Controls
- **`WASD` + Mouse:** Walk / Look
- **`Space`:** Jump (Survival) / Fly Up (Creative)
- **`Left Shift`:** Fly Down (Creative)
- **`C`:** Toggle Survival / Creative Mode
- **`E`:** Open / Close Crafting Menu (stand within 4 blocks of a placed Crafting Table for tool recipes)
- **`LMB` / `RMB`:** Hold to mine / Click to place block (`6` block reach in Survival, `10` in Creative)
- **`1–9` / Scroll Wheel:** Select hotbar slot (or craft recipe `1–9` while Crafting Menu is open)
- **`T` (Hold):** Fast-forward Day/Night cycle
- **`F5`:** Quick-save world to `world.dat` (also auto-saves on window close)

## Coding Conventions & Constraints
- **No `CLAUDE.md`:** Maintain project instructions exclusively in `AGENTS.md`.
- **Mesh Buffers:** Keep chunk mesh allocations safe using `mesh.VerticesAs<Vector3>()`, `mesh.NormalsAs<Vector3>()`, `mesh.TexCoordsAs<Vector2>()`, and `mesh.ColorsAs<Color>()`. (`unsafe` is used strictly for `material.Maps` color tinting in `UpdateDayNightCycle`).
- **No Heavy Engines or Java/Luau:** Stick strictly to standard C# and `Raylib-cs` APIs.
- **Mesh & Texture Lifecycle:** Always call `UnloadMesh()` before rebuilding a dirty chunk mesh and when unloading far chunks (`IDisposable`), and always call `UnloadTexture()` before `CloseWindow()`.
- **Physics Stability:** Clamp frame delta time (`MathF.Min(GetFrameTime(), 0.05f)`), resolve AABB collisions independently per axis (`X`, `Z`, `Y`) via `VoxelPhysics.MoveBox()`, and update `LastSafePos` whenever grounded on a solid block.

## Item & Block ID Registry (`ItemId`)
- `0`: Air / None
- `1`: Grass (Top: tile `0`, Bottom: tile `2`, Sides: tile `1`; drops Dirt)
- `2`: Stone (tile `3`; requires Wooden/Stone Pickaxe to drop)
- `3`: Wood Planks (tile `4`; crafted from `1x Oak Log` -> `4x Wood Planks`)
- `4`: Sand (tile `5`)
- `5`: Copper (tile `6`; requires Wooden/Stone Pickaxe to drop)
- `6`: Dirt (tile `2`)
- `7`: Oak Log (tile `7`)
- `8`: Oak Leaves (tile `8`; drops nothing)
- `9`: Crafting Table (Top: tile `9`, Sides: tile `4`; crafted from `4x Wood Planks`)
- `10`: Stick (tile `10`; crafted from `2x Wood Planks` -> `4x Sticks`)
- `11`: Wooden Pickaxe (tile `11`; requires Crafting Table: `3x Planks + 2x Sticks`)
- `12`: Wooden Axe (tile `12`; requires Crafting Table: `3x Planks + 2x Sticks`)
- `13`: Wooden Sword (tile `13`; requires Crafting Table: `2x Planks + 1x Stick`)
- `14`: Stone Pickaxe (tile `14`; requires Crafting Table: `3x Stone + 2x Sticks`)
- `15`: Stone Axe (tile `15`; requires Crafting Table: `3x Stone + 2x Sticks`)
- `16`: Stone Sword (tile `13` tinted gray; requires Crafting Table: `2x Stone + 1x Stick`)

## Planned Features (Deferred)
- **Debug World & Mobs:** Re-introduce passive cow entities (`// Cows will be back later` in `VoxelWorld.cs`) inside a fenced Debug World alongside Mr. Cow's memorial monument (`12/25/26 - 12/25/26`).
