using System.Buffers.Binary;
using System.Runtime.InteropServices;
using System.Text;

namespace Wolf3D.Assets;

/// <summary>
/// Loads Wolfenstein 3D maps from MAPHEAD + GAMEMAPS/MAPTEMP file pairs.
/// Port of <c>CAL_SetupMapFile</c> (ID_CA.C:942) and <c>CA_CacheMap</c>
/// (ID_CA.C:1428) with the <c>maptype</c> header layout (ID_CA.H:11).
/// </summary>
/// <remarks>
/// <para>
/// <b>MAPHEAD</b> (e.g. <c>MAPHEAD.WL6</c>): <c>ushort RlewTag</c> followed
/// by <c>NUMMAPS (60)</c> 32-bit LE level header offsets. A negative offset
/// (<c>0xFFFFFFFF</c>) marks a sparse/unused slot; offset 0 is also unused.
/// </para>
/// <para>
/// <b>GAMEMAPS</b> (e.g. <c>GAMEMAPS.WL6</c>) begins with the 8-byte
/// <c>TED5v1.0</c> signature; each level header offset points to a 42-byte
/// <c>maptype</c> record: three 32-bit <c>planestart</c> offsets, three
/// 16-bit <c>planelength</c> compressed sizes, 16-bit <c>width</c>,
/// 16-bit <c>height</c>, a 16-byte null-terminated ASCII name, and the
/// 4-byte <c>"!ID!"</c> signature.
/// </para>
/// <para>
/// Each plane chunk is stored as a 2-byte Carmack expanded-size prefix
/// followed by the Carmack stream; expanding it yields an RLEW stream whose
/// first word is (redundantly) the expanded size, and the remainder
/// decompresses via <see cref="RlewDecoder"/> into
/// <c>width × height</c> words.
/// </para>
/// </remarks>
public static class MapLoader
{
    /// <summary>Number of map slots in MAPHEAD (ID_CA.H NUMMAPS).</summary>
    public const int NumMaps = 60;

    /// <summary>Size of the 42-byte maptype header (ID_CA.H).</summary>
    public const int MapHeaderSize = 42;

    /// <summary>The 8-byte signature at the start of GAMEMAPS.</summary>
    public const string TedSignature = "TED5v1.0";

    /// <summary>The "!ID!" signature at the end of each maptype header.</summary>
    public const string MapSignature = "!ID!";

    /// <summary>
    /// Loads all levels referenced by <paramref name="mapHead"/> from
    /// <paramref name="gameMaps"/>. Unused slots (offset ≤ 0) are skipped.
    /// </summary>
    /// <param name="mapHead">Contents of MAPHEAD.WL6 (RLEW tag + 60 offsets).</param>
    /// <param name="gameMaps">Contents of GAMEMAPS.WL6 (or MAPTEMP.WL6).</param>
    /// <returns>All valid levels, in slot order.</returns>
    public static IReadOnlyList<LevelMap> LoadAll(ReadOnlySpan<byte> mapHead, ReadOnlySpan<byte> gameMaps)
    {
        ValidateMapHeadSize(mapHead);
        ValidateTedSignature(gameMaps);

        var levels = new List<LevelMap>(NumMaps);
        for (int i = 0; i < NumMaps; i++)
        {
            int offset = BinaryPrimitives.ReadInt32LittleEndian(mapHead.Slice(2 + i * 4, 4));
            if (offset <= 0)
                continue; // sparse/unused slot ($FFFFFFFF or 0)

            levels.Add(LoadLevel(mapHead, gameMaps, i)!);
        }
        return levels;
    }

    /// <summary>
    /// Loads a single level by index. Returns null if the slot is unused
    /// (offset ≤ 0 in MAPHEAD).
    /// </summary>
    public static LevelMap? LoadLevel(ReadOnlySpan<byte> mapHead, ReadOnlySpan<byte> gameMaps, int index)
    {
        ValidateMapHeadSize(mapHead);
        if (index < 0 || index >= NumMaps)
            throw new ArgumentOutOfRangeException(nameof(index), $"Map index {index} outside [0, {NumMaps}).");

        int offset = BinaryPrimitives.ReadInt32LittleEndian(mapHead.Slice(2 + index * 4, 4));
        if (offset <= 0)
            return null; // unused slot ($FFFFFFFF or 0)

        var header = ParseMapHeader(gameMaps, offset);
        ushort rlewTag = BinaryPrimitives.ReadUInt16LittleEndian(mapHead);
        ushort[][] planes = DecompressPlanes(gameMaps, header, rlewTag);

        return new LevelMap(index, header.Name, planes[0], planes[1], planes[2]);
    }

