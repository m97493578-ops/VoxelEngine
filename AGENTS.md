# AGENTS.md — C# VoxelEngine

## Project Overview
A lightweight, dependency-minimal 3D Survival & Creative voxel sandbox written in **C# (.NET 11.0)** using **Raylib-cs 8.1.0**, compiling to both **native desktop binaries** (Windows, macOS, Linux) and **WebAssembly (`browser-wasm`)**. Designed from scratch with zero external game-engine bloat, targeting 144 FPS rendering, Survival progression (empty starting inventory, tool-tiered mining, interactive 2×2 & 3×3 drag-and-drop crafting, Furnace smelting), Creative free-flight, infinite multi-chunk terrain (`16×64×16` chunks with oak trees, 3D caves, and underground Copper Ore veins), a dynamic day/night cycle, flood-fill voxel torch & furnace lighting, external `.pck` / embedded asset packaging, and binary world persistence (`world.dat` on desktop, `localStorage` in WASM).

## Build & Run Commands
- **Run locally (Desktop):** `dotnet run --project VoxelEngine.csproj`
- **Build check (Desktop):** `dotnet build VoxelEngine.csproj`
- **Self-contained release (Windows):** `dotnet publish VoxelEngine.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true`
- **Self-contained release (macOS Apple Silicon):** `dotnet publish VoxelEngine.csproj -c Release -r osx-arm64 --self-contained true -p:PublishSingleFile=true`
- **Self-contained release (Linux):** `dotnet publish VoxelEngine.csproj -c Release -r linux-x64 --self-contained true -p:PublishSingleFile=true`
- **Publish WebAssembly (WASM):** `dotnet publish VoxelEngine.Wasm.csproj -c Release -o dist-wasm`
- **Serve WASM locally:** `dotnet serve -d dist-wasm\wwwroot -p 8080`

## Architecture & File Map
- `VoxelEngine.csproj`: Native desktop project targeting `net11.0` with `Raylib-cs 8.1.0`, `<AllowUnsafeBlocks>true</AllowUnsafeBlocks>`, and copy-to-output rules for `assets.pck`.
- `VoxelEngine.Wasm.csproj`: WebAssembly (`browser-wasm`) project defining `BROWSER`, embedding `assets.pck` as a manifest resource, and configuring `<WasmMainJSPath>website\main.js</WasmMainJSPath>`.
- `Program.cs`: Entry point, 144 FPS game loop (blocking loop on desktop; `[JSExport]` `InitGame` / `UpdateFrame` / `SaveGame` driven by `requestAnimationFrame` in WASM), dynamic day/night cycle (`0.50` = `12:00` noon, `0.00` = `00:00` midnight + orbiting Sun/Moon), block interaction routing, and 2D HUD rendering.
- `PlayerController.cs`: Manages player position, `LastSafePos` solid-ground void respawn, Survival AABB movement/jumping, Creative free-flight (`/gamemode`), camera look, and hotbar/scroll input.
- `SurvivalSystem_a.cs`: Partial class containing `ItemId` & `ItemStack` definitions, the 9-slot hotbar and 27-slot inventory (start empty), block break durations, tool speed multipliers, and block drops.
- `SurvivalSystem_b.cs`: Partial class handling shaped/shapeless recipe evaluation (`EvaluateRecipe`) and the interactive 2×2 / 3×3 drag-and-drop Minecraft-style crafting GUI (`DrawCraftingGUI`).
- `FurnaceSystem.cs`: Manages active world furnaces (`Dictionary<(int x, int y, int z), FurnaceState>`), wood fuel burn durations, smelting progress (`Copper Ore -> Copper Ingot`), radius-13 lighting triggers, and the interactive Furnace GUI.
- `ChestSystem.cs`: 27-slot chest storage and GUI (crafted from a ring of 8 planks; must be emptied before it can be broken).
- `WorldStorage.cs`: Serializes and deserializes world state in `VOX2` binary format (`world.dat` on desktop; Base64 `localStorage` via `[JSImport]` in WASM), saving player state, hotbar and inventory stacks, time of day, modified chunks (`IsModified`), and active furnace states (including which way each furnace faces).
- `VoxelWorld.cs`: Manages infinite chunk streaming (`Dictionary<(int X, int Z), VoxelChunk>` with `RenderDistance = 2`), keeps modified chunks loaded in memory, propagates flood-fill light from torches (`15`) and lit furnaces (`13`), and handles world-space block lookups/edits.
- `VoxelPhysics.cs`: Static physics utilities containing axis-independent AABB collision (`MoveBox`) and Amanatides & Woo DDA voxel raycasting (`Raycast`).
- `VoxelChunk_a.cs`: Partial class holding the `16×64×16` (`Width = 16`, `Height = 64`) block, sky-light, and torch-light arrays, deterministic rolling hills, 3D underground caves, Copper Ore veins, oak tree generation, and raw serialization.
- `VoxelChunk_b.cs`: Partial class handling cross-chunk neighbor face-culled mesh generation (combining sky + torch/furnace brightness), lit/unlit furnace face textures, 3D torch post geometry, and GPU rendering using safe C# `Span<T>` buffers.
- `AssetPacker.cs`: Packs and loads `textures/atlas.png` (23 tiles wide, 16×16 pixels per tile) from `assets.pck` (or embedded assembly stream / in-memory fallback in `BROWSER` builds).
- `website/index.html` & `website/main.js`: Browser canvas host, pointer-lock handler, `localStorage` persistence bridge, and `requestAnimationFrame` driver for WASM builds.
- `.github/workflows/deploy-pages.yml`: GitHub Actions workflow that builds `VoxelEngine.Wasm.csproj`, copies `website/` assets into `dist-wasm/wwwroot/`, and deploys to GitHub Pages.
- `assets.pck`: External compressed asset archive containing `textures/atlas.png` (23 tiles wide, 16×16 pixels per tile).
- `world.dat`: Local binary save file (gitignored).

