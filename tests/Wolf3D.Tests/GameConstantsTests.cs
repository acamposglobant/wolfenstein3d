using Wolf3D.Core;

namespace Wolf3D.Tests;

/// <summary>
/// Numerical parity tests: every constant must match WOLFSRC/WL_DEF.H exactly.
/// </summary>
public class GameConstantsTests
{
    // ---------------- Map / tile dimensions ----------------

    [Fact]
    public void MapSize_Is64() => Assert.Equal(64, GameConstants.MapSize);

    [Fact]
    public void TileGlobal_Is1ShiftedLeft16()
    {
        Assert.Equal(1 << 16, GameConstants.TileGlobal);
        Assert.Equal(65536, GameConstants.TileGlobal);
    }

    [Fact]
    public void TileShift_Is16_AndUnsignedShift_Is8()
    {
        Assert.Equal(16, GameConstants.TileShift);
        Assert.Equal(8, GameConstants.UnsignedShift);
    }

    [Fact]
    public void PixGlobal_IsGlobal1Over64()
    {
        // PIXGLOBAL = GLOBAL1/64 — one pixel of a 64px tile in fixed point
        Assert.Equal(GameConstants.Global1 / 64, GameConstants.PixGlobal);
        Assert.Equal(1024, GameConstants.PixGlobal);
    }

    [Fact]
    public void Distances_MatchLegacyValues()
    {
        Assert.Equal(0x10000, GameConstants.MinActorDist); // MINACTORDIST
        Assert.Equal(0x5800, GameConstants.MinDist);       // MINDIST
        Assert.Equal(GameConstants.MinDist, GameConstants.PlayerSize); // PLAYERSIZE = MINDIST
        Assert.Equal(0x4000, GameConstants.ActorSize);     // ACTORSIZE (WL_DRAW.C)
    }

    [Fact]
    public void Speeds_MatchLegacyValues()
    {
        Assert.Equal(3000, GameConstants.PlayerSpeed);
        Assert.Equal(6000, GameConstants.RunSpeed);
        Assert.Equal(8, GameConstants.StartAmmo);
        Assert.Equal(40000, GameConstants.ExtraPoints);
    }

    // ---------------- Tile markers ----------------

    [Fact]
    public void TileMarkers_MatchLegacyValues()
    {
        Assert.Equal(90, GameConstants.IconArrows);   // ICONARROWS
        Assert.Equal(98, GameConstants.PushableTile); // PUSHABLETILE
        Assert.Equal(99, GameConstants.ExitTile);     // EXITTILE
        Assert.Equal(21, GameConstants.ElevatorTile); // ELEVATORTILE
        Assert.Equal(106, GameConstants.AmbushTile);  // AMBUSHTILE
        Assert.Equal(107, GameConstants.AltElevatorTile); // ALTELEVATORTILE
    }

    [Fact]
    public void AreaTileRange_IsContiguous()
    {
        // AREATILE 107 .. 107+NUMAREAS-1 = 143 must stay within a byte-sized tile id
        Assert.Equal(107, GameConstants.AreaTile);
        Assert.Equal(37, GameConstants.NumAreas);
        Assert.True(GameConstants.AreaTile + GameConstants.NumAreas - 1 <= 255,
            "Area tiles must fit in the legacy byte tile range");
    }

    // ---------------- Angles ----------------

    [Fact]
    public void AngleConstants_MatchLegacyValues()
    {
        Assert.Equal(360, GameConstants.Angles);
        Assert.Equal(90, GameConstants.AngleQuad);
        Assert.Equal(3600, GameConstants.FineAngles);
        Assert.Equal(900, GameConstants.Ang90);
        Assert.Equal(1800, GameConstants.Ang180);
        Assert.Equal(2700, GameConstants.Ang270);
        Assert.Equal(3600, GameConstants.Ang360);
        Assert.Equal(90, GameConstants.Vang90);
        Assert.Equal(180, GameConstants.Vang180);
        Assert.Equal(270, GameConstants.Vang270);
        Assert.Equal(360, GameConstants.Vang360);
    }

