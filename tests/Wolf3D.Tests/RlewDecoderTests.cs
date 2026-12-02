using System.Buffers.Binary;
using Wolf3D.Assets;

namespace Wolf3D.Tests;

/// <summary>
/// Tests for the RLEW decompressor port (CA_RLEWexpand, ID_CA.C:734).
/// </summary>
public class RlewDecoderTests
{
    private const ushort Tag = 0xABCD;

    private static byte[] Words(params ushort[] words)
    {
        var result = new byte[words.Length * 2];
        for (int i = 0; i < words.Length; i++)
            BinaryPrimitives.WriteUInt16LittleEndian(result.AsSpan(i * 2, 2), words[i]);
        return result;
    }

    // ---------------- Literal word sequences ----------------

    [Fact]
    public void Expand_LiteralWords_PassesThrough()
    {
        byte[] source = Words(0x0001, 0x1234, 0xFFFF);
        var dest = new byte[6];

        int written = RlewDecoder.Expand(source, dest, Tag);

        Assert.Equal(6, written);
        Assert.Equal(new byte[] { 0x01, 0x00, 0x34, 0x12, 0xFF, 0xFF }, dest);
    }

    [Fact]
    public void Expand_EmptyDestination_WritesNothing()
    {
        Assert.Equal(0, RlewDecoder.Expand(Words(0x0001), Span<byte>.Empty, Tag));
    }

    // ---------------- Compressed runs ----------------

    [Fact]
    public void Expand_TaggedRun_WritesValueCountTimes()
    {
        // Tag, count=4, value=0x0102 → four 0x0102 words
        byte[] source = Words(Tag, 4, 0x0102);
        var dest = new byte[8];

        int written = RlewDecoder.Expand(source, dest, Tag);

        Assert.Equal(8, written);
        // value 0x0102 little-endian = bytes 02 01, repeated 4×
        Assert.Equal(new byte[] { 0x02, 0x01, 0x02, 0x01, 0x02, 0x01, 0x02, 0x01 }, dest);
    }

    [Fact]
    public void Expand_CustomRlewTag_IsHonored()
    {
        // With tag 0x1234: literal 0xBEEF, then run(tag, count=2, value=0x7777)
        byte[] source = Words(0xBEEF, 0x1234, 2, 0x7777);
        var dest = new byte[6];

        int written = RlewDecoder.Expand(source, dest, 0x1234);

        // Words: BEEF 7777 7777
        Assert.Equal(6, written);
        Assert.Equal(
            new byte[] { 0xEF, 0xBE, 0x77, 0x77, 0x77, 0x77 }, dest);
    }

    [Fact]
    public void Expand_CustomTag_LiteralsThatEqualTagValues_AreRuns()
    {
        // With tag 0x0001: word 0x0001 is a run marker, not a literal
        byte[] source = Words(0x0001, 2, 0x0042);
        var dest = new byte[4];

        RlewDecoder.Expand(source, dest, 0x0001);

        // Run: count=2, value=0x0042 → 0042 0042
        Assert.Equal(new byte[] { 0x42, 0x00, 0x42, 0x00 }, dest);
    }

    [Fact]
    public void Expand_MixedLiteralsAndRuns()
    {
        // literal 0x0001, run(tag, count=2, value=0x00AA), literal 0x0002
        byte[] source = Words(0x0001, Tag, 2, 0x00AA, 0x0002);
        var dest = new byte[8];

        int written = RlewDecoder.Expand(source, dest, Tag);

        // Words: 0001 00AA 00AA 0002
        Assert.Equal(8, written);
        Assert.Equal(
            new byte[] {
                0x01, 0x00,              // 0001
                0xAA, 0x00, 0xAA, 0x00,  // 00AA 00AA (run)
                0x02, 0x00 },            // 0002
            dest);
    }

    // ---------------- Round-trip ----------------

    [Fact]
    public void Expand_RoundTripsAgainstNaiveCompressor()
    {
        // Naive RLEW compressor: emit literals, collapsing 3+ repeats into runs.
        // Note: a literal 0xABCD is unrepresentable in RLEW (it would be read
        // as a tag), so it is excluded from the test data.
        ushort[] original = { 7, 7, 7, 7, 1, 2, 3, 3, 3, 0x1234, 9 };
        var compressed = new List<ushort>();
        int i = 0;
        while (i < original.Length)
        {
            int run = 1;
            while (i + run < original.Length && original[i + run] == original[i] && run < 0xFFFF)
                run++;
            if (run >= 3 && original[i] != Tag)
            {
                compressed.Add(Tag);
                compressed.Add((ushort)run);
                compressed.Add(original[i]);
            }
            else
            {
                for (int j = 0; j < run; j++)
                    compressed.Add(original[i]);
            }
            i += run;
        }

        byte[] source = Words(compressed.ToArray());
        var dest = new byte[original.Length * 2];
        RlewDecoder.Expand(source, dest, Tag);

        var expected = new byte[original.Length * 2];
        for (int k = 0; k < original.Length; k++)
            BinaryPrimitives.WriteUInt16LittleEndian(expected.AsSpan(k * 2), original[k]);

        Assert.Equal(expected, dest);
    }

    // ---------------- Malformed / boundary input ----------------

    [Fact]
    public void Expand_TruncatedCommandWord_Throws()
    {
        var dest = new byte[4];
        Assert.Throws<RlewFormatException>(
            () => RlewDecoder.Expand(new byte[] { 0x01 }, dest, Tag));
    }

