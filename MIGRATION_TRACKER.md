# Wolfenstein 3D → C# (.NET 8) Migration Tracker

> **Blueprint:** [`wolfenstein_3d_to_c_net_migration_plan.md`](wolfenstein_3d_to_c_net_migration_plan.md)
> **Workflow:** see [CONTRIBUTING.md](CONTRIBUTING.md) — every task ships on a `feat/W3D-XXX-...` branch via PR to `main`, gated by CI (`build-and-test`).
> **Status legend:** `[ ]` Todo · `[~]` In Progress · `[x]` Done

---

## Phase Progress Summary

| Phase | Name | Total Tasks | Done | In Progress | Todo | % Complete |
|---|---|---|---|---|---|---|
| 0 | Preparation & Solution Setup | 4 | 4 | 0 | 0 | 100% |
| 1 | Binary Asset Pipeline (`Wolf3D.Assets`) | 10 | 10 | 0 | 0 | 100% |
| 2 | Platform Abstraction (`Wolf3D.Platform`) | 8 | 8 | 0 | 0 | 100% |
| 3 | Software Raycasting Renderer (`Wolf3D.Renderer`) | 8 | 0 | 0 | 8 | 0% |
| 4 | Gameplay Simulation & AI (`Wolf3D.Simulation`) | 10 | 0 | 0 | 10 | 0% |
| 5 | Menus, Savegames & Demo Parity (`Wolf3D.App`) | 8 | 1 | 0 | 7 | 12.5% |
| 6 | Verification & Hardening | 6 | 0 | 0 | 6 | 0% |
| **Total** | | **54** | **22** | **0** | **32** | **40.7%** |

---

## Phase 0 — Preparation & Solution Setup

| Task ID | Phase | Title | Legacy Source Ref | Target C# Module | Acceptance Criteria | Branch Name | Issue # | PR # | Status |
|---|---|---|---|---|---|---|---|---|---|
| W3D-001 | 0 | Solution scaffold (Core + Tests) | — | `Wolf3D.sln` | `dotnet build` + `dotnet test` green; CI workflow present | `feat/W3D-001-solution-scaffold` | — | #1 | [x] Done |
| W3D-002 | 0 | CI pipeline (build-and-test) | — | `.github/workflows/ci.yml` | CI runs on push/PR to `main`; green on first run | `feat/W3D-001-solution-scaffold` | — | #1 | [x] Done |
| W3D-003 | 0 | Version flags audit (GOODTIMES/SPEAR/UPLOAD) | `WOLFSRC/VERSION.H` | `Wolf3D.Core` | Documented decision: registered WL6 (`GOODTIMES`) target; constants encoded | `feat/W3D-003-version-flags` | #1 | #53 | [x] Done |
| W3D-004 | 0 | Core constants & enums from WL_DEF.H | `WOLFSRC/WL_DEF.H` | `Wolf3D.Core` | All tile/sprite/angle constants ported as `const`/`enum`; unit-tested | `feat/W3D-004-core-constants` | #2 | #54 | [x] Done |

## Phase 1 — Binary Asset Pipeline

| Task ID | Phase | Title | Legacy Source Ref | Target C# Module | Acceptance Criteria | Branch Name | Issue # | PR # | Status |
|---|---|---|---|---|---|---|---|---|---|
| W3D-005 | 1 | Carmack decompression | `WOLFSRC/ID_CA.C` | `Wolf3D.Assets` | `CarmackExpand` matches C output on real `MAPHEAD`/`VGAHEAD` data | `feat/W3D-005-carmack-decompression` | #3 | #55 | [x] Done |
| W3D-006 | 1 | RLEW decompression | `WOLFSRC/ID_CA.C` | `Wolf3D.Assets` | `RLEWexpand` round-trips; tag `0xABCD` handled | `feat/W3D-006-rlew-decompression` | #4 | #56 | [x] Done |
| W3D-007 | 1 | Huffman (VGADICT) decompression | `WOLFSRC/ID_CA.C` | `Wolf3D.Assets` | Huffman tree walk matches `VGAGRAPH` chunk sizes | `feat/W3D-007-huffman-decompression` | #5 | #57 | [x] Done |
| W3D-008 | 1 | MAPHEAD/GAMEMAPS parser → LevelMap | `WOLFSRC/ID_CA.C` | `Wolf3D.Assets` | All 60 levels load; 3 planes × 64×64 verified | `feat/W3D-008-map-parser` | #6 | #58 | [x] Done |
| W3D-009 | 1 | VSWAP parser (walls/sprites/sfx) | `WOLFSRC/ID_CA.C` | `Wolf3D.Assets` | 64×64 wall pages + masked sprites extracted; PNG export test | `feat/W3D-009-vswap-parser` | #7 | #59 | [x] Done |
| W3D-010 | 1 | VGAGRAPH parser (fonts, pics, palettes) | `WOLFSRC/ID_CA.C` | `Wolf3D.Assets` | Fonts + GAMEPAL extracted; chunk count matches VGAHEAD | `feat/W3D-010-vgagraph-parser` | #8 | #60 | [x] Done |
| W3D-011 | 1 | AUDIOT/AUDIOHED parser | `WOLFSRC/ID_CA.C` | `Wolf3D.Assets` | AdLib SFX + IMF music chunks indexed; PC speaker data parsed | `feat/W3D-011-audio-parser` | #9 | #61 | [x] Done |
| W3D-012 | 1 | Audio header enums (AUDIOWL6.H) | `WOLFSRC/AUDIOWL6.H` | `Wolf3D.Assets` | Sound/music indices match legacy enum values | `feat/W3D-012-audio-enums` | #10 | #62 | [x] Done |
| W3D-013 | 1 | Graphics header enums (GFXE_WL6.H) | `WOLFSRC/GFXE_WL6.H` | `Wolf3D.Assets` | PIC/Sprite lump indices match legacy constants | `feat/W3D-013-gfx-enums` | #11 | #63 | [x] Done |
| W3D-014 | 1 | Asset integration tests on real .WL6 data | `WOLFSRC/ID_CA.C` | `Wolf3D.Assets` | Decompressed sizes match headers byte-for-byte (plan §6) | `feat/W3D-014-asset-integration-tests` | #12 | #64 | [x] Done |