    /// <summary>Gets the RLEW tag from the MAPHEAD header.</summary>
    public static ushort GetRlewTag(ReadOnlySpan<byte> mapHead)
    {
        ValidateMapHeadSize(mapHead);
        return BinaryPrimitives.ReadUInt16LittleEndian(mapHead);
    }

    // ---------------- internals ----------------

    private static void ValidateMapHeadSize(ReadOnlySpan<byte> mapHead)
    {
        int required = 2 + NumMaps * 4;
        if (mapHead.Length < required)
            throw new MapFormatException(
                $"MAPHEAD too small: {mapHead.Length} bytes, need {required} (RLEW tag + {NumMaps} offsets).");
    }

    private static void ValidateTedSignature(ReadOnlySpan<byte> gameMaps)
    {
        if (gameMaps.Length < TedSignature.Length)
            throw new MapFormatException($"GAMEMAPS too small ({gameMaps.Length} bytes).");

        string signature = Encoding.ASCII.GetString(gameMaps.Slice(0, 8));
        if (signature != TedSignature)
            throw new MapFormatException(
                $"Bad GAMEMAPS signature '{signature}' (expected \"{TedSignature}\").");
    }

    private static (string Name, int[] PlaneStart, int[] PlaneLength, int Width, int Height) ParseMapHeader(
        ReadOnlySpan<byte> gameMaps, int offset)
    {
        if (offset + MapHeaderSize > gameMaps.Length)
            throw new MapFormatException(
                $"Map header at offset {offset} extends past end of GAMEMAPS ({gameMaps.Length} bytes).");

        var planeStart = new int[3];
        for (int i = 0; i < 3; i++)
            planeStart[i] = BinaryPrimitives.ReadInt32LittleEndian(gameMaps.Slice(offset + i * 4, 4));

        var planeLength = new int[3];
        for (int i = 0; i < 3; i++)
            planeLength[i] = BinaryPrimitives.ReadUInt16LittleEndian(gameMaps.Slice(offset + 12 + i * 2, 2));

        int width = BinaryPrimitives.ReadUInt16LittleEndian(gameMaps.Slice(offset + 18, 2));
        int height = BinaryPrimitives.ReadUInt16LittleEndian(gameMaps.Slice(offset + 20, 2));

        // 16-byte null-terminated ASCII name at offset+22
        var nameBytes = gameMaps.Slice(offset + 22, 16).ToArray();
        int nullPos = Array.IndexOf(nameBytes, (byte)0);
        string name = nullPos >= 0
            ? Encoding.ASCII.GetString(nameBytes, 0, nullPos)
            : Encoding.ASCII.GetString(nameBytes);

        // Signature "!ID!" at offset+38
        string signature = Encoding.ASCII.GetString(gameMaps.Slice(offset + 38, 4));
        if (signature != MapSignature)
            throw new MapFormatException(
                $"Bad map signature '{signature}' at offset {offset} (expected \"{MapSignature}\").");

        return (name, planeStart, planeLength, width, height);
    }

    private static ushort[][] DecompressPlanes(
        ReadOnlySpan<byte> gameMaps,
        (string Name, int[] PlaneStart, int[] PlaneLength, int Width, int Height) header,
        ushort rlewTag)
    {
        int tileCount = header.Width * header.Height;
        var planes = new ushort[3][];

        for (int planeIndex = 0; planeIndex < 3; planeIndex++)
        {
            int start = header.PlaneStart[planeIndex];
            int compressedLength = header.PlaneLength[planeIndex];

            if (compressedLength <= 0)
                throw new MapFormatException($"Plane {planeIndex} has invalid compressed length {compressedLength}.");
            if (start + compressedLength > gameMaps.Length)
                throw new MapFormatException(
                    $"Plane {planeIndex} data at {start} (+{compressedLength}) extends past end of GAMEMAPS.");

            var compressed = gameMaps.Slice(start, compressedLength);

            // 2-byte Carmack expanded-size prefix, then the Carmack stream.
            int carmackExpandedSize = BinaryPrimitives.ReadUInt16LittleEndian(compressed);
            byte[] carmackExpanded = CarmackDecoder.Expand(compressed.Slice(2), carmackExpandedSize);

            // RLEW stream: first word redundantly repeats the expanded size.
            var rlewStream = carmackExpanded.AsSpan(2);

            var plane = new ushort[tileCount];
            RlewDecoder.Expand(rlewStream, MemoryMarshal.AsBytes(plane.AsSpan()), rlewTag);
            planes[planeIndex] = plane;
        }

        return planes;
    }
}
