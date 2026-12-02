using System.Buffers.Binary;

namespace Wolf3D.Assets;

/// <summary>
/// Loads a complete registered Wolfenstein 3D (.WL6) asset set from a data
/// directory: MAPHEAD/GAMEMAPS, VSWAP, VGADICT/VGAHEAD/VGAGRAPH, and
/// AUDIOHED/AUDIOT — in one cohesive entry point.
/// </summary>
public sealed class Wolf3DAssetSet
{
    /// <summary>Required .WL6 file names.</summary>
    public static readonly string[] RequiredFiles =
    {
        "MAPHEAD.WL6", "GAMEMAPS.WL6", "VSWAP.WL6",
        "VGADICT.WL6", "VGAHEAD.WL6", "VGAGRAPH.WL6",
        "AUDIOHED.WL6", "AUDIOT.WL6"
    };

    /// <summary>All 60 levels (unused slots skipped).</summary>
    public IReadOnlyList<LevelMap> Levels { get; }

    /// <summary>The VSWAP archive (walls, sprites, digitized sounds).</summary>
    public VswapArchive Vswap { get; }

    /// <summary>The VGAGRAPH archive (fonts, pics, palettes).</summary>
    public VgagraphArchive Vgagraph { get; }

    /// <summary>The AUDIOT archive (PC/AdLib/digi/IMF).</summary>
    public AudioArchive Audio { get; }

    /// <summary>The RLEW tag from MAPHEAD (0xABCD for .WL6).</summary>
    public ushort RlewTag { get; }

    private Wolf3DAssetSet(IReadOnlyList<LevelMap> levels, VswapArchive vswap,
        VgagraphArchive vgagraph, AudioArchive audio, ushort rlewTag)
    {
        Levels = levels;
        Vswap = vswap;
        Audio = audio;
        Vgagraph = vgagraph;
        RlewTag = rlewTag;
    }

    /// <summary>
    /// Loads all game assets from <paramref name="directory"/>. Throws
    /// <see cref="FileNotFoundException"/> listing every missing file.
    /// </summary>
    public static Wolf3DAssetSet Load(string directory)
    {
        var missing = RequiredFiles.Where(f => !File.Exists(Path.Combine(directory, f))).ToArray();
        if (missing.Length > 0)
            throw new FileNotFoundException(
                $"Missing .WL6 asset files in '{directory}': {string.Join(", ", missing)}");

        byte[] Read(string name) => File.ReadAllBytes(Path.Combine(directory, name));

        var mapHead = Read("MAPHEAD.WL6");
        var gameMaps = Read("GAMEMAPS.WL6");
        var vswap = VswapArchive.Load(Read("VSWAP.WL6"));
        var vgagraph = VgagraphArchive.Load(Read("VGAHEAD.WL6"), Read("VGADICT.WL6"), Read("VGAGRAPH.WL6"));
        var audio = AudioArchive.Load(Read("AUDIOHED.WL6"), Read("AUDIOT.WL6"));

        var levels = MapLoader.LoadAll(mapHead, gameMaps);
        return new Wolf3DAssetSet(levels, vswap, vgagraph, audio, MapLoader.GetRlewTag(mapHead));
    }

    /// <summary>
    /// Returns the list of missing required files in
    /// <paramref name="directory"/> (empty when the set is complete).
    /// </summary>
    public static IReadOnlyList<string> GetMissingFiles(string directory) =>
        RequiredFiles.Where(f => !File.Exists(Path.Combine(directory, f))).ToArray();
}