    [Fact]
    public void Expand_TruncatedRunHeader_Throws()
    {
        // Tag word present but count/value words missing
        byte[] source = Words(Tag);
        var dest = new byte[4];

        Assert.Throws<RlewFormatException>(() => RlewDecoder.Expand(source, dest, Tag));
    }

    [Fact]
    public void Expand_TruncatedRunValue_Throws()
    {
        // Tag + count but value word missing
        byte[] source = Words(Tag, 3);
        var dest = new byte[8];

        Assert.Throws<RlewFormatException>(() => RlewDecoder.Expand(source, dest, Tag));
    }

    [Fact]
    public void Expand_ZeroLengthRun_Throws()
    {
        byte[] source = Words(Tag, 0, 0x0042);
        var dest = new byte[4];

        Assert.Throws<RlewFormatException>(() => RlewDecoder.Expand(source, dest, Tag));
    }

    [Fact]
    public void Expand_RunOverflowingDestination_Throws()
    {
        // Destination holds 2 words; run writes 5
        byte[] source = Words(0x0001, Tag, 5, 0x0042);
        var dest = new byte[4];

        Assert.Throws<RlewFormatException>(() => RlewDecoder.Expand(source, dest, Tag));
    }

    [Fact]
    public void Expand_OddExpandedSize_Throws()
    {
        Assert.Throws<ArgumentException>(
            () => RlewDecoder.Expand(Words(0x0001), 3, Tag));
    }

    [Fact]
    public void Expand_DestinationSmallerThanStream_StopsAtFull()
    {
        // 3 literal words but destination fits 2 — expansion stops when full
        byte[] source = Words(0x0001, 0x0002, 0x0003);
        var dest = new byte[4];

        int written = RlewDecoder.Expand(source, dest, Tag);

        Assert.Equal(4, written);
        Assert.Equal(new byte[] { 0x01, 0x00, 0x02, 0x00 }, dest);
    }

    // ---------------- Word-view overload ----------------

    [Fact]
    public void Expand_UshortOverload_ReturnsWords()
    {
        byte[] source = Words(0x0001, Tag, 2, 0x00FF);
        var dest = new ushort[3];

        int words = RlewDecoder.Expand(source, dest, Tag);

        Assert.Equal(3, words);
        Assert.Equal(new ushort[] { 0x0001, 0x00FF, 0x00FF }, dest);
    }

    // ---------------- Carmack → RLEW chain (map plane pipeline) ----------------

    [Fact]
    public void Expand_AfterCarmackExpansion_ChainsCorrectly()
    {
        // Simulate the map pipeline's RLEW stage: literals + tagged runs
        // RLEW input: literal 0x0001, run(tag, count=2, value=0x00FF), literal 0x0002
        byte[] rlewStream = Words(0x0001, Tag, 2, 0x00FF, 0x0002);
        var dest = new byte[8];

        int written = RlewDecoder.Expand(rlewStream, dest, Tag);

        // Words: 0001 00FF 00FF 0002
        Assert.Equal(8, written);
        Assert.Equal(
            new byte[] { 0x01, 0x00, 0xFF, 0x00, 0xFF, 0x00, 0x02, 0x00 }, dest);
    }

    // ---------------- Optional real-data integration test ----------------

    private static readonly string AssetsDir =
        Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "assets");

    private static bool RealMapAssetsAvailable =>
        File.Exists(Path.Combine(AssetsDir, "GAMEMAPS.WL6")) &&
        File.Exists(Path.Combine(AssetsDir, "MAPHEAD.WL6")) &&
        File.Exists(Path.Combine(AssetsDir, "MAPTEMP.WL6"));

    [Fact]
    public void Expand_CarmackThenRlewChain_OnRealMapData_WhenAssetsPresent()
    {
        if (!RealMapAssetsAvailable)
        {
            // Proprietary .WL6 assets are gitignored; CI skips this test.
            return;
        }

        // Real pipeline (ID_CA.C CA_MapExpand): MAPHEAD holds plane offsets;
        // each plane chunk = [expandedSize:word][Carmack stream] → RLEW stream
        // → 64x64x2 bytes. The RLEW tag is the first word of the first
        // decompressed MAPTEMP chunk.
        var mapHead = File.ReadAllBytes(Path.Combine(AssetsDir, "MAPHEAD.WL6"));
        var mapTemp = File.ReadAllBytes(Path.Combine(AssetsDir, "MAPTEMP.WL6"));

        int offset = BitConverter.ToInt32(mapHead, 0);
        Assert.True(offset > 0 && offset + 2 <= mapTemp.Length, "MAPHEAD offset out of range");

        int expandedSize = mapTemp[offset] | (mapTemp[offset + 1] << 8);
        byte[] carmackExpanded = CarmackDecoder.Expand(
            mapTemp.AsSpan(offset + 2), expandedSize);

        // RLEW tag = first word of the Carmack-expanded MAPTEMP data
        ushort rlewTag = (ushort)(carmackExpanded[0] | (carmackExpanded[1] << 8));
        Assert.Equal(0xABCD, rlewTag);

        // Plane data follows the tag word
        var planeDest = new byte[64 * 64 * 2];
        int written = RlewDecoder.Expand(
            carmackExpanded.AsSpan(2), planeDest, rlewTag);
        Assert.Equal(8192, written);
    }
}
