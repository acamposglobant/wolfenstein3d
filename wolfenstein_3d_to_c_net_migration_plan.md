# Migration Plan: Wolfenstein 3D (`C:\projects\wolf3d`) to C# (.NET)

## 1. Executive Summary & Architectural Assessment

### Source Codebase Profile (`C:\projects\wolf3d\WOLFSRC`)
* **Language & Toolchain:** 16-bit Real-Mode C (Borland C++ 3.0) with inline and standalone x86 assembly (`.ASM`).
* **Memory Model:** Segmented `far` pointers, custom DOS memory manager (`ID_MM.C`), and disk/EMS/XMS asset caching (`ID_CA.C`).
* **Hardware Assumptions:** Direct VGA Mode X (`0x13` / unchained planar) register manipulation (`ID_VL.C`), DOS BIOS/keyboard interrupts (`ID_IN.C`), and direct port I/O for PC Speaker, AdLib (OPL2), and Sound Blaster (`ID_SD.C`).
* **Engine Architecture:** Deterministic fixed-timestep game loop (`70 Hz` tic rate), 64×64 grid-based fixed-point raycaster (`WL_DRAW.C`), and state-machine-driven actors (`WL_ACT1.C`, `WL_ACT2.C`).

### Target C# (.NET 8 / .NET 9) Architecture
C# allows a **Pragmatic Iterative Port**: we can preserve the exact data structures, deterministic `16.16` fixed-point math, and state machines of the original engine to achieve a playable build quickly, while cleanly isolating hardware dependencies behind modern .NET interfaces:

1. **Zero-Allocation Hot Paths:** Pre-allocate the `320×200` indexed framebuffer, actor pool (`objlist`), and lookup tables at startup; use `Span<T>` and `stackalloc` in the raycaster so the garbage collector never triggers mid-frame.
2. **Thin Platform Abstraction (`Wolf3D.Platform`):** Replace id Software's `ID_*` DOS subsystems using **MonoGame** (recommended for rapid cross-platform windowing, texture streaming, input, and audio) or **Silk.NET.SDL** (for direct C-style SDL2/SDL3 bindings).
3. **Encapsulated Engine Context:** Group C globals (`gamestate`, `player`, `actorat`, `tilemap`) into structured C# classes (`GameSession`, `LevelWorld`, `RenderContext`) so multiple levels, demo playback, and save states reset cleanly without hidden global side effects.

---

## 2. Recommended .NET Solution Layout

Organize the target project (e.g., `C:\projects\wolf3d-cs`) as a multi-project `.sln` separating pure engine simulation from platform rendering/audio:

```text
C:\projects\wolf3d-cs\
├── Wolf3D.sln                  # Visual Studio / Rider / dotnet CLI solution
├── assets\                     # User-supplied .WL6 / .WL1 data files (gitignored)
└── src\
    ├── Wolf3D.Core\            # Fixed-point math, trig tables, constants, RNG (WL_DEF.H)
    ├── Wolf3D.Assets\          # Binary parsers for MAPHEAD/GAMEMAPS, VSWAP, VGAGRAPH, AUDIOT
    ├── Wolf3D.Platform\        # Interfaces & MonoGame/SDL implementations (Video, Audio/OPL2, Input)
    ├── Wolf3D.Renderer\        # 2.5D DDA raycaster, wall/sprite scaling, fizzlefade, HUD (WL_DRAW.C)
    ├── Wolf3D.Simulation\      # 70Hz tic loop, doors/pushwalls, player physics, enemy AI (WL_ACT*)
    └── Wolf3D.App\             # Entry point, menus, intermissions, save/load, config (WL_MAIN, WL_MENU)
```

---

## 3. Source-to-Target Module Mapping

