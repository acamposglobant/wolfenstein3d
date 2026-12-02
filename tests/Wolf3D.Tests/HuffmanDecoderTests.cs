using System.Buffers.Binary;
using Wolf3D.Assets;

namespace Wolf3D.Tests;

/// <summary>
/// Tests for the Huffman decompressor port (CAL_HuffExpand, ID_CA.C:418).
/// </summary>
public class HuffmanDecoderTests
{
    /// <summary>
    /// Builds a 1020-byte dictionary buffer from (bit0, bit1) pairs.
    /// </summary>
    private static byte[] Dict(params (ushort bit0, ushort bit1)[] nodes)
    {
        var bytes = new byte[HuffmanDecoder.NodeCount * 4];
        for (int i = 0; i < nodes.Length; i++)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(i * 4, 2), nodes[i].bit0);
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(i * 4 + 2, 2), nodes[i].bit1);
        }
        return bytes;
    }

    /// <summary>Packs bits LSB-first into a byte list.</summary>
    private static byte[] Bits(params int[] bits)
    {
        var result = new byte[(bits.Length + 7) / 8];
        for (int i = 0; i < bits.Length; i++)
            if (bits[i] != 0)
                result[i / 8] |= (byte)(1 << (i % 8));
        return result;
    }

    /// <summary>
    /// Builds a dictionary whose ROOT (node 254) has the given entries —
    /// the common case for single-level trees.
    /// </summary>
    private static byte[] RootDict(ushort bit0, ushort bit1)
    {
        var bytes = new byte[HuffmanDecoder.NodeCount * 4];
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(254 * 4, 2), bit0);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(254 * 4 + 2, 2), bit1);
        return bytes;
    }

    // ---------------- Dictionary parsing ----------------

    [Fact]
    public void Parse_ReadsLittleEndianNodePairs()
    {
        // Node 0: bit0=0x0102, bit1=0x0304
        var table = HuffmanDecoder.HuffmanTable.Parse(Dict((0x0102, 0x0304)));

        Assert.Equal(0x0102, table.GetCode(0, 0));
        Assert.Equal(0x0304, table.GetCode(0, 1));
    }

    [Fact]
    public void Parse_DictionaryTooSmall_Throws()
    {
        Assert.Throws<HuffmanFormatException>(
            () => HuffmanDecoder.HuffmanTable.Parse(new byte[10]));
    }

    [Fact]
    public void Parse_AcceptsPaddedDictionary()
    {
        // VGADICT.WL6 is 1024 bytes (1020 used + 4 pad)
        var padded = new byte[1024];
        var table = HuffmanDecoder.HuffmanTable.Parse(padded);
        Assert.NotNull(table);
    }

    // ---------------- Single-symbol trees ----------------

    [Fact]
    public void Expand_SingleBitCode_DecodesCorrectly()
    {
        // Root (254): bit0 → literal 'A' (65), bit1 → literal 'B' (66)
        var table = HuffmanDecoder.HuffmanTable.Parse(RootDict(0x0041, 0x0042));

        // Bits: 0,1,0,1 → A,B,A,B
        byte[] source = Bits(0, 1, 0, 1);
        var dest = new byte[4];

        HuffmanDecoder.Expand(source, dest, table);

        Assert.Equal(new byte[] { 0x41, 0x42, 0x41, 0x42 }, dest);
    }

    [Fact]
    public void Expand_MultiLevelTree_WalksNodesCorrectly()
    {
        // Root 254: bit0 → node 0, bit1 → literal 'Z'
        // Node 0: bit0 → literal 'X', bit1 → literal 'Y'
        // Codes: X=00, Y=01, Z=1
        var bytes = new byte[HuffmanDecoder.NodeCount * 4];
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(0 * 4, 2), 0x0058);      // node 0 bit0 = 'X'
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(0 * 4 + 2, 2), 0x0059);  // node 0 bit1 = 'Y'
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(254 * 4, 2), 256 + 0);   // root bit0 → node 0
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(254 * 4 + 2, 2), 0x005A); // root bit1 = 'Z'
        var table = HuffmanDecoder.HuffmanTable.Parse(bytes);

        // Bits: 0,0 → X; 0,1 → Y; 1 → Z
        byte[] source = Bits(0, 0, 0, 1, 1);
        var dest = new byte[3];

        HuffmanDecoder.Expand(source, dest, table);

        Assert.Equal(new byte[] { 0x58, 0x59, 0x5A }, dest);
    }

    [Fact]
    public void Expand_RootIsNode254_TraversalStartsThere()
    {
        // Root 254: bit0 → 'A', bit1 → 'B'. Verify node 254 is used, not node 0.
        var bytes = new byte[HuffmanDecoder.NodeCount * 4];
        // Set ONLY node 254; all other nodes are zero (would emit 0x00)
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(254 * 4, 2), 0x0041);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(254 * 4 + 2, 2), 0x0042);
        var table = HuffmanDecoder.HuffmanTable.Parse(bytes);

        byte[] source = Bits(0, 1, 0, 1);
        var dest = new byte[4];

        HuffmanDecoder.Expand(source, dest, table);

        Assert.Equal(new byte[] { 0x41, 0x42, 0x41, 0x42 }, dest);
    }

    // ---------------- Multi-byte bit-level traversal ----------------

    [Fact]
    public void Expand_BitsCrossingByteBoundary_DecodesCorrectly()
    {
        // Root 254: bit0 → 'A', bit1 → node 0; node 0: bit0 → 'C', bit1 → 'D'
        // Codes: A=0, C=10, D=11
        var bytes = new byte[HuffmanDecoder.NodeCount * 4];
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(0, 2), 0x0043);          // node 0 bit0 = 'C'
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(2, 2), 0x0044);          // node 0 bit1 = 'D'
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(254 * 4, 2), 0x0041);    // root bit0 = 'A'
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(254 * 4 + 2, 2), 256 + 0); // root bit1 → node 0
        var table = HuffmanDecoder.HuffmanTable.Parse(bytes);

        // Bits: 0(A) 1,0(C) 1,1(D) 0(A) → A C D A — crosses byte boundary
        byte[] source = Bits(0, 1, 0, 1, 1, 0);
        var dest = new byte[4];

        HuffmanDecoder.Expand(source, dest, table);

        Assert.Equal(new byte[] { 0x41, 0x43, 0x44, 0x41 }, dest);
    }

    // ---------------- Exact output length termination ----------------

    [Fact]
    public void Expand_StopsExactlyAtExpandedLength()
    {
        var table = HuffmanDecoder.HuffmanTable.Parse(RootDict(0x0041, 0x0042));
        // 4 bits produce 4 bytes; extra source bytes are ignored
        byte[] source = Bits(0, 1, 0, 1, 0, 0, 0, 0, 1, 1);
        var dest = new byte[4];

        int written = HuffmanDecoder.Expand(source, dest, table);

        Assert.Equal(4, written);
        Assert.Equal(new byte[] { 0x41, 0x42, 0x41, 0x42 }, dest);
    }

    // ---------------- Malformed input ----------------

    [Fact]
    public void Expand_TruncatedStream_Throws()
    {
        var table = HuffmanDecoder.HuffmanTable.Parse(RootDict(0x0041, 0x0042));
        // 1 source byte = 8 bits = 4 output bytes; destination wants 10
        var dest = new byte[10];

        Assert.Throws<HuffmanFormatException>(
            () => HuffmanDecoder.Expand(Bits(0, 1), dest, table));
    }

    [Fact]
    public void Expand_InvalidNodeIndex_Throws()
    {
        // Node 0 bit0 = 0xFFFF → index 0xFFFF-256 = 65279, out of range
        var bytes = new byte[HuffmanDecoder.NodeCount * 4];
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(0, 2), 0xFFFF);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(254 * 4, 2), 256 + 0);
        var table = HuffmanDecoder.HuffmanTable.Parse(bytes);

        var dest = new byte[4];
        Assert.Throws<HuffmanFormatException>(
            () => HuffmanDecoder.Expand(Bits(0), dest, table));
    }

    [Fact]
    public void Expand_DictionaryCycle_Throws()
    {
        // Node 254 → node 0 → node 0 (self-loop): never reaches a terminal
        var bytes = new byte[HuffmanDecoder.NodeCount * 4];
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(254 * 4, 2), 256 + 0);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(0 * 4, 2), 256 + 0);
        var table = HuffmanDecoder.HuffmanTable.Parse(bytes);

        var dest = new byte[4];
        Assert.Throws<HuffmanFormatException>(
            () => HuffmanDecoder.Expand(Bits(0, 0, 0, 0, 0, 0, 0, 0, 0, 0), dest, table));
    }

    // ---------------- Optional real-data integration test ----------------

    private static readonly string AssetsDir =
        Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "assets");

    private static bool RealGraphAssetsAvailable =>
        File.Exists(Path.Combine(AssetsDir, "VGADICT.WL6")) &&
        File.Exists(Path.Combine(AssetsDir, "VGAHEAD.WL6")) &&
        File.Exists(Path.Combine(AssetsDir, "VGAGRAPH.WL6"));

    [Fact]
    public void Expand_RealVgaGraphChunk_WhenAssetsPresent()
    {
        if (!RealGraphAssetsAvailable)
        {
            // Proprietary .WL6 assets are gitignored; CI skips this test.
            return;
        }

        // VGAHEAD.WL6: 3 longs per chunk (offset, next-offset, size);
        // VGAGRAPH chunk = [expandedSize:word][Huffman stream].
        var dict = File.ReadAllBytes(Path.Combine(AssetsDir, "VGADICT.WL6"));
        var graphHead = File.ReadAllBytes(Path.Combine(AssetsDir, "VGAHEAD.WL6"));
        var graph = File.ReadAllBytes(Path.Combine(AssetsDir, "VGAGRAPH.WL6"));

        var table = HuffmanDecoder.HuffmanTable.Parse(dict);

        // First chunk: offset 0 → expanded size word, then compressed data
        int offset = BitConverter.ToInt32(graph, 0);
        int nextOffset = BitConverter.ToInt32(graph, 4);
        Assert.True(nextOffset > offset + 2, "chunk too small");

        int expandedSize = graph[offset] | (graph[offset + 1] << 8);
        byte[] expanded = HuffmanDecoder.Expand(
            graph.AsSpan(offset + 2), expandedSize, table);

        Assert.Equal(expandedSize, expanded.Length);
    }
}
