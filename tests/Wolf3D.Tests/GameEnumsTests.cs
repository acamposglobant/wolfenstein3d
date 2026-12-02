using Wolf3D.Core;

namespace Wolf3D.Tests;

/// <summary>
/// Verifies C# enum numeric values match the C compiler's implicit numbering
/// in WOLFSRC/WL_DEF.H exactly.
/// </summary>
public class GameEnumsTests
{
    [Fact]
    public void ControlDir_Matchescontroldir_t()
    {
        Assert.Equal(0, (int)GameEnums.ControlDir.North);
        Assert.Equal(1, (int)GameEnums.ControlDir.East);
        Assert.Equal(2, (int)GameEnums.ControlDir.South);
        Assert.Equal(3, (int)GameEnums.ControlDir.West);
    }

    [Fact]
    public void DoorType_Matchesdoor_t()
    {
        Assert.Equal(0, (int)GameEnums.DoorType.Normal);
        Assert.Equal(1, (int)GameEnums.DoorType.Lock1);
        Assert.Equal(2, (int)GameEnums.DoorType.Lock2);
        Assert.Equal(3, (int)GameEnums.DoorType.Lock3);
        Assert.Equal(4, (int)GameEnums.DoorType.Lock4);
        Assert.Equal(5, (int)GameEnums.DoorType.Elevator);
    }

    [Fact]
    public void ActiveType_Matchesactivetype_WithNegativeBadObject()
    {
        Assert.Equal(-1, (int)GameEnums.ActiveType.BadObject);
        Assert.Equal(0, (int)GameEnums.ActiveType.No);
        Assert.Equal(1, (int)GameEnums.ActiveType.Yes);
        Assert.Equal(2, (int)GameEnums.ActiveType.Always);
    }

    [Fact]
    public void ClassType_Matchesclasstype()
    {
        Assert.Equal(0, (int)GameEnums.ClassType.Nothing);
        Assert.Equal(1, (int)GameEnums.ClassType.PlayerObj);
        Assert.Equal(3, (int)GameEnums.ClassType.GuardObj);
        Assert.Equal(6, (int)GameEnums.ClassType.DogObj);
        Assert.Equal(7, (int)GameEnums.ClassType.BossObj);
        Assert.Equal(10, (int)GameEnums.ClassType.MachaHitlerObj);
        Assert.Equal(15, (int)GameEnums.ClassType.GhostObj);
        Assert.Equal(16, (int)GameEnums.ClassType.RealHitlerObj);
        Assert.Equal(20, (int)GameEnums.ClassType.RocketObj);
        Assert.Equal(28, (int)GameEnums.ClassType.SparkObj);
    }

    [Fact]
    public void StatType_Matchesstat_t()
    {
        Assert.Equal(0, (int)GameEnums.StatType.Dressing);
        Assert.Equal(1, (int)GameEnums.StatType.Block);
        Assert.Equal(2, (int)GameEnums.StatType.BoGibs);
        Assert.Equal(5, (int)GameEnums.StatType.BoKey1);
        Assert.Equal(8, (int)GameEnums.StatType.BoKey4);
        Assert.Equal(12, (int)GameEnums.StatType.BoCrown);
        Assert.Equal(16, (int)GameEnums.StatType.BoChaingun);
        Assert.Equal(20, (int)GameEnums.StatType.BoSpear);
    }

    [Fact]
    public void DirType_Matchesdirtype()
    {
        // 8-way compass order: E, NE, N, NW, W, SW, S, SE, then nodir
        Assert.Equal(0, (int)GameEnums.DirType.East);
        Assert.Equal(1, (int)GameEnums.DirType.NorthEast);
        Assert.Equal(2, (int)GameEnums.DirType.North);
        Assert.Equal(3, (int)GameEnums.DirType.NorthWest);
        Assert.Equal(4, (int)GameEnums.DirType.West);
        Assert.Equal(5, (int)GameEnums.DirType.SouthWest);
        Assert.Equal(6, (int)GameEnums.DirType.South);
        Assert.Equal(7, (int)GameEnums.DirType.SouthEast);
        Assert.Equal(8, (int)GameEnums.DirType.NoDir);
    }