| Legacy C / ASM File(s) | Responsibility | Target C# Project / Namespace | Migration Strategy |
| :--- | :--- | :--- | :--- |
| `WL_DEF.H`, `FOREIGN.H` | Global structs, constants, macros | `Wolf3D.Core` | Convert `#define`s to `const` / `enum`; replace macros with `[MethodImpl(AggressiveInlining)]` methods. |
| `ID_MM.C`, `ID_PM.C` | DOS conventional/EMS/XMS memory | *Eliminated* / `Wolf3D.Assets` | Replace custom allocator with standard .NET managed arrays (`byte[]`, `ushort[]`) loaded at startup. |
| `ID_CA.C` | Carmack/RLEW decompression & asset loading | `Wolf3D.Assets` | Implement binary readers using `BinaryPrimitives` and `Span<byte>` for `.WL6`/`.WL1` files. |
| `ID_VL.C`, `ID_VH.C`, `WL_SCALE.C` | VGA Mode X, palettes, compiled scalers | `Wolf3D.Platform.Video` & `Wolf3D.Renderer` | Render to a `byte[320 * 200]` indexed buffer; convert via 256-color palette to `uint[]` RGBA for `Texture2D.SetData`. |
| `ID_IN.C` | Keyboard/mouse/joystick interrupts | `Wolf3D.Platform.Input` | Map keyboard/mouse/gamepad states into Wolf3D's virtual scan-code array and control axes. |
| `ID_SD.C`, `ID_SD_A.ASM` | PC Speaker, AdLib OPL2, digitized SFX | `Wolf3D.Platform.Audio` | Use a pure C# OPL2 emulator (e.g., DosBox/Nuked OPL port) mixed with 7kHz PCM SFX into a `DynamicSoundEffectInstance`. |
| `ID_US_1.C`, `ID_US_2.C` | Text rendering, menus, high scores | `Wolf3D.App.UI` | Port bitmap font blitter (`VWB_DrawPropString`) and menu navigation state machine. |
| `WL_DRAW.C`, `WL_DR_A.ASM` | DDA raycasting, wall/sprite projection | `Wolf3D.Renderer` | Port fixed-point DDA and wall-post drawing in safe C# using `Span<byte>`. |
| `WL_PLAY.C`, `WL_GAME.C` | Main tic loop, level setup, demo playback | `Wolf3D.Simulation` | Run simulation at fixed `70 Hz` (`14.285 ms` step) decoupled from display VSync. |
| `WL_AGENT.C` | Player movement, collision, weapons | `Wolf3D.Simulation.Player` | Port grid-sliding collision (`ClipMove`) and hitscan weapon logic (`GunAttack`). |
| `WL_ACT1.C`, `WL_ACT2.C` | Doors, pushwalls, pickups, enemy AI | `Wolf3D.Simulation.Actors` | Port `Actor` class with `Action<Actor>` delegates for `Think` and `Action` state callbacks. |
| `WL_STATE.C`, `WL_TEXT.C`, `WL_INTER.C` | Enemy state transitions, help & score screens | `Wolf3D.App.Screens` | Port `StateDef` chains and intermission tally screens. |

---

## 4. Phased Migration Roadmap