## Phase 2 — Platform Abstraction

| Task ID | Phase | Title | Legacy Source Ref | Target C# Module | Acceptance Criteria | Branch Name | Issue # | PR # | Status |
|---|---|---|---|---|---|---|---|---|---|
| W3D-015 | 2 | Platform interfaces (IVideo/IInput/IAudio) | `WOLFSRC/ID_HEADS.H` | `Wolf3D.Platform` | Interfaces defined; no DOS types leak | `feat/W3D-015-platform-interfaces` | #13 | #66 | [x] Done |
| W3D-016 | 2 | Indexed 320×200 video + palette | `WOLFSRC/ID_VL.C` | `Wolf3D.Platform.Video` | byte[64000] buffer → RGBA texture; 4:3 aspect | `feat/W3D-016-video-buffer` | #14 | #67 | [x] Done |
| W3D-017 | 2 | Palette fades & flashes | `WOLFSRC/ID_VL.C`, `WL_PLAY.C` | `Wolf3D.Platform.Video` | FadeIn/Out + damage/pickup shifts work | `feat/W3D-017-palette-fades` | #15 | #68 | [x] Done |
| W3D-018 | 2 | Input mapping (keyboard/mouse/gamepad) | `WOLFSRC/ID_IN.C` | `Wolf3D.Platform.Input` | Virtual scan-code array + mouse delta axes | `feat/W3D-018-input-mapping` | #16 | #69 | [x] Done |
| W3D-019 | 2 | OPL2 (AdLib) emulator integration | `WOLFSRC/ID_SD.C`, `ID_SD_A.ASM` | `Wolf3D.Platform.Audio` | Nuked/DosBox OPL C# port renders IMF at 700 Hz | `feat/W3D-019-opl2-emulator` | #17 | #70 | [x] Done |
| W3D-020 | 2 | Digitized SFX mixer (7 kHz PCM) | `WOLFSRC/ID_SD.C` | `Wolf3D.Platform.Audio` | VSWAP sfx chunks mixed via DynamicSoundEffectInstance | `feat/W3D-020-sfx-mixer` | #18 | #71 | [x] Done |
| W3D-021 | 2 | PC speaker emulation | `WOLFSRC/ID_SD.C` | `Wolf3D.Platform.Audio` | Square-wave beeps synthesized | `feat/W3D-021-pc-speaker` | #19 | #72 | [x] Done |
| W3D-022 | 2 | Title screen + palette fade milestone | `WOLFSRC/WL_MAIN.C` | `Wolf3D.App` | PG-13 + title screens render with fades; theme plays | `feat/W3D-022-title-screen` | #20 | #73 | [x] Done |

## Phase 3 — Software Raycasting Renderer

