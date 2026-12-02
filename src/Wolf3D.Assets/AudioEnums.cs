namespace Wolf3D.Assets;

/// <summary>
/// Audio chunk layout constants and sound/music indices from
/// WOLFSRC/AUDIOWL6.H (registered Wolfenstein 3D .WL6).
/// </summary>
public static class AudioEnums
{
    /// <summary>Number of PC/AdLib/digitized sound slots per bank (NUMSOUNDS).</summary>
    public const int NumSounds = 87;

    /// <summary>Total AUDIOT chunk count (NUMSNDCHUNKS).</summary>
    public const int NumSndChunks = 288;

    /// <summary>Base chunk offset of the PC speaker SFX bank.</summary>
    public const int StartPcSounds = 0;

    /// <summary>Base chunk offset of the AdLib SFX bank (STARTADLIBSOUNDS).</summary>
    public const int StartAdLibSounds = 87;

    /// <summary>Base chunk offset of the digitized sound bank (STARTDIGISOUNDS).</summary>
    public const int StartDigiSounds = 174;

    /// <summary>Base chunk offset of the IMF music bank (STARTMUSIC).</summary>
    public const int StartMusic = 261;

    /// <summary>Number of music tracks (LASTMUSIC).</summary>
    public const int LastMusic = 27;
}

/// <summary>
/// Sound effect indices (soundnames enum, AUDIOWL6.H:14). Values 0..86;
/// <see cref="LastSound"/> = 87 = NUMSOUNDS.
/// </summary>
public enum SoundName
{
    HitWall = 0,
    SelectWpn,
    SelectItem,
    Heartbeat,
    MoveGun2,
    MoveGun1,
    NoWay,
    NaziHitPlayer,
    SchabbsThrow,
    PlayerDeath,
    DogDeath,
    AtkGatling,
    GetKey,
    NoItem,
    Walk1,
    Walk2,
    TakeDamage,
    GameOver,
    OpenDoor,
    CloseDoor,
    DoNothing,
    Halt,
    DeathScream2,
    AtkKnife,
    AtkPistol,
    DeathScream3,
    AtkMachineGun,
    HitEnemy,
    ShootDoor,
    DeathScream1,
    GetMachine,
    GetAmmo,
    Shoot,
    Health1,
    Health2,
    Bonus1,
    Bonus2,
    Bonus3,
    GetGatling,
    EscPressed,
    LevelDone,
    DogBark,
    EndBonus1,
    EndBonus2,
    Bonus1Up,
    Bonus4,
    PushWall,
    NoBonus,
    Percent100,
    BossActive,
    Mutti,
    SchutzAd,
    AhhhG,
    Dies,
    Eva,
    GutenTag,
    Leben,
    Scheist,
    NaziFire,
    BossFire,
    SsFire,
    Slurpie,
    TotHund,
    MeinGott,
    SchabbsHa,
    HitlerHa,
    Spion,
    NeinSovas,
    DogAttack,
    Flamethrower,
    MechStep,
    Goobs,
    Yeah,
    DeathScream4,
    DeathScream5,
    DeathScream6,
    DeathScream7,
    DeathScream8,
    DeathScream9,
    Donner,
    Eine,
    Erlauben,
    Kein,
    Mein,
    Roses,
    MissileFire,
    MissileHit,
    LastSound = 87
}

/// <summary>
/// Music track indices (musicnames enum, AUDIOWL6.H:116). Values 0..26;
/// <see cref="LastMusic"/> = 27.
/// </summary>
public enum MusicTrack
{
    Corner = 0,
    Dungeon,
    WarMarch,
    GetThem,
    Headache,
    HitlWltz,
    IntroCw3,
    NaziNor,
    NaziOmi,
    Pow,
    Salute,
    Searchn,
    Suspense,
    Victors,
    Wonderin,
    FunkYou,
    EndLevel,
    GoingAft,
    Pregnant,
    Ultimate,
    NaziRap,
    ZeroHour,
    Twelfth,
    Roster,
    UraHero,
    VicMarch,
    PacMan,
    LastMusic = 27
}