### Phase 0: Preparation & Solution Setup (Days 1–2)
* **Audit `C:\projects\wolf3d\WOLFSRC`:** Check `VERSION.H` flags (`UPLOAD`, `GOODTIMES`, `SPEAR`, `JAPAN`) to match the exact `.WL6` (registered) or `.WL1` (shareware) asset set you own.
* **Verify Game Data:** Copy `.WL6` / `.WL1` files into `C:\projects\wolf3d-cs\assets\`.
* **Scaffold `.NET` Solution:** Create `Wolf3D.sln` targeting `.NET 8.0` (LTS) or `.NET 9.0` with `MonoGame.Framework.DesktopGL` in `Wolf3D.Platform` and `xUnit` for asset parser verification.

### Phase 1: Binary Asset Pipeline (`Wolf3D.Assets`) (Days 3–5)
* **Goal:** Parse all original 1992 data archives into clean C# objects with automated unit tests.
* **Key Tasks:**
  1. Implement **RLEW** (`CA_RLEWexpand`) and **Carmack** (`CA_CarmackExpand`) decompression from `ID_CA.C`.
  2. Parse `MAPHEAD.WL6` + `GAMEMAPS.WL6` into `LevelMap` objects (3 planes: walls, objects/actors, floor codes).
  3. Parse `VSWAP.WL6` to extract 64×64 wall textures, column-compiled masked sprites, and digitized sound chunks.
  4. Parse `VGADICT`, `VGAHEAD`, `VGAGRAPH` (Huffman tree decompression) for bitmap fonts, title/HUD pics, and `GAMEPAL`.
  5. Parse `AUDIOHED` and `AUDIOT` for AdLib sound effects and `.IMF` music tracks.
* **Milestone:** Unit tests load all 60 levels, export sample wall textures/sprites to PNG, and verify decompressed byte counts against file headers.

### Phase 2: Platform Abstraction Layer (`Wolf3D.Platform`) (Days 6–8)
* **Goal:** Emulate the 1992 VGA, input, and Sound Blaster/AdLib environment in MonoGame/SDL.
* **Key Tasks:**
  1. **Indexed `320×200` Video:** Maintain a `byte[64000]` indexed screen buffer and a `uint[256]` active RGBA palette. Upload to a `320×200` `Texture2D` each frame and draw scaled to the window with `4:3` CRT aspect-ratio correction (`1:1.2` pixel aspect ratio).
  2. **Palette Fades & Flashes:** Implement `VL_FadeOut`, `VL_FadeIn`, and red/gold damage/pickup palette shifts (`WL_PLAY.C`).
  3. **Input Mapping:** Map keyboard (`Keys`), mouse delta (`controlx`), and gamepad inputs into Wolf3D's `Keyboard[]` scan-code state.
  4. **Audio Mixer (`OPL2` + `PCM`):** Integrate a C# OPL2 synthesizer (`Ym3812` / DosBox OPL port) driven at `140 Hz` / `700 Hz` for `.IMF` music and AdLib SFX, mixed with 7kHz digitized `VSWAP` sounds into a `DynamicSoundEffectInstance`.
* **Milestone:** Application launches, displays the PG-13 and title screens with authentic palette fades, and plays the Wolfenstein 3D theme music.

### Phase 3: Software Raycasting Renderer (`Wolf3D.Renderer`) (Days 9–13)
* **Goal:** Port `WL_DRAW.C` and `WL_SCALE.C` into clean, high-speed C#.
* **Key Tasks:**
  1. Port fixed-point trigonometry lookup tables (`sintable`, `costable`, `finetangent`) and view projection (`CalcProjection`).
  2. Port the DDA grid raycaster (`WallRefresh` / `AsaCast`), supporting recessed sliding doors, moving pushwalls, and directional wall shading (light vs. dark textures).
  3. **Replace Compiled x86 Scalers:** Instead of `WL_SCALE.C`'s runtime-generated x86 machine code, write a clean fixed-point vertical column loop using `Span<byte>` for sprites and walls.
  4. Implement distance-sorted sprite rendering (`DrawScaleds`), 3D weapon overlay rendering, and the iconic red `FizzleFade` death/transition effect.
* **Milestone:** Free-roam camera renders any loaded level at locked frame rates with walls, doors, sprites, and status bar HUD.

### Phase 4: Gameplay Simulation, Physics & AI (`Wolf3D.Simulation`) (Days 14–20)
* **Goal:** Port the deterministic `70 Hz` game loop, collision, doors, and enemy AI.
* **Key Tasks:**
  1. **Actor & State Machine Model:** In C#, `StateDef` can directly reference `NextState` objects and `Action<Actor>` delegates (`T_Chase`, `A_Shoot`, `T_Stand`)—allowing a nearly 1:1 port of `WL_ACT2.C`'s state tables without unsafe pointers.
  2. **Player & Collision (`WL_AGENT.C`):** Port movement acceleration, `ClipMove` wall sliding, pickups, keys, weapons, and hitscan combat (`GunAttack`).
  3. **Doors & Pushwalls (`WL_ACT1.C`):** Port door state timers, area flood-fill sound propagation (`ConnectAreas`), and secret pushwall movement.
  4. **Enemy AI (`WL_ACT2.C`):** Port line-of-sight checks (`CheckSight`), patrol pathing, chase movement, attack rolls, and boss AI (Hans Grosse, Dr. Schabbs, Mecha-Hitler, etc.).
* **Milestone:** Playable episodes from start to finish with combat, secrets, sound propagation, and enemy AI.

### Phase 5: Menus, Savegames & Demo Parity (`Wolf3D.App`) (Days 21–25)
* **Goal:** Complete menus, persistence, and deterministic verification.
* **Key Tasks:**
  1. Port the main menu (`WL_MENU.C`), episode/skill selection, sound/control options, and "Read This!" screens (`WL_TEXT.C`).
  2. Port level intermission tally screens (`WL_INTER.C`) and victory cast/ending screens.
  3. Serialize savegames (`SAVEGAM0`–`SAVEGAM9`) and user settings (`CONFIG`) using `System.Text.Json`.
  4. **Demo Desync Verification:** Run the original built-in demo lumps (`DEMO0`–`DEMO3`) through `Wolf3D.Simulation` to verify 100% deterministic parity.

---

## 5. Critical C-to-C# Pitfalls & Solutions

### 1. Fixed-Point Math & Overflow Behavior
* **C Pattern:** Uses `16.16` fixed-point `int32_t` math (`FixedByFrac` in `WL_MAIN.C` / `ID_ASM.ASM`) assuming unchecked two's-complement wrap-around.
* **C# Solution:** Ensure `<CheckForOverflowUnderflow>false</CheckForOverflowUnderflow>` is set (C# default) and implement `FixedByFrac` using `long` intermediate multiplication:
  ```csharp
  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static int FixedByFrac(int a, int b) => (int)(((long)a * b) >> 16);
  ```

### 2. Deterministic RNG (`US_RndT`)
* **C Pattern:** Wolfenstein 3D uses a hardcoded 256-byte lookup table (`rndtable` in `ID_US_1.C`) indexed by a wrapping `byte` counter—not `System.Random`.
* **C# Solution:** Port `rndtable` verbatim and increment a `byte _rndIndex` (wrapping naturally via `unchecked(++_rndIndex)`). This preserves authentic enemy reaction delays, weapon damage, and demo playback compatibility.

### 3. Struct vs. Class Semantics for `Actor` (`objtype`)
* **C Pattern:** Actors (`objlist[]`) reference each other and `actorat[64][64]` stores pointers (`objtype*`) directly in the map grid (using values `< 256` to denote wall tiles and `>= 256` as memory pointers!).
* **C# Solution:** Never mix integers and object references in one array. Split `actorat[64, 64]` cleanly into:
  * `byte[,] TileMap` (wall/door tile IDs)
  * `Actor?[,] ActorAt` (direct references to `Actor` class instances on each grid cell)

### 4. Avoiding GC Allocations in the Render Loop
* **C Pattern:** Uses static buffers and direct pointer increments across `320×200` pixels.
* **C# Solution:** Pre-allocate `byte[] _screenBuffer = new byte[320 * 200]` and `uint[] _rgbaBuffer = new uint[320 * 200]` once at startup. Pass `Span<byte>` slices into column-drawing routines so `GC.GetTotalAllocatedBytes()` stays flat during gameplay.

---

## 6. Verification & Testing Checklist

* [ ] **Decompression Parity:** Assert decompressed `GAMEMAPS` and `VGAGRAPH` chunk sizes match `MAPHEAD` / `VGAHEAD` headers byte-for-byte.
* [ ] **Aspect Ratio & Palette:** Confirm `320×200` renders with `4:3` CRT aspect correction (e.g., `1280×960` window) and smooth palette fades.
* [ ] **Audio & OPL2 Timing:** Confirm `70 Hz` game tics and `140 Hz` / `700 Hz` AdLib music/SFX interrupts run without drift or buffer underruns.
* [ ] **Demo Playback Test:** Play back built-in demos (`DEMO0`–`DEMO3`) end-to-end; verify zero desyncs from the 1992 DOS executable.
* [ ] **Zero Frame Allocations:** Profile with Visual Studio Diagnostic Tools / `dotnet-counters` to confirm `0 B/frame` allocated during active 3D gameplay.