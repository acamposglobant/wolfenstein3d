namespace Wolf3D.Core;

/// <summary>
/// Core gameplay/entity enumerations ported verbatim from
/// <c>WOLFSRC/WL_DEF.H</c> (id Software Wolfenstein 3D, September 1992).
/// Explicit numeric values are pinned so C# values match the C compiler's
/// implicit enum numbering exactly.
/// </summary>
public static class GameEnums
{
    // =====================================================================
    // controldir_t (WL_DEF.H:482)
    // =====================================================================

    /// <summary>Cardinal control direction (<c>controldir_t</c>).</summary>
    public enum ControlDir
    {
        North = 0,
        East = 1,
        South = 2,
        West = 3,
    }

    // =====================================================================
    // door_t (WL_DEF.H:489)
    // =====================================================================

    /// <summary>Door type/lock classification (<c>door_t</c>).</summary>
    public enum DoorType
    {
        Normal = 0,
        Lock1 = 1,
        Lock2 = 2,
        Lock3 = 3,
        Lock4 = 4,
        Elevator = 5,
    }

    // =====================================================================
    // activetype (WL_DEF.H:498) — note ac_badobject = -1
    // =====================================================================

    /// <summary>Actor activation level (<c>activetype</c>).</summary>
    public enum ActiveType
    {
        BadObject = -1,
        No = 0,
        Yes = 1,
        Always = 2,
    }

    // =====================================================================
    // classtype (WL_DEF.H:505)
    // =====================================================================

    /// <summary>Object class of an actor (<c>classtype</c>).</summary>
    public enum ClassType
    {
        Nothing = 0,
        PlayerObj = 1,
        InertObj = 2,
        GuardObj = 3,
        OfficerObj = 4,
        SsObj = 5,
        DogObj = 6,
        BossObj = 7,
        SchabbObj = 8,
        FakeObj = 9,
        MachaHitlerObj = 10,
        MutantObj = 11,
        NeedleObj = 12,
        FireObj = 13,
        BjObj = 14,
        GhostObj = 15,
        RealHitlerObj = 16,
        GretelObj = 17,
        GiftObj = 18,
        FatObj = 19,
        RocketObj = 20,
        SpectreObj = 21,
        AngelObj = 22,
        TransObj = 23,
        UberObj = 24,
        WillObj = 25,
        DeathObj = 26,
        HRocketObj = 27,
        SparkObj = 28,
    }

    // =====================================================================
    // stat_t (WL_DEF.H:538) — static/bonus item numbers
    // =====================================================================

    /// <summary>Static object / bonus item type (<c>stat_t</c>).</summary>
    public enum StatType
    {
        Dressing = 0,
        Block = 1,
        BoGibs = 2,
        BoAlpo = 3,
        BoFirstAid = 4,
        BoKey1 = 5,
        BoKey2 = 6,
        BoKey3 = 7,
        BoKey4 = 8,
        BoCross = 9,
        BoChalice = 10,
        BoBible = 11,
        BoCrown = 12,
        BoClip = 13,
        BoClip2 = 14,
        BoMachinegun = 15,
        BoChaingun = 16,
        BoFood = 17,
        BoFullHeal = 18,
        Bo25Clip = 19,
        BoSpear = 20,
    }

    // =====================================================================
    // dirtype (WL_DEF.H:562)
    // =====================================================================

    /// <summary>8-way movement direction (<c>dirtype</c>).</summary>
    public enum DirType
    {
        East = 0,
        NorthEast = 1,
        North = 2,
        NorthWest = 3,
        West = 4,
        SouthWest = 5,
        South = 6,
        SouthEast = 7,
        NoDir = 8,
    }

    // =====================================================================
    // enemy_t (WL_DEF.H:576)
    // =====================================================================

    /// <summary>Enemy type identifier (<c>enemy_t</c>).</summary>
    public enum EnemyType
    {
        Guard = 0,
        Officer = 1,
        Ss = 2,
        Dog = 3,
        Boss = 4,
        Schabbs = 5,
        Fake = 6,
        Hitler = 7,
        Mutant = 8,
        Blinky = 9,
        Clyde = 10,
        Pinky = 11,
        Inky = 12,
        Gretel = 13,
        Gift = 14,
        Fat = 15,
        Spectre = 16,
        Angel = 17,
        Trans = 18,
        Uber = 19,
        Will = 20,
        Death = 21,
    }

    // =====================================================================
    // weapontype (WL_DEF.H:694)
    // =====================================================================

    /// <summary>Player weapon (<c>weapontype</c>).</summary>
    public enum WeaponType
    {
        Knife = 0,
        Pistol = 1,
        Machinegun = 2,
        Chaingun = 3,
    }

    // =====================================================================
    // difficulty (WL_DEF.H:702)
    // =====================================================================

    /// <summary>Skill level (<c>gd_baby..gd_hard</c>).</summary>
    public enum Difficulty
    {
        Baby = 0,
        Easy = 1,
        Medium = 2,
        Hard = 3,
    }

    // =====================================================================
    // exit_t (WL_DEF.H:737)
    // =====================================================================

    /// <summary>Level exit reason (<c>exit_t</c>).</summary>
    public enum ExitType
    {
        StillPlaying = 0,
        Completed = 1,
        Died = 2,
        Warped = 3,
        ResetGame = 4,
        LoadedGame = 5,
        Victorious = 6,
        Abort = 7,
        DemoDone = 8,
        SecretLevel = 9,
    }

    // =====================================================================
    // door action (doorstruct in WL_DEF.H:634)
    // =====================================================================

    /// <summary>Door motion state (<c>doorstruct.action</c>).</summary>
    public enum DoorAction
    {
        Open = 0,
        Closed = 1,
        Opening = 2,
        Closing = 3,
    }

    // =====================================================================
    // button enum (WL_DEF.H:680) — bt_nobutton = -1
    // =====================================================================

    /// <summary>Virtual button indices (<c>bt_*</c>).</summary>
    public enum ButtonType
    {
        NoButton = -1,
        Attack = 0,
        Strafe = 1,
        Run = 2,
        Use = 3,
        ReadyKnife = 4,
        ReadyPistol = 5,
        ReadyMachinegun = 6,
        ReadyChaingun = 7,
    }

    // =====================================================================
    // Keys — derived from GiveKey (WL_AGENT.C): keys |= (1 << key)
    // with bo_key1..bo_key4 (stat_t 5..8)
    // =====================================================================

    /// <summary>
    /// Key bit flags as stored in <c>gamestate.keys</c> (WL_AGENT.C
    /// <c>GiveKey</c>: <c>keys |= (1&lt;&lt;key)</c> where key = itemnumber − bo_key1).
    /// </summary>
    [Flags]
    public enum KeyFlags
    {
        None = 0,
        Gold = 1 << 0,     // bo_key1
        Silver = 1 << 1,   // bo_key2
        Key3 = 1 << 2,     // bo_key3 (unused in registered WL6)
        Key4 = 1 << 3,     // bo_key4 (unused in registered WL6)
    }

    // =====================================================================
    // Cardinal directions (WL_DEF.H NORTH/EAST/SOUTH/WEST)
    // =====================================================================

    /// <summary>Cardinal direction constants (<c>NORTH 0, EAST 1, SOUTH 2, WEST 3</c>).</summary>
    public enum Cardinal
    {
        North = 0,
        East = 1,
        South = 2,
        West = 3,
    }
}