## Controls
- **`WASD` + Mouse:** Walk / Look (click canvas to lock pointer in WASM)
- **`Space`:** Jump (Survival) / Fly Up (Creative)
- **`Left Shift`:** Fly Down (Creative)
- **`Enter` / `/`:** Open chat: `/help`, `/cheats on|off`, `/gamemode <creative|survival>`, `/time set <sunrise|day|noon|sunset|night|midnight>` (gamemode and time need cheats)
- **`E`:** Open / Close 2×2 Hand Crafting GUI or Furnace GUI (automatically returns leftover grid/cursor items to the hotbar or inventory on close)
- **`RMB` on Crafting Table / Furnace:** Open 3×3 Crafting Table GUI or Furnace Smelting GUI
- **`LMB` / `RMB` (In GUI):** Move/swap full stack (`LMB`) or place 1 item at a time (`RMB`)
- **`LMB` / `RMB` (In World):** Hold to mine / Click to place block (`6` block reach in Survival, `10` in Creative)
- **`1–9` / Scroll Wheel:** Select hotbar slot
- **`F5`:** Quick-save world (`world.dat` on desktop / `localStorage` in WASM; also auto-saves on close/unload)

## Coding Conventions & Constraints
- **No `CLAUDE.md`:** Maintain project instructions exclusively in `AGENTS.md`.
- **Keep Files Modular:** Split large classes cleanly with C# `partial` files (`_a.cs` / `_b.cs`) when needed.
- **Mesh Buffers:** Keep chunk mesh allocations safe using `mesh.VerticesAs<Vector3>()`, `mesh.NormalsAs<Vector3>()`, `mesh.TexCoordsAs<Vector2>()`, and `mesh.ColorsAs<Color>()`.
- **No Heavy Engines or Java/Luau:** Stick strictly to standard C# and `Raylib-cs` APIs.
- **Mesh & Texture Lifecycle:** Always call `UnloadMesh()` before rebuilding a dirty chunk mesh and when unloading far chunks (`IDisposable`), and always call `UnloadTexture()` before `CloseWindow()`.

## Item & Block ID Registry (`ItemId`)
- `0`: Air / None
- `1`: Grass (Top: tile `0`, Bottom: tile `2`, Sides: tile `1`; drops Dirt)
- `2`: Stone (tile `3`; requires Wooden/Stone/Copper Pickaxe to drop)
- `3`: Wood Planks (tile `4`; `1x Oak Log` -> `4x Wood Planks`)
- `4`: Sand (tile `5`)
- `5`: Copper Ore (tile `6`; spawns in underground stone veins; requires Pickaxe to drop)
- `6`: Dirt (tile `2`)
- `7`: Oak Log (tile `7`)
- `8`: Oak Leaves (tile `8`; drops nothing)
- `9`: Crafting Table (Top: tile `9`, Sides: tile `4`; `2x2 Wood Planks` -> `1x Crafting Table`)
- `10`: Stick (tile `10`; `2x1 vertical Wood Planks` -> `4x Sticks`)
- `11`: Wooden Pickaxe (tile `11`; 3×3 grid: `3x Planks + 2x Sticks`)
- `12`: Wooden Axe (tile `12`; 3×3 grid: `3x Planks + 2x Sticks`)
- `13`: Wooden Sword (tile `13`; 3×3 grid: `2x Planks + 1x Stick`)
- `14`: Stone Pickaxe (tile `14`; 3×3 grid: `3x Stone + 2x Sticks`)
- `15`: Stone Axe (tile `15`; 3×3 grid: `3x Stone + 2x Sticks`)
- `16`: Stone Sword (tile `13` tinted gray; 3×3 grid: `2x Stone + 1x Stick`)
- `17`: Torch (tile `16`; `1x Planks` over `1x Stick` -> `4x Torches`; emits radius-15 warm light)
- `18`: Copper Ingot (tile `17`; smelted in Furnace from `1x Copper Ore` + fuel)
- `19`: Copper Pickaxe (tile `18`; 3×3 grid: `3x Copper Ingots + 2x Sticks`)
- `20`: Copper Axe (tile `19`; 3×3 grid: `3x Copper Ingots + 2x Sticks`)
- `21`: Copper Sword (tile `13` tinted copper; 3×3 grid: `2x Copper Ingots + 1x Stick`)
- `22`: Furnace (Front unlit: tile `20`, Front lit: tile `22`, Sides/Top: tile `21`; 3×3 hollow ring of `8x Stone`; emits radius-13 warm light while burning)

## Planned Features (Deferred)
- **Directional Block Placement:** Orient Furnaces (and Crafting Tables) toward the player on placement.
- **Annual Christmas Easter Egg & Debug World:** Spawn **Mr. Cow** (`12/25/26 - 12/25/26`) annually on December 25th (`DateTime.Now.Month == 12 && DateTime.Now.Day == 25`) and inside a `--debug` test world with cliff-avoidance AI and his stone/copper memorial monument.
