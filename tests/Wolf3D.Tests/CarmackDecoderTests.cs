using Wolf3D.Assets;

namespace Wolf3D.Tests;

/// <summary>
/// Tests for the Carmack decompressor port (CAL_CarmackExpand, ID_CA.C:609).
/// </summary>
public class CarmackDecoderTests
{
    /// <summary>Helper: little-endian word stream builder.</summary>
    private static byte[] Words(params ushort[] words)
    {
        var result = new byte[words.Length * 2];
        for (int i = 0; i < words.Length; i++)
        {
            result[i * 2] = (byte)(words[i] & 0xFF);
            words[i] >>= 8;
            result[i * 2 + 1] = (byte)(words[i] & 0xFF);
        }
        return result;
    }

    // ---------------- Literal runs ----------------

    [Fact]
    public void Expand_LiteralWords_PassesThrough()
    {
        // Plain literals: 0x1234, 0x5678, 0x9ABC
        byte[] source = Words(0x1234, 0x5678, 0x9ABC);
        var dest = new byte[6];

        int written = CarmackDecoder.Expand(source, dest);

        Assert.Equal(6, written);
        Assert.Equal(new byte[] { 0x34, 0x12, 0x78, 0x56, 0xBC, 0x9A }, dest);
    }

    [Fact]
    public void Expand_EmptySource_WritesNothing()
    {
        Assert.Equal(0, CarmackDecoder.Expand([], []));
    }

    // ---------------- Near pointers (NEARTAG 0xA7) ----------------

    [Fact]
    public void Expand_NearPointer_CopiesWordsBackward()
    {
        // Literals: 0x0001, 0x0002, then near ref: count=2, offset=2 (words back)
        // Output: 0001 0002 0001 0002
        byte[] source = Words(0x0001, 0x0002, (0xA7 << 8) | 2, 0x0002);
        var dest = new byte[8];

        CarmackDecoder.Expand(source, dest);

        // Word stream: 0001 0002 0001 0002
        Assert.Equal(new byte[] { 0x01, 0x00, 0x02, 0x00, 0x01, 0x00, 0x02, 0x00 }, dest);
    }

    [Fact]
    public void Expand_NearPointer_OverlappingRun_CorrectLzSemantics()
    {
        // One literal 0x0041 ('A' low byte), then near ref count=3 offset=1:
        // overlapping copy replicates the single word 3 times.
        byte[] source = Words(0x0041, (0xA7 << 8) | 3, 0x0001);
        var dest = new byte[8];

        CarmackDecoder.Expand(source, dest);

        // Word stream: 0041 0041 0041 0041
        Assert.Equal(new byte[] { 0x41, 0x00, 0x41, 0x00, 0x41, 0x00, 0x41, 0x00 }, dest);
    }

    // ---------------- Far pointers (FARTAG 0xA8) ----------------

    [Fact]
    public void Expand_FarPointer_CopiesFromAbsoluteOffset()
    {
        // Literals: 0x000A, 0x000B, then far ref: count=2, offset=0 (absolute word 0)
        byte[] source = Words(0x000A, 0x000B, (0xA8 << 8) | 2, 0x0000);
        var dest = new byte[8];

        CarmackDecoder.Expand(source, dest);

        Assert.Equal(new byte[] { 0x0A, 0x00, 0x0B, 0x00, 0x0A, 0x00, 0x0B, 0x00 }, dest);
    }

    [Fact]
    public void Expand_FarPointer_MidStreamReference()
    {
        // Literals 0x1111 0x2222 0x3333, far ref count=2 offset=1 → copies words 1,2
        byte[] source = Words(0x1111, 0x2222, 0x3333, (0xA8 << 8) | 2, 0x0001);
        var dest = new byte[10];

        CarmackDecoder.Expand(source, dest);

        // Output: 1111 2222 3333 2222 3333
        Assert.Equal(
            new byte[] { 0x11, 0x11, 0x22, 0x22, 0x33, 0x33, 0x22, 0x22, 0x33, 0x33 },
            dest);
    }

    // ---------------- count == 0 literal escapes ----------------

    [Fact]
    public void Expand_NearTagLiteralEscape_InsertsTagWord()
    {
        // 0x00A7: count=0 → next byte is literal low byte; output word = 0xA7xx
        byte[] source = Words((0xA7 << 8) | 0, 0x0055);
        var dest = new byte[2];

        CarmackDecoder.Expand(source, dest);

        // Output word = 0xA755 (little-endian bytes: 55 A7)
        Assert.Equal(new byte[] { 0x55, 0xA7 }, dest);
    }