    [Fact]
    public void FineAngleRatio_ConvertsCoarseToFineAngles()
    {
        // WL_DRAW.C: midangle = viewangle * (FINEANGLES/ANGLES) — a ×10 multiply
        Assert.Equal(10, GameConstants.FineAngleRatio);
        for (int angle = 0; angle < GameConstants.Angles; angle += 15)
        {
            int fine = angle * GameConstants.FineAngleRatio;
            Assert.Equal(angle * 10, fine);
            Assert.True(fine >= 0 && fine <= GameConstants.FineAngles);
        }
    }

    [Fact]
    public void TrigTableLengths_MatchLegacyArrays()
    {
        // sintable[ANGLES+ANGLES/4], finetangent[FINEANGLES/4]
        Assert.Equal(360 + 90, GameConstants.SinTableLength);
        Assert.Equal(900, GameConstants.FineTangentLength);
    }

    // ---------------- Screen / viewport ----------------

    [Fact]
    public void ScreenConstants_MatchLegacyValues()
    {
        Assert.Equal(320, GameConstants.MaxViewWidth);
        Assert.Equal(320, GameConstants.ScreenWidth);
        Assert.Equal(200, GameConstants.ScreenHeight);
        Assert.Equal(40, GameConstants.StatusLines);
        Assert.Equal(144, GameConstants.ViewHeight);
        Assert.Equal(80, GameConstants.ScreenBWide);
        Assert.Equal(0xa000, GameConstants.ScreenSeg);
        Assert.Equal(256, GameConstants.MaxScaleHeight);
    }

    [Fact]
    public void ViewportFits_StatusBarPlus3DView()
    {
        // 3D view (144) + status bar (40) must fit the 200-line VGA screen
        Assert.True(GameConstants.ViewHeight + GameConstants.StatusLines <= GameConstants.ScreenHeight);
    }

    // ---------------- Entity limits ----------------

    [Fact]
    public void EntityLimits_MatchLegacyValues()
    {
        Assert.Equal(150, GameConstants.MaxActors);
        Assert.Equal(400, GameConstants.MaxStats);
        Assert.Equal(64, GameConstants.MaxDoors);
        Assert.Equal(64, GameConstants.MaxWallTiles);
        Assert.Equal(22, GameConstants.NumEnemies);
        Assert.Equal(5, GameConstants.NumWeapons);
        Assert.Equal(8, GameConstants.NumButtons);
        Assert.Equal(3, GameConstants.MapPlanes);
    }

    // ---------------- Object flags ----------------

    [Fact]
    public void ObjectFlags_AreDistinctBitMasks()
    {
        int[] flags =
        {
            GameConstants.FlShootable,   // 1
            GameConstants.FlBonus,       // 2
            GameConstants.FlNeverMark,   // 4
            GameConstants.FlVisable,     // 8
            GameConstants.FlAttackMode,  // 16
            GameConstants.FlFirstAttack, // 32
            GameConstants.FlAmbush,      // 64
            GameConstants.FlNonMark,     // 128
        };

        Assert.Equal(new[] { 1, 2, 4, 8, 16, 32, 64, 128 }, flags);

        // All flags must be single-bit and mutually exclusive
        int combined = 0;
        foreach (int flag in flags)
        {
            Assert.Equal(0, flag & (flag - 1)); // power of two
            Assert.Equal(0, flag & combined);   // no overlap
            combined |= flag;
        }
        Assert.Equal(0xFF, combined);
    }

    // ---------------- Shift invariants ----------------

    [Fact]
    public void TileShift_Invariants_Hold()
    {
        // TILEGLOBAL == 1 << TILESHIFT
        Assert.Equal(1 << GameConstants.TileShift, GameConstants.TileGlobal);
        // 64 pixels per tile: PIXGLOBAL * 64 == TILEGLOBAL
        Assert.Equal(GameConstants.TileGlobal, GameConstants.PixGlobal * 64);
        // UNSIGNEDSHIFT: tile = fixed >> TILESHIFT, byte index = fixed >> UNSIGNEDSHIFT... 
        // (UNSIGNEDSHIFT=8 is used for unsigned coordinate extraction)
        Assert.Equal(8, GameConstants.UnsignedShift);
    }

    [Fact]
    public void MinDist_IsLessThanHalfATile()
    {
        // Player radius must keep the player inside one tile
        Assert.True(GameConstants.MinDist < GameConstants.TileGlobal / 2);
    }
}
