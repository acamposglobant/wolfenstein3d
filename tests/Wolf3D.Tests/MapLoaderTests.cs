using System.Buffers.Binary;
using System.Text;
using Wolf3D.Assets;

namespace Wolf3D.Tests;

/// <summary>
/// Tests for the MAPHEAD/GAMEMAPS parser (CAL_SetupMapFile / CA_CacheMap,
/// ID_CA.C:942/1428) using synthetic binary fixtures.
/// </summary>
public class MapLoaderTests
{
    private const ushort RlewTag = 0xABCD;

    // ---------------- Fixture builders ----------------

    private static byte[] BuildMapHead(ushort rlewTag, params int?[] offsets)
    {
        var bytes = new byte[2 + MapLoader.NumMaps * 4];
        BinaryPrimitives.WriteUInt16LittleEndian(bytes, rlewTag);
        for (int i = 0; i < offsets.Length; i++)
        {
            int value = offsets[i] ?? unchecked((int)0xFFFFFFFF);
            BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(2 + i * 4, 4), value);
        }
        return bytes;
    }

    private static void WriteMapHeader(
        byte[] gameMaps, int offset, string name,
        int[] planeStart, ushort[] planeLength, int width = 64, int height = 64)
    {
        for (int i = 0; i < 3; i++)
            BinaryPrimitives.WriteInt32LittleEndian(gameMaps.AsSpan(offset + i * 4, 4), planeStart[i]);
        for (int i = 0; i < 3; i++)
            BinaryPrimitives.WriteUInt16LittleEndian(gameMaps.AsSpan(offset + 12 + i * 2, 2), planeLength[i]);
        BinaryPrimitives.WriteUInt16LittleEndian(gameMaps.AsSpan(offset + 18, 2), (ushort)width);
        BinaryPrimitives.WriteUInt16LittleEndian(gameMaps.AsSpan(offset + 20, 2), (ushort)height);

        var nameBytes = new byte[16];
        Encoding.ASCII.GetBytes(name).AsSpan().CopyTo(nameBytes);
        nameBytes.CopyTo(gameMaps, offset + 22);

        Encoding.ASCII.GetBytes("!ID!").CopyTo(gameMaps, offset + 38);
    }

    /// <summary>
    /// Builds a compressed plane chunk: [carmackSize:word][carmack stream],
    /// where the carmack stream expands to [size:word][RLEW stream].
    /// </summary>
    private static byte[] BuildPlaneChunk(ushort[] planeWords, ushort rlewTag)
    {
        // RLEW-compress: collapse 3+ repeats into (tag, count, value)
        var rlew = new List<ushort> { (ushort)(planeWords.Length * 2) }; // size prefix
        int i = 0;
        while (i < planeWords.Length)
        {
            int run = 1;
            while (i + run < planeWords.Length && planeWords[i + run] == planeWords[i] && run < 0xFFFF)
                run++;
            if (run >= 3 && planeWords[i] != rlewTag)
            {
                rlew.Add(rlewTag);
                rlew.Add((ushort)run);
                rlew.Add(planeWords[i]);
            }
            else
            {
                for (int j = 0; j < run; j++)
                    rlew.Add(planeWords[i]);
            }
            i += run;
        }

        // Carmack-compress using literals + escapes only (valid Carmack output)
        var carmack = new List<byte>();
        foreach (ushort w in rlew)
        {
            byte high = (byte)(w >> 8);
            byte low = (byte)(w & 0xFF);
            if (high == 0xA7 || high == 0xA8)
            {
                carmack.Add(0x00);
                carmack.Add(high);
                carmack.Add(low);
            }
            else
            {
                carmack.Add(low);
                carmack.Add(high);
            }
        }

        int expandedSize = rlew.Count * 2;
        var chunk = new List<byte>
        {
            (byte)(expandedSize & 0xFF),
            (byte)(expandedSize >> 8)
        };
        chunk.AddRange(carmack);
        return chunk.ToArray();
    }

    /// <summary>
    /// Builds a complete synthetic GAMEMAPS with one level whose three planes
    /// decode to the given word arrays.
    /// </summary>
    private static (byte[] MapHead, byte[] GameMaps) BuildSingleLevelFixture(
        ushort[] walls, ushort[] objects, ushort[] others, string name = "E1L1")
    {
        var gameMaps = new List<byte>();
        gameMaps.AddRange(Encoding.ASCII.GetBytes("TED5v1.0"));

        int headerOffset = 8;
        int plane0Offset = headerOffset + MapLoader.MapHeaderSize;
        var chunk0 = BuildPlaneChunk(walls, RlewTag);
        var chunk1 = BuildPlaneChunk(objects, RlewTag);
        var chunk2 = BuildPlaneChunk(others, RlewTag);
        int plane1Offset = plane0Offset + chunk0.Length;
        int plane2Offset = plane1Offset + chunk1.Length;

        var gameMapsBytes = new byte[plane2Offset + chunk2.Length];
        Encoding.ASCII.GetBytes("TED5v1.0").CopyTo(gameMapsBytes, 0);
        WriteMapHeader(gameMapsBytes, headerOffset, name,
            new[] { plane0Offset, plane1Offset, plane2Offset },
            new ushort[] { (ushort)chunk0.Length, (ushort)chunk1.Length, (ushort)chunk2.Length });
        chunk0.CopyTo(gameMapsBytes, plane0Offset);
        chunk1.CopyTo(gameMapsBytes, plane1Offset);
        chunk2.CopyTo(gameMapsBytes, plane2Offset);

        int headerOffset2 = 8;
        var mapHead = BuildMapHead(RlewTag, headerOffset);
        return (mapHead, gameMapsBytes);
    }

    // ---------------- Basic loading ----------------

    [Fact]
    public void LoadLevel_SyntheticMap_DecodesAllPlanes()
    {
        var walls = new ushort[4096];
        var objects = new ushort[4096];
        var others = new ushort[4096];
        for (int i = 0; i < 4096; i++)
        {
            walls[i] = (ushort)(i % 100 == 0 ? 1 : 0);
            objects[i] = (ushort)(i == 1000 ? 19 : 0);
            others[i] = (ushort)(107 + (i % 37));
        }

        var (mapHead, gameMaps) = BuildSingleLevelFixture(walls, objects, others, "E1L1");
        var level = MapLoader.LoadLevel(mapHead, gameMaps, 0);

        Assert.NotNull(level);
        Assert.Equal(0, level!.Index);
        Assert.Equal("E1L1", level.Name);
        Assert.Equal(64, level.Width);
        Assert.Equal(64, level.Height);

        // Verify plane contents round-tripped exactly
        for (int i = 0; i < 4096; i++)
        {
            Assert.Equal(walls[i], level.WallPlane[i]);
            Assert.Equal(objects[i], level.ObjectPlane[i]);
            Assert.Equal(others[i], level.OtherPlane[i]);
        }
    }

    [Fact]
    public void LoadLevel_TileAccessors_MatchRowMajorIndexing()
    {
        var walls = new ushort[4096];
        walls[3 * 64 + 5] = 42; // (x=5, y=3)
        var objects = new ushort[4096];
        var others = new ushort[4096];

        var (mapHead, gameMaps) = BuildSingleLevelFixture(walls, objects, others, "T");
        var level = MapLoader.LoadLevel(mapHead, gameMaps, 0)!;

        Assert.Equal(42, level.GetWall(5, 3));
        Assert.Equal(0, level.GetWall(5, 4));
        Assert.Throws<ArgumentOutOfRangeException>(() => level.GetWall(64, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => level.GetWall(-1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => level.GetObject(64, 64));
        Assert.True(level.InBounds(63, 63));
        Assert.False(level.InBounds(64, 0));
    }

    [Fact]
    public void LoadLevel_UnusedSlots_ReturnNullAndAreSkipped()
    {
        var walls = new ushort[4096];
        var (mapHead, gameMaps) = BuildSingleLevelFixture(walls, walls, walls, "ONLY");

        // Slot 0 used, slots 1-2 unused ($FFFFFFFF), slot 3 = 0
        var mapHead2 = BuildMapHead(RlewTag, 8, null, null, 0);
        // Overwrite slot 0's offset with the real one
        BinaryPrimitives.WriteInt32LittleEndian(
            mapHead2.AsSpan(2, 4), 8);

        Assert.Null(MapLoader.LoadLevel(mapHead2, gameMaps, 1));
        Assert.Null(MapLoader.LoadLevel(mapHead2, gameMaps, 3));
        Assert.NotNull(MapLoader.LoadLevel(mapHead2, gameMaps, 0));
    }

    [Fact]
    public void LoadLevel_NullTerminatedName_IsTrimmed()
    {
        var (mapHead, gameMaps) = BuildSingleLevelFixture(
            new ushort[4096], new ushort[4096], new ushort[4096], "E1L2");
        var level = MapLoader.LoadLevel(mapHead, gameMaps, 0);

        Assert.Equal("E1L2", level!.Name);
    }

    [Fact]
    public void LoadLevel_NameFillsAll16Bytes_IsHandled()
    {
        // 16-char name with no null terminator
        var walls = new ushort[4096];
        var (mapHead, gameMaps) = BuildSingleLevelFixture(walls, walls, walls, "ABCDEFGHIJKLMNOP");
        var level = MapLoader.LoadLevel(mapHead, gameMaps, 0);

        Assert.Equal(16, level!.Name.Length);
    }

    [Fact]
    public void GetRlewTag_ReturnsMapHeadTag()
    {
        var (mapHead, _) = BuildSingleLevelFixture(new ushort[4096], new ushort[4096], new ushort[4096], "X");
        Assert.Equal(RlewTag, MapLoader.GetRlewTag(mapHead));
    }

    // ---------------- Malformed input ----------------

    [Fact]
    public void LoadLevel_MapHeadTooSmall_Throws()
    {
        Assert.Throws<MapFormatException>(
            () => MapLoader.LoadLevel(new byte[10], new byte[100], 0));
    }

    [Fact]
    public void LoadLevel_IndexOutOfRange_Throws()
    {
        var (mapHead, gameMaps) = BuildSingleLevelFixture(
            new ushort[4096], new ushort[4096], new ushort[4096], "X");
        Assert.Throws<ArgumentOutOfRangeException>(
            () => MapLoader.LoadLevel(mapHead, gameMaps, 60));
    }

    [Fact]
    public void LoadLevel_BadMapSignature_Throws()
    {
        var gameMaps = new List<byte>();
        gameMaps.AddRange(Encoding.ASCII.GetBytes("TED5v1.0"));
        // Header with wrong signature
        var header = new byte[42];
        Encoding.ASCII.GetBytes("?ID!").CopyTo(header, 36);
        gameMaps.AddRange(header);

        var mapHead = BuildMapHead(RlewTag, 8);
        Assert.Throws<MapFormatException>(
            () => MapLoader.LoadLevel(mapHead, gameMaps.ToArray(), 0));
    }

    [Fact]
    public void LoadLevel_BadTedSignature_Throws()
    {
        var mapHead = BuildMapHead(RlewTag, 8);
        var gameMaps = new byte[1000]; // zeros — no TED5v1.0 signature

        Assert.Throws<MapFormatException>(
            () => MapLoader.LoadLevel(mapHead, gameMaps, 0));
    }

    [Fact]
    public void LoadLevel_HeaderPastEndOfFile_Throws()
    {
        var mapHead = BuildMapHead(RlewTag, 1_000_000);
        var gameMaps = Encoding.ASCII.GetBytes("TED5v1.0");

        Assert.Throws<MapFormatException>(
            () => MapLoader.LoadLevel(mapHead, gameMaps, 0));
    }

    [Fact]
    public void LoadLevel_PlaneDataPastEndOfFile_Throws()
    {
        // Header claims plane data at an offset beyond the file
        var walls = new ushort[4096];
        var (mapHead, gameMaps) = BuildSingleLevelFixture(walls, walls, walls, "X");

        // Corrupt plane 0 start to a huge offset
        int headerOffset = BinaryPrimitives.ReadInt32LittleEndian(mapHead.AsSpan(2, 4));
        BinaryPrimitives.WriteInt32LittleEndian(
            gameMaps.AsSpan(headerOffset, 4), gameMaps.Length + 1000);

        Assert.Throws<MapFormatException>(() => MapLoader.LoadLevel(mapHead, gameMaps, 0));
    }

    // ---------------- Optional real-data integration test ----------------

    private static readonly string AssetsDir =
        Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "assets");

    private static bool RealMapAssetsAvailable =>
        File.Exists(Path.Combine(AssetsDir, "MAPHEAD.WL6")) &&
        File.Exists(Path.Combine(AssetsDir, "GAMEMAPS.WL6"));

    [Fact]
    public void LoadAll_RealRegisteredMaps_WhenAssetsPresent()
    {
        if (!RealMapAssetsAvailable)
        {
            // Proprietary .WL6 assets are gitignored; CI skips this test.
            return;
        }

        var mapHead = File.ReadAllBytes(Path.Combine(AssetsDir, "MAPHEAD.WL6"));
        var gameMaps = File.ReadAllBytes(Path.Combine(AssetsDir, "GAMEMAPS.WL6"));

        Assert.Equal(0xABCD, MapLoader.GetRlewTag(mapHead));

        var levels = MapLoader.LoadAll(mapHead, gameMaps);

        // Registered WL6: all 60 slots valid
        Assert.Equal(60, levels.Count);
        foreach (var level in levels)
        {
            Assert.Equal(64, level.Width);
            Assert.Equal(64, level.Height);
            Assert.False(string.IsNullOrWhiteSpace(level.Name));
            // Every level must have at least one wall tile and a spawn point
            Assert.Contains(level.WallPlane, t => t != 0);
            Assert.Contains(level.ObjectPlane, t => t == 19); // player spawn
        }
    }
}
