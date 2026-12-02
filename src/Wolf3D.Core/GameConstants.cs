namespace Wolf3D.Core;

/// <summary>
/// Core engine constants ported verbatim from <c>WOLFSRC/WL_DEF.H</c>
/// (id Software Wolfenstein 3D, September 1992 release).
/// </summary>
/// <remarks>
/// All values preserve the original 16.16 fixed-point semantics: positions
/// are stored in <c>fixed</c> (32-bit) units where one tile equals
/// <see cref="TileGlobal"/> (1 &lt;&lt; 16). Numeric parity with the C header
/// is enforced by unit tests in <c>Wolf3D.Tests</c>.
/// </remarks>
public static class GameConstants
{
    // =====================================================================
    // Map / tile dimensions (WL_DEF.H "tile constants" + map geometry)
    // =====================================================================

    /// <summary>Maps are 64×64 tiles max (<c>MAPSIZE</c>).</summary>
    public const int MapSize = 64;

    /// <summary>One tile in fixed-point units (<c>TILEGLOBAL = 1l&lt;&lt;16</c>).</summary>
    public const int TileGlobal = 1 << 16;

    /// <summary>Alias of <see cref="TileGlobal"/> (<c>GLOBAL1</c>).</summary>
    public const int Global1 = 1 << 16;

    /// <summary>Fixed-point bits per tile fraction (<c>PIXGLOBAL = GLOBAL1/64</c>).</summary>
    public const int PixGlobal = Global1 / 64;

    /// <summary>Fixed-point shift for tile coordinates (<c>TILESHIFT 16l</c>).</summary>
    public const int TileShift = 16;

    /// <summary>Fixed-to-unsigned conversion shift (<c>UNSIGNEDSHIFT 8</c>).</summary>
    public const int UnsignedShift = 8;

    /// <summary>Minimum distance from player center to any actor center (<c>MINACTORDIST = 0x10000</c>).</summary>
    public const int MinActorDist = 0x10000;

    /// <summary>Player radius (<c>PLAYERSIZE = MINDIST</c>).</summary>
    public const int PlayerSize = MinDist;

    /// <summary>Player collision radius (<c>MINDIST = 0x5800</c> fixed).</summary>
    public const int MinDist = 0x5800;

    /// <summary>Actor size in fixed point (<c>ACTORSIZE</c>, WL_DRAW.C = 0x4000).</summary>
    public const int ActorSize = 0x4000;

    /// <summary>Player movement speed (<c>PLAYERSPEED</c>).</summary>
    public const int PlayerSpeed = 3000;

    /// <summary>Running speed (<c>RUNSPEED</c>).</summary>
    public const int RunSpeed = 6000;

    /// <summary>Starting ammo (<c>STARTAMMO</c>).</summary>
    public const int StartAmmo = 8;

    /// <summary>Score threshold for an extra life (<c>EXTRAPOINTS</c>).</summary>
    public const int ExtraPoints = 40000;

    // =====================================================================
    // Tile markers (WL_DEF.H "tile constants")
    // =====================================================================

    /// <summary>Arrow icon tile (<c>ICONARROWS</c>).</summary>
    public const int IconArrows = 90;

    /// <summary>Pushable wall tile (<c>PUSHABLETILE</c>).</summary>
    public const int PushableTile = 98;

    /// <summary>Level exit tile (<c>EXITTILE</c>).</summary>
    public const int ExitTile = 99;

    /// <summary>First floor-code tile; area numbers run to <see cref="AreaTile"/>+<see cref="NumAreas"/>-1 (<c>AREATILE</c>).</summary>
    public const int AreaTile = 107;

    /// <summary>Number of distinct floor areas (<c>NUMAREAS</c>).</summary>
    public const int NumAreas = 37;

    /// <summary>Elevator tile (<c>ELEVATORTILE</c>).</summary>
    public const int ElevatorTile = 21;

    /// <summary>Ambush-guard marker tile (<c>AMBUSHTILE</c>).</summary>
    public const int AmbushTile = 106;

    /// <summary>Alternate elevator tile (<c>ALTELEVATORTILE</c>).</summary>
    public const int AltElevatorTile = 107;

    // =====================================================================
    // Angles & trigonometry (WL_DEF.H)
    // =====================================================================

    /// <summary>Number of player-facing angles; must be divisible by 4 (<c>ANGLES</c>).</summary>
    public const int Angles = 360;

    /// <summary>Quarter of ANGLES (<c>ANGLEQUAD</c>).</summary>
    public const int AngleQuad = Angles / 4;

    /// <summary>Fine angle resolution — 10× ANGLES (<c>FINEANGLES</c>).</summary>
    public const int FineAngles = 3600;

    /// <summary>90° in fine angles (<c>ANG90</c>).</summary>
    public const int Ang90 = FineAngles / 4;

    /// <summary>180° in fine angles (<c>ANG180</c>).</summary>
    public const int Ang180 = Ang90 * 2;

    /// <summary>270° in fine angles (<c>ANG270</c>).</summary>
    public const int Ang270 = Ang90 * 3;