    [Fact]
    public void EnemyType_Matchesenemy_t()
    {
        Assert.Equal(0, (int)GameEnums.EnemyType.Guard);
        Assert.Equal(1, (int)GameEnums.EnemyType.Officer);
        Assert.Equal(2, (int)GameEnums.EnemyType.Ss);
        Assert.Equal(3, (int)GameEnums.EnemyType.Dog);
        Assert.Equal(4, (int)GameEnums.EnemyType.Boss);
        Assert.Equal(7, (int)GameEnums.EnemyType.Hitler);
        Assert.Equal(21, (int)GameEnums.EnemyType.Death);

        // NUMENEMIES = 22 — the enum must have exactly 22 members
        Assert.Equal(GameConstants.NumEnemies, Enum.GetValues<GameEnums.EnemyType>().Length);
    }

    [Fact]
    public void WeaponType_Matchesweapontype()
    {
        Assert.Equal(0, (int)GameEnums.WeaponType.Knife);
        Assert.Equal(1, (int)GameEnums.WeaponType.Pistol);
        Assert.Equal(2, (int)GameEnums.WeaponType.Machinegun);
        Assert.Equal(3, (int)GameEnums.WeaponType.Chaingun);

        // NUMWEAPONS = 5 reserves a slot beyond wp_chaingun
        Assert.Equal(GameConstants.NumWeapons, Enum.GetValues<GameEnums.WeaponType>().Length + 1);
    }

    [Fact]
    public void Difficulty_Matchesgd_enum()
    {
        Assert.Equal(0, (int)GameEnums.Difficulty.Baby);
        Assert.Equal(1, (int)GameEnums.Difficulty.Easy);
        Assert.Equal(2, (int)GameEnums.Difficulty.Medium);
        Assert.Equal(3, (int)GameEnums.Difficulty.Hard);
    }

    [Fact]
    public void ExitType_Matchesexit_t()
    {
        Assert.Equal(0, (int)GameEnums.ExitType.StillPlaying);
        Assert.Equal(1, (int)GameEnums.ExitType.Completed);
        Assert.Equal(2, (int)GameEnums.ExitType.Died);
        Assert.Equal(6, (int)GameEnums.ExitType.Victorious);
        Assert.Equal(9, (int)GameEnums.ExitType.SecretLevel);
    }

    [Fact]
    public void DoorAction_MatchesdoorstructAction()
    {
        // enum {dr_open, dr_closed, dr_opening, dr_closing}
        Assert.Equal(0, (int)GameEnums.DoorAction.Open);
        Assert.Equal(1, (int)GameEnums.DoorAction.Closed);
        Assert.Equal(2, (int)GameEnums.DoorAction.Opening);
        Assert.Equal(3, (int)GameEnums.DoorAction.Closing);
    }

    [Fact]
    public void ButtonType_Matchesbt_Enum()
    {
        Assert.Equal(-1, (int)GameEnums.ButtonType.NoButton);
        Assert.Equal(0, (int)GameEnums.ButtonType.Attack);
        Assert.Equal(1, (int)GameEnums.ButtonType.Strafe);
        Assert.Equal(2, (int)GameEnums.ButtonType.Run);
        Assert.Equal(3, (int)GameEnums.ButtonType.Use);
        Assert.Equal(4, (int)GameEnums.ButtonType.ReadyKnife);
        Assert.Equal(5, (int)GameEnums.ButtonType.ReadyPistol);
        Assert.Equal(6, (int)GameEnums.ButtonType.ReadyMachinegun);
        Assert.Equal(7, (int)GameEnums.ButtonType.ReadyChaingun);

        // NUMBUTTONS = 8 covers bt_attack..bt_readychaingun
        Assert.Equal(GameConstants.NumButtons, Enum.GetValues<GameEnums.ButtonType>().Length - 1);
    }

    [Fact]
    public void KeyFlags_MatchGiveKeyBitSemantics()
    {
        // WL_AGENT.C GiveKey: gamestate.keys |= (1 << key), key = itemnumber - bo_key1
        Assert.Equal(0, (int)GameEnums.KeyFlags.None);
        Assert.Equal(1, (int)GameEnums.KeyFlags.Gold);
        Assert.Equal(2, (int)GameEnums.KeyFlags.Silver);
        Assert.Equal(4, (int)GameEnums.KeyFlags.Key3);
        Assert.Equal(8, (int)GameEnums.KeyFlags.Key4);
    }

    [Fact]
    public void Cardinal_MatchesNorthEastSouthWestDefines()
    {
        Assert.Equal(0, (int)GameEnums.Cardinal.North);
        Assert.Equal(1, (int)GameEnums.Cardinal.East);
        Assert.Equal(2, (int)GameEnums.Cardinal.South);
        Assert.Equal(3, (int)GameEnums.Cardinal.West);
    }
}
