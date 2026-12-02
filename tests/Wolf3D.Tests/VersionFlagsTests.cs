using Wolf3D.Core;

namespace Wolf3D.Tests;

/// <summary>
/// Verifies the C# encoding of WOLFSRC/VERSION.H matches the audited
/// as-shipped 1992 build configuration (registered Wolf3D / GOODTIMES).
/// </summary>
public class VersionFlagsTests
{
    [Fact]
    public void RegisteredBuild_IsSelected_GoodTimesDefined()
    {
        // VERSION.H: #define GOODTIMES
        Assert.True(VersionFlags.GoodTimes);
    }

    [Fact]
    public void SpearOfDestiny_IsNotSelected()
    {
        // VERSION.H: //#define SPEAR
        Assert.False(VersionFlags.Spear);
    }

    [Fact]
    public void SharewareUpload_IsNotSelected()
    {
        // VERSION.H: //#define UPLOAD
        Assert.False(VersionFlags.Upload);
    }

    [Fact]
    public void Japan_IsNotSelected()
    {
        // VERSION.H: //#define JAPAN
        Assert.False(VersionFlags.Japan);
    }

    [Fact]
    public void ExternalLumpFlags_MatchLegacyBuild()
    {
        // VERSION.H: #define ARTSEXTERN, #define DEMOSEXTERN
        Assert.True(VersionFlags.ArtsExtern);
        Assert.True(VersionFlags.DemosExtern);
    }

    [Fact]
    public void Carmacized_IsEnabled()
    {
        // VERSION.H: #define CARMACIZED — maps need Carmack decompression
        Assert.True(VersionFlags.Carmacized);
    }

    [Fact]
    public void DebugAndProfileFlags_AreDisabled()
    {
        // VERSION.H: //#define MYPROFILE, //#define DEBCHECK
        Assert.False(VersionFlags.MyProfile);
        Assert.False(VersionFlags.DebCheck);
    }

    [Fact]
    public void ReleaseDate_MatchesWLDefHeader()
    {
        // WL_DEF.H: YEAR 1992, MONTH 9, DAY 30
        Assert.Equal(1992, VersionFlags.Year);
        Assert.Equal(9, VersionFlags.Month);
        Assert.Equal(30, VersionFlags.Day);
    }

    [Fact]
    public void GameDataExtension_IsWl6_ForRegisteredBuild()
    {
        Assert.Equal("WL6", VersionFlags.GameDataExtension);
    }
}