    /// <summary>360° in fine angles (<c>ANG360</c>).</summary>
    public const int Ang360 = Ang90 * 4;

    /// <summary>90° in coarse (view) angles (<c>VANG90</c>).</summary>
    public const int Vang90 = Angles / 4;

    /// <summary>180° in coarse angles (<c>VANG180</c>).</summary>
    public const int Vang180 = Vang90 * 2;

    /// <summary>270° in coarse angles (<c>VANG270</c>).</summary>
    public const int Vang270 = Vang90 * 3;

    /// <summary>360° in coarse angles (<c>VANG360</c>).</summary>
    public const int Vang360 = Vang90 * 4;

    /// <summary>
    /// Coarse-to-fine angle conversion factor: WL_DRAW.C converts via
    /// <c>viewangle * (FINEANGLES/ANGLES)</c> (= ×10). There is no FINESHIFT
    /// in the original source — the ratio is not a power of two.
    /// </summary>
    public const int FineAngleRatio = FineAngles / Angles;

    /// <summary>Size of the sine table: ANGLES + ANGLES/4 entries (WL_DRAW.C).</summary>
    public const int SinTableLength = Angles + Angles / 4;

    /// <summary>Size of the finetangent table: FINEANGLES/4 entries (WL_DRAW.C).</summary>
    public const int FineTangentLength = FineAngles / 4;

    // =====================================================================
    // Screen / viewport (WL_DEF.H, WL_MAIN.C)
    // =====================================================================

    /// <summary>VGA mode 13h-derived logical width (<c>MAXVIEWWIDTH</c>).</summary>
    public const int MaxViewWidth = 320;

    /// <summary>Full screen width in pixels (VGA mode X viewport).</summary>
    public const int ScreenWidth = 320;

    /// <summary>Full screen height in pixels (VGA mode X viewport).</summary>
    public const int ScreenHeight = 200;

    /// <summary>Status bar height in pixels (<c>STATUSLINES</c>).</summary>
    public const int StatusLines = 40;

    /// <summary>Default 3D view height (<c>VIEWHEIGHT</c>, WL_MAIN.C).</summary>
    public const int ViewHeight = 144;

    /// <summary>Bytes per VGA scanline segment (<c>SCREENBWIDE</c>).</summary>
    public const int ScreenBWide = 80;

    /// <summary>Screen segment for VGA mode 13h (<c>SCREENSEG 0xa000</c>).</summary>
    public const int ScreenSeg = 0xa000;

    /// <summary>Status bar height ratio (<c>HEIGHTRATIO 0.50</c>).</summary>
    public const double HeightRatio = 0.50;

    /// <summary>Largest scale height on the largest view (<c>MAXSCALEHEIGHT</c>).</summary>
    public const int MaxScaleHeight = 256;

    /// <summary>Maximum number of latched pics (<c>NUMLATCHPICS</c>).</summary>
    public const int NumLatchPics = 100;

    // =====================================================================
    // Entity limits (WL_DEF.H)
    // =====================================================================

    /// <summary>Max number of nazis, etc. per map (<c>MAXACTORS</c>).</summary>
    public const int MaxActors = 150;

    /// <summary>Max number of lamps, bonuses, etc. (<c>MAXSTATS</c>).</summary>
    public const int MaxStats = 400;

    /// <summary>Max number of sliding doors (<c>MAXDOORS</c>).</summary>
    public const int MaxDoors = 64;

    /// <summary>Max number of wall tiles (<c>MAXWALLTILES</c>).</summary>
    public const int MaxWallTiles = 64;

    /// <summary>Number of enemy types (<c>NUMENEMIES</c>).</summary>
    public const int NumEnemies = 22;

    /// <summary>Number of weapons (<c>NUMWEAPONS</c>).</summary>
    public const int NumWeapons = 5;

    /// <summary>Number of control buttons (<c>NUMBUTTONS</c>).</summary>
    public const int NumButtons = 8;

    /// <summary>Number of map planes (walls, objects, floor codes) — ID_CA.C.</summary>
    public const int MapPlanes = 3;

    // =====================================================================
    // Object flags (WL_DEF.H "object flag values")
    // =====================================================================

    /// <summary><c>FL_SHOOTABLE</c></summary>
    public const int FlShootable = 1;

    /// <summary><c>FL_BONUS</c></summary>
    public const int FlBonus = 2;

    /// <summary><c>FL_NEVERMARK</c></summary>
    public const int FlNeverMark = 4;

    /// <summary><c>FL_VISABLE</c> (sic — legacy spelling).</summary>
    public const int FlVisable = 8;

    /// <summary><c>FL_ATTACKMODE</c></summary>
    public const int FlAttackMode = 16;

    /// <summary><c>FL_FIRSTATTACK</c></summary>
    public const int FlFirstAttack = 32;

    /// <summary><c>FL_AMBUSH</c></summary>
    public const int FlAmbush = 64;

    /// <summary><c>FL_NONMARK</c></summary>
    public const int FlNonMark = 128;
}