| Task ID | Phase | Title | Legacy Source Ref | Target C# Module | Acceptance Criteria | Branch Name | Issue # | PR # | Status |
|---|---|---|---|---|---|---|---|---|---|
| W3D-023 | 3 | Trig tables & CalcProjection | `WOLFSRC/WL_DRAW.C`, `WL_MAIN.C` | `Wolf3D.Renderer` | sintable/finetangent/pixelangle match C values | `feat/W3D-023-trig-tables` | #21 | — | [ ] Todo |
| W3D-024 | 3 | DDA wall raycaster | `WOLFSRC/WL_DRAW.C` | `Wolf3D.Renderer` | WallRefresh port; doors/pushwalls hit correctly | `feat/W3D-024-dda-raycaster` | #22 | — | [ ] Todo |
| W3D-025 | 3 | Wall column scaler (replaces x86 asm) | `WOLFSRC/WL_SCALE.C`, `WL_DR_A.ASM` | `Wolf3D.Renderer` | Span<byte> column loop; visually matches DOS output | `feat/W3D-025-wall-scaler` | #23 | — | [ ] Todo |
| W3D-026 | 3 | Sprite projection & distance sort | `WOLFSRC/WL_DRAW.C` | `Wolf3D.Renderer` | DrawScaleds port; occlusion via zbuffer | `feat/W3D-026-sprite-projection` | #24 | — | [ ] Todo |
| W3D-027 | 3 | Weapon overlay rendering | `WOLFSRC/WL_DRAW.C` | `Wolf3D.Renderer` | 3D weapon drawn at correct scale/bob | `feat/W3D-027-weapon-overlay` | #25 | — | [ ] Todo |
| W3D-028 | 3 | FizzleFade transition effect | `WOLFSRC/WL_DRAW.C` | `Wolf3D.Renderer` | Pixel-dissolve matches original XOR pattern | `feat/W3D-028-fizzlefade` | #26 | — | [ ] Todo |
| W3D-029 | 3 | Status bar HUD rendering | `WOLFSRC/WL_DRAW.C` | `Wolf3D.Renderer` | HUD pics, face, ammo/health/score drawn | `feat/W3D-029-hud` | #27 | — | [ ] Todo |
| W3D-030 | 3 | Free-roam camera milestone | `WOLFSRC/WL_DRAW.C` | `Wolf3D.Renderer` | Fly through any loaded level at 60+ fps | `feat/W3D-030-camera-milestone` | #28 | — | [ ] Todo |

## Phase 4 — Gameplay Simulation & AI

| Task ID | Phase | Title | Legacy Source Ref | Target C# Module | Acceptance Criteria | Branch Name | Issue # | PR # | Status |
|---|---|---|---|---|---|---|---|---|---|
| W3D-031 | 4 | Deterministic RNG (rndtable) | `WOLFSRC/ID_US_1.C` | `Wolf3D.Simulation` | 256-byte table ported; sequence matches C | `feat/W3D-031-deterministic-rng` | #29 | — | [ ] Todo |
| W3D-032 | 4 | 70 Hz fixed-timestep tic loop | `WOLFSRC/WL_PLAY.C` | `Wolf3D.Simulation` | PlayLoop at 70 Hz decoupled from render | `feat/W3D-032-tic-loop` | #30 | — | [ ] Todo |
| W3D-033 | 4 | Actor model & state machine | `WOLFSRC/WL_DEF.H`, `WL_STATE.C` | `Wolf3D.Simulation` | statetype → StateDef with Action<Actor> delegates | `feat/W3D-033-actor-state-machine` | #31 | — | [ ] Todo |
| W3D-034 | 4 | Player movement & collision (ClipMove) | `WOLFSRC/WL_AGENT.C` | `Wolf3D.Simulation` | Grid sliding collision matches original | `feat/W3D-034-player-movement` | #32 | — | [ ] Todo |
| W3D-035 | 4 | Weapons & hitscan combat | `WOLFSRC/WL_AGENT.C` | `Wolf3D.Simulation` | GunAttack, ammo, damage rolls match | `feat/W3D-035-weapons` | #33 | — | [ ] Todo |
| W3D-036 | 4 | Doors (open/close, keys, elevators) | `WOLFSRC/WL_ACT1.C` | `Wolf3D.Simulation` | Door state timers + areaconnect flood fill | `feat/W3D-036-doors` | #34 | — | [ ] Todo |
| W3D-037 | 4 | Pushwalls & secrets | `WOLFSRC/WL_ACT1.C` | `Wolf3D.Simulation` | Pushwall movement + secret counters | `feat/W3D-037-pushwalls` | #35 | — | [ ] Todo |
| W3D-038 | 4 | Pickups, keys, treasure | `WOLFSRC/WL_ACT1.C` | `Wolf3D.Simulation` | Bonus items, points, 100% tally logic | `feat/W3D-038-pickups` | #36 | — | [ ] Todo |
| W3D-039 | 4 | Enemy AI: guards/dogs/officers/SS | `WOLFSRC/WL_ACT2.C` | `Wolf3D.Simulation` | Chase/attack/pain/die states for basic enemies | `feat/W3D-039-basic-enemy-ai` | #37 | — | [ ] Todo |
| W3D-040 | 4 | Boss AI (Hans→Hitler) + ambush | `WOLFSRC/WL_ACT2.C` | `Wolf3D.Simulation` | All bosses + AMBUSH/FL_FIRSTATTACK behavior | `feat/W3D-040-boss-ai` | #38 | — | [ ] Todo |

