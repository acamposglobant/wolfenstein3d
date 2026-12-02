using Wolf3D.Assets;

namespace Wolf3D.Tests;

/// <summary>
/// End-to-end integration tests over a complete .WL6 asset set. These run
/// only when the proprietary .WL6 files are present (locally via
/// WOLF3D_ASSETS_DIR or the repo root); CI runners skip them cleanly.
/// </summary>
public class Wolf3DAssetSetTests
{
    private static readonly string? AssetsDir = ResolveAssetsDir();

    private static string? ResolveAssetsDir()
    {
        // 1. Explicit override
        var env = Environment.GetEnvironmentVariable("WOLF3D_ASSETS_DIR");
        if (env is not null && Directory.Exists(env))
            return env;

        // 2. Repo-root assets/ directory (gitignored)
        var candidates = new[]
        {
            Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "assets"),
            Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."),
        };
        foreach (var candidate in candidates)
        {
            var full = Path.GetFullPath(candidate);
            if (Wolf3DAssetSet.GetMissingFiles(full).Count == 0)
                return full;
        }
        return null;
    }

    private static bool AssetsAvailable => AssetsDir is not null;

    [Fact]
    public void Load_MissingDirectory_ListsAllMissingFiles()
    {
        var missing = Wolf3DAssetSet.GetMissingFiles(Path.GetTempPath());
        // Temp dir has no .WL6 files: all 8 required files are missing
        Assert.Equal(Wolf3DAssetSet.RequiredFiles.Length, missing.Count);
    }

    [Fact]
    public void Load_EmptyDirectory_ThrowsWithDiagnostics()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"wolf3d-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        try
        {
            var ex = Assert.Throws<FileNotFoundException>(() => Wolf3DAssetSet.Load(dir));
            Assert.Contains("MAPHEAD.WL6", ex.Message);
            Assert.Contains("AUDIOT.WL6", ex.Message);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    // ---------------- End-to-end (requires real .WL6 data) ----------------

    [Fact]
    public void FullAssetSet_All60LevelsLoad_WhenAssetsPresent()
    {
        if (!AssetsAvailable) return;

        var assets = Wolf3DAssetSet.Load(AssetsDir!);

        // All 60 registered levels load with valid 64x64 planes
        Assert.Equal(60, assets.Levels.Count);
        foreach (var level in assets.Levels)
        {
            Assert.Equal(64, level.Width);
            Assert.Equal(64, level.Height);
            Assert.False(string.IsNullOrWhiteSpace(level.Name));
            Assert.Equal(4096, level.WallPlane.Length);
            Assert.Equal(4096, level.ObjectPlane.Length);
            Assert.Equal(4096, level.OtherPlane.Length);
            // Every level has walls and a player spawn (tile 19)
            Assert.Contains(level.WallPlane, t => t != 0);
            Assert.Contains(level.ObjectPlane, t => t == 19);
        }
    }

    [Fact]
    public void FullAssetSet_VswapCounts_WhenAssetsPresent()
    {
        if (!AssetsAvailable) return;

        var assets = Wolf3DAssetSet.Load(AssetsDir!);

        // Registered WL6 VSWAP: 144 walls, sprites, digitized sounds
        Assert.Equal(144, assets.Vswap.WallCount);
        Assert.True(assets.Vswap.SpriteCount > 0);
        Assert.True(assets.Vswap.SoundPageCount > 0);

        // Wall page 0 is a full 4096-byte indexed page
        Assert.Equal(4096, assets.Vswap.GetWallPage(0).Length);

        // First sprite decodes with valid column range
        var sprite = assets.Vswap.GetSpritePage(0);
        Assert.InRange(sprite.LeftPix, 0, 63);
        Assert.InRange(sprite.RightPix, sprite.LeftPix, 63);

        // Digitized sound 0 reassembles to non-empty PCM
        Assert.True(assets.Vswap.GetSoundPage(0).Length > 0);
    }

    [Fact]
    public void FullAssetSet_VgagraphDecodes_WhenAssetsPresent()
    {
        if (!AssetsAvailable) return;

        var assets = Wolf3DAssetSet.Load(AssetsDir!);

        // STRUCTPIC pictable with 132 pictures
        var picTable = assets.Vgagraph.GetPicTable();
        Assert.Equal(GraphicChunk.NumPics, picTable.Length);

        // First picture de-planarizes to its pictable dimensions
        var pic = assets.Vgagraph.GetPicture(0);
        Assert.Equal(picTable[0].Width, pic.Width);
        Assert.Equal(picTable[0].Height, pic.Height);

        // Fonts parse (2 fonts at STARTFONT=1)
        var font = assets.Vgagraph.GetFontAt(GraphicChunk.StartFont);
        Assert.Equal(256, font.Location.Length);

        // GAMEPAL palette (last chunk) has 256 6-bit colors
        var palette = assets.Vgagraph.GetGamePalette();
        Assert.Equal(768, palette.Components.Length);
        Assert.All(palette.Components, c => Assert.InRange(c, 0, 63));

        // ENDART text lumps (STARTEXTERNS..) decode to non-empty ASCII
        var endart = assets.Vgagraph.GetChunk(GraphicChunk.StartExterns);
        Assert.True(endart.Length > 0);
    }

    [Fact]
    public void FullAssetSet_AudioDecodes_WhenAssetsPresent()
    {
        if (!AssetsAvailable) return;

        var assets = Wolf3DAssetSet.Load(AssetsDir!);

        // PC speaker SFX via SoundName enum
        var pc = assets.Audio.GetPcSound(SoundName.HitWall);
        Assert.True(pc.Length > 0);

        // AdLib SFX with 16-byte instrument
        var adlib = assets.Audio.GetAdLibSound(SoundName.PushWall);
        Assert.Equal(16, adlib.Instrument.Length);

        // All 27 MusicTrack IMF songs decode
        for (int i = 0; i < (int)MusicTrack.LastMusic; i++)
        {
            var track = assets.Audio.GetMusic((MusicTrack)i);
            Assert.True(track.Commands.Length > 0, $"Music track {i} has no commands");
        }
    }

    [Fact]
    public void FullAssetSet_RlewTag_IsAbcd_WhenAssetsPresent()
    {
        if (!AssetsAvailable) return;

        var assets = Wolf3DAssetSet.Load(AssetsDir!);
        Assert.Equal(0xABCD, assets.RlewTag);
    }
}