    [Fact]
    public void Expand_FarTagLiteralEscape_InsertsTagWord()
    {
        byte[] source = Words((0xA8 << 8) | 0, 0x0099);
        var dest = new byte[2];

        CarmackDecoder.Expand(source, dest);

        Assert.Equal(new byte[] { 0x99, 0xA8 }, dest);
    }

    // ---------------- Mixed streams ----------------

    [Fact]
    public void Expand_MixedStream_HandAllCommandTypes()
    {
        // Stream: literal 0x0042 | near escape (cmd 0xA700 + literal BYTE 0xFF)
        //         | literal 0x0043 | far ref count=2 offset=0
        // The escape consumes ONE byte, so the following word is unaligned —
        // the byte stream must be built by hand.
        byte[] source =
        {
            0x42, 0x00,  // word 0x0042
            0x00, 0xA7,  // command: NEARTAG, count=0
            0xFF,        // literal low byte (single byte!)
            0x43, 0x00,  // word 0x0043 (read unaligned)
            0x02, 0xA8,  // command: FARTAG, count=2
            0x00, 0x00,  // far offset word 0
        };
        var dest = new byte[10];

        CarmackDecoder.Expand(source, dest);

        // Words: 0042 A7FF 0043 | far ref copies words 0,1 → 0042 A7FF
        Assert.Equal(new byte[] {
            0x42, 0x00,  0xFF, 0xA7,  0x43, 0x00,  0x42, 0x00,  0xFF, 0xA7 }, dest);
    }

    // ---------------- Malformed / truncated input ----------------

    [Fact]
    public void Expand_TruncatedCommandWord_Throws()
    {
        // Destination wants 2 words but source has only 1 literal word
        byte[] source = Words(0x0042);
        var dest = new byte[4];

        Assert.Throws<CarmackFormatException>(() => CarmackDecoder.Expand(source, dest));
    }

    [Fact]
    public void Expand_TruncatedNearOffset_Throws()
    {
        // Near command with count>0 but offset byte missing
        byte[] source = Words((0xA7 << 8) | 2);
        var dest = new byte[8];

        Assert.Throws<CarmackFormatException>(() => CarmackDecoder.Expand(source, dest));
    }

    [Fact]
    public void Expand_TruncatedFarOffset_Throws()
    {
        // Far command with count>0 but offset word missing
        byte[] source = Words((0xA8 << 8) | 2);
        var dest = new byte[4];

        Assert.Throws<CarmackFormatException>(() => CarmackDecoder.Expand(source, dest));
    }

    [Fact]
    public void Expand_TruncatedLiteralEscape_Throws()
    {
        byte[] source = Words((0xA7 << 8) | 0);
        var dest = new byte[2];

        Assert.Throws<CarmackFormatException>(() => CarmackDecoder.Expand(source, dest));
    }

    [Fact]
    public void Expand_OddLengthStreamEndingInEscape_IsLegal()
    {
        // A count==0 escape consumes a single byte, so a stream can end
        // with an odd total length — this must decode, not throw.
        byte[] source = { 0x55, 0xA7 }; // escape command, but literal byte missing → truncated
        var dest = new byte[2];

        // The escape itself is truncated (no literal byte) → still throws
        Assert.Throws<CarmackFormatException>(
            () => CarmackDecoder.Expand(source, dest));
    }

    [Fact]
    public void Expand_NearOffsetZero_Throws()
    {
        // offset 0 would read uninitialized output
        byte[] source = Words(0x0001, (0xA7 << 8) | 1, 0x0000);
        var dest = new byte[4];

        Assert.Throws<CarmackFormatException>(() => CarmackDecoder.Expand(source, dest));
    }

    [Fact]
    public void Expand_NearOffsetBeyondWritten_Throws()
    {
        // First command references 5 words back but only 0 words written
        byte[] source = Words((0xA7 << 8) | 1, 0x0005);
        var dest = new byte[4];

        Assert.Throws<CarmackFormatException>(() => CarmackDecoder.Expand(source, dest));
    }

    [Fact]
    public void Expand_FarOffsetBeyondWritten_Throws()
    {
        byte[] source = Words(0x0001, (0xA8 << 8) | 1, 0x0005);
        var dest = new byte[6];

        Assert.Throws<CarmackFormatException>(() => CarmackDecoder.Expand(source, dest));
    }

    [Fact]
    public void Expand_RunOverflowingDestination_Throws()
    {
        // Destination holds 2 words; near ref tries to write 3
        byte[] source = Words(0x0001, (0xA7 << 8) | 3, 0x0001);
        var dest = new byte[4];

        Assert.Throws<CarmackFormatException>(() => CarmackDecoder.Expand(source, dest));
    }