## Phase 5 — Menus, Savegames & Demo Parity

| Task ID | Phase | Title | Legacy Source Ref | Target C# Module | Acceptance Criteria | Branch Name | Issue # | PR # | Status |
|---|---|---|---|---|---|---|---|---|---|
| W3D-041 | 5 | Bitmap font & prop string rendering | `WOLFSRC/ID_VH.C` | `Wolf3D.App.UI` | VWB_DrawPropString port; measured widths match | `feat/W3D-041-font-rendering` | #39 | — | [ ] Todo |
| W3D-042 | 5 | Main menu state machine | `WOLFSRC/WL_MENU.C` | `Wolf3D.App` | New Game/Episode/Skill navigation works | `feat/W3D-042-main-menu` | #40 | — | [ ] Todo |
| W3D-043 | 5 | Sound/control/option menus | `WOLFSRC/WL_MENU.C` | `Wolf3D.App` | All submenus functional | `feat/W3D-043-option-menus` | #41 | — | [ ] Todo |
| W3D-044 | 5 | Intermission & tally screens | `WOLFSRC/WL_INTER.C` | `Wolf3D.App` | Kill/treasure/secret % tally + par time | `feat/W3D-044-intermission` | #42 | — | [ ] Todo |
| W3D-045 | 5 | Help/Read This! text screens | `WOLFSRC/WL_TEXT.C` | `Wolf3D.App` | Text screens render from ported text data | `feat/W3D-045-text-screens` | #43 | — | [ ] Todo |
| W3D-046 | 5 | Savegame serialization (SAVEGAM0-9) | `WOLFSRC/WL_GAME.C` | `Wolf3D.App` | Save/load round-trips full gamestate | `feat/W3D-046-savegames` | #44 | — | [ ] Todo |
| W3D-047 | 5 | Config persistence (CONFIG) | `WOLFSRC/ID_US_1.C` | `Wolf3D.App` | Settings saved via System.Text.Json | `feat/W3D-047-config` | #45 | — | [ ] Todo |
| W3D-048 | 5 | Demo playback determinism harness | `WOLFSRC/WL_PLAY.C` | `Wolf3D.Simulation` | DEMO0-3 replay with zero desync | `feat/W3D-048-demo-parity` | #46 | — | [ ] Todo |

## Phase 6 — Verification & Hardening

| Task ID | Phase | Title | Legacy Source Ref | Target C# Module | Acceptance Criteria | Branch Name | Issue # | PR # | Status |
|---|---|---|---|---|---|---|---|---|---|
| W3D-049 | 6 | Zero-GC render loop profiling | `WOLFSRC/WL_DRAW.C` | `Wolf3D.Renderer` | 0 B/frame allocated during gameplay (plan §6) | `feat/W3D-049-zero-gc` | #47 | — | [ ] Todo |
| W3D-050 | 6 | Aspect ratio & palette verification | `WOLFSRC/ID_VL.C` | `Wolf3D.Platform` | 1280×960 window; fades verified (plan §6) | `feat/W3D-050-aspect-palette` | #48 | — | [ ] Todo |
| W3D-051 | 6 | Audio timing verification (70/140/700 Hz) | `WOLFSRC/ID_SD.C` | `Wolf3D.Platform` | No drift/underruns (plan §6) | `feat/W3D-051-audio-timing` | #49 | — | [ ] Todo |
| W3D-052 | 6 | Demo desync verification vs DOS | `WOLFSRC/WL_PLAY.C` | `Wolf3D.Simulation` | Zero desyncs vs 1992 executable (plan §6) | `feat/W3D-052-demo-desync` | #50 | — | [ ] Todo |
| W3D-053 | 6 | End-to-end playable episode test | `WOLFSRC/WL_GAME.C` | `Wolf3D.App` | Episode 1 completable start→finish | `feat/W3D-053-e2e-playable` | #51 | — | [ ] Todo |
| W3D-054 | 6 | Release packaging & docs | — | `Wolf3D.App` | README, build docs, release artifact | `feat/W3D-054-release` | #52 | — | [ ] Todo |

---

## Maintenance Rules

1. **One task = one branch = one PR.** Branch naming: `feat/W3D-XXX-short-slug`.
2. Update the task row (`Status`, `PR #`) **in the same PR** that implements it.
3. Update the **Phase Progress Summary** table when a task completes.
4. PRs must pass CI (`build-and-test`) and require up-to-date branches before merge.
5. Link the corresponding GitHub issue with `Closes #<n>` in the PR body.