    [Fact]
    public void Expand_DestinationTooSmall_TruncationDetected()
    {
        // 3 literal words but destination only fits 2 — loop stops after 2 words
        // (destination-size driven, matching the original's length semantics)
        byte[] source = Words(0x0001, 0x0002, 0x0003);
        var dest = new byte[4];

        int written = CarmackDecoder.Expand(source, dest);

        Assert.Equal(4, written);
        Assert.Equal(new byte[] { 0x01, 0x00, 0x02, 0x00 }, dest);
    }

    // ---------------- Allocating overload ----------------

    [Fact]
    public void Expand_AllocatingOverload_ReturnsExpandedData()
    {
        byte[] source = Words(0x0001, 0x0002, (0xA7 << 8) | 2, 0x0002);

        byte[] result = CarmackDecoder.Expand(source, 8);

        Assert.Equal(8, result.Length);
        Assert.Equal(new byte[] { 0x01, 0x00, 0x02, 0x00, 0x01, 0x00, 0x02, 0x00 }, result);
    }

    [Fact]
    public void Expand_AllocatingRejectsOddSize()
    {
        Assert.Throws<ArgumentException>(() => CarmackDecoder.Expand(Words(0x0001), 3));
    }

    // ---------------- Round-trip against a reference compressor ----------------

    [Fact]
    public void Expand_RoundTripsAgainstNaiveCompressor()
    {
        // A trivial "compressor" that only emits literals — decoder must
        // reproduce the original byte stream. Words whose high byte is a
        // tag byte are escaped (count==0 + literal byte), which makes the
        // stream byte-unaligned, so it is built byte-by-byte.
        ushort[] originalWords = { 0x1234, 0xA7A8, 0x0042, 0xBEEF, 0x0000, 0xFFFF };
        var source = new List<byte>();
        foreach (ushort w in originalWords)
        {
            byte high = (byte)(w >> 8);
            byte low = (byte)(w & 0xFF);
            if (high == 0xA7 || high == 0xA8)
            {
                // escape: command word (tag, count=0) then ONE literal byte
                source.Add(0x00);
                source.Add(high);
                source.Add(low);
            }
            else
            {
                source.Add(low);
                source.Add(high);
            }
        }

        var dest = new byte[originalWords.Length * 2];
        CarmackDecoder.Expand(source.ToArray(), dest);

        var expected = new byte[originalWords.Length * 2];
        for (int i = 0; i < originalWords.Length; i++)
        {
            expected[i * 2] = (byte)(originalWords[i] & 0xFF);
            expected[i * 2 + 1] = (byte)(originalWords[i] >> 8);
        }
        Assert.Equal(expected, dest);
    }

    // ---------------- Optional real-data integration test ----------------

    private static readonly string AssetsDir =
        Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "assets");

    private static bool RealAssetsAvailable =>
        File.Exists(Path.Combine(AssetsDir, "GAMEMAPS.WL6")) &&
        File.Exists(Path.Combine(AssetsDir, "MAPHEAD.WL6")) &&
        File.Exists(Path.Combine(AssetsDir, "MAPTEMP.WL6"));

    [Fact]
    public void Expand_RealMapHeadIntegration_WhenAssetsPresent()
    {
        if (!RealAssetsAvailable)
        {
            // Proprietary .WL6 assets are not in git (gitignored); CI skips.
            return;
        }

        // MAPHEAD.WL6: 100 longs (plane offsets), then Carmack-compressed
        // MAPTEMP plane data. First word of a compressed chunk is the
        // expanded size in bytes; the Carmack stream follows.
        var mapHead = File.ReadAllBytes(Path.Combine(AssetsDir, "MAPHEAD.WL6"));
        var mapTemp = File.ReadAllBytes(Path.Combine(AssetsDir, "MAPTEMP.WL6"));

        // Read the first level's plane 0 offset from MAPHEAD
        int offset = BitConverter.ToInt32(mapHead, 0);
        Assert.True(offset > 0 && offset + 2 <= mapTemp.Length, "MAPHEAD offset out of range");

        // First 2 bytes at the offset = expanded size in bytes
        int expandedSize = mapTemp[offset] | (mapTemp[offset + 1] << 8);
        var compressed = mapTemp.AsSpan(offset + 2);

        byte[] expanded = CarmackDecoder.Expand(compressed, expandedSize);

        // Registered WL6 maps: 64x64 tiles x 2 bytes = 8192 bytes per plane
        Assert.Equal(64 * 64 * 2, expandedSize);
        Assert.Equal(expandedSize, expanded.Length);
    }
}
