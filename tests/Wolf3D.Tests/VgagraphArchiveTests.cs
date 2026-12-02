using System.Buffers.Binary;
using System.Text;
using Wolf3D.Assets;

namespace Wolf3D.Tests;

/// <summary>
/// Tests for the VGAGRAPH parser (24-bit VGAHEAD offsets, STRUCTPIC
/// pictable, 4-plane de-planarization, fonts, palettes) using synthetic
/// fixtures and a trivial Huffman dictionary.
/// </summary>
public class VgagraphArchiveTests
{
    // ---------------- Fixture builders ----------------

    private static void SetNode(byte[] dict, int node, ushort bit0, ushort bit1)
    {
        dict[node * 4] = (byte)(bit0 & 0xFF);
        dict[node * 4 + 1] = (byte)(bit0 >> 8);
        dict[node * 4 + 2] = (byte)(bit1 & 0xFF);
        dict[node * 4 + 3] = (byte)(bit1 >> 8);
    }

    /// <summary>
    /// Builds a complete depth-8 Huffman tree over all 255 nodes:
    /// root = node 254; level d (1..7) nodes occupy [2^d - 2, 2^(d+1) - 3];
    /// level-7 nodes (126..253) hold the 256 byte literals.
    /// </summary>
    private static byte[] BuildFullDictionary()
    {
        var dict = new byte[255 * 4];

        // Root: children are level-1 nodes 0 (bit0) and 1 (bit1)
        SetNode(dict, 254, 256 + 0, 256 + 1);

        // Levels 1..6: node (d, k) has index 2^d - 2 + k; children at level d+1
        for (int d = 1; d <= 6; d++)
        {
            int start = (1 << d) - 2;
            int childStart = (1 << (d + 1)) - 2;
            int levelNodeCount = 1 << d;
            for (int k = 0; k < levelNodeCount; k++)
            {
                int node = start + k;
                SetNode(dict, node, (ushort)(256 + childStart + 2 * k), (ushort)(256 + childStart + 2 * k + 1));
            }
        }

        // Level 7 (nodes 126..253): literals 2k and 2k+1
        for (int k = 0; k < 128; k++)
            SetNode(dict, 126 + k, (ushort)(2 * k), (ushort)(2 * k + 1));

        return dict;
    }

    /// <summary>
    /// Huffman-compresses data using the full dictionary: each byte becomes
    /// 8 bits emitted MSB-first (path from root to literal).
    /// </summary>
    private static byte[] HuffmanCompressFull(byte[] data)
    {
        var bits = new List<int>();
        foreach (byte b in data)
            for (int bit = 7; bit >= 0; bit--)
                bits.Add((b >> bit) & 1);

        var result = new byte[(bits.Count + 7) / 8];
        for (int i = 0; i < bits.Count; i++)
            if (bits[i] != 0)
                result[i / 8] |= (byte)(1 << (i % 8));
        return result;
    }

    /// <summary>Builds a compressed chunk: [expandedLength:int32][huffman stream].</summary>
    private static byte[] BuildChunk(byte[] expanded)
    {
        var chunk = new List<byte>();
        chunk.AddRange(BitConverter.GetBytes(expanded.Length));
        chunk.AddRange(HuffmanCompressFull(expanded));
        return chunk.ToArray();
    }

    /// <summary>Builds a VGAHEAD: 3-byte LE offsets, 0xFFFFFF for null entries.</summary>
    private static byte[] BuildVgaHead(params int?[] offsets)
    {
        var bytes = new byte[offsets.Length * 3];
        for (int i = 0; i < offsets.Length; i++)
        {
            int value = offsets[i] ?? 0xFFFFFF;
            bytes[i * 3] = (byte)(value & 0xFF);
            bytes[i * 3 + 1] = (byte)((value >> 8) & 0xFF);
            bytes[i * 3 + 2] = (byte)(value >> 16);
        }
        return bytes;
    }

    /// <summary>Builds a pictable chunk (STRUCTPIC): int width, int height per entry.</summary>
    private static byte[] BuildPicTable(params (int w, int h)[] pics)
    {
        var data = new byte[8 * pics.Length];
        for (int i = 0; i < pics.Length; i++)
        {
            BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(i * 8, 4), pics[i].w);
            BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(i * 8 + 4, 4), pics[i].h);
        }
        return data;
    }

    /// <summary>Planarizes a linear indexed bitmap into VGA 4-plane latched format.</summary>
    private static byte[] Planarize(byte[] linear, int width, int height)
    {
        int planes = width >> 2;
        var planar = new byte[4 * height * planes];
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                int plane = x & 3;
                int planeOffset = y * planes + (x >> 2);
                planar[plane * (height * planes) + planeOffset] = linear[y * width + x];
            }
        return planar;
    }

    /// <summary>
    /// Builds a two-chunk archive: chunk 0 = STRUCTPIC pictable, chunk 1 =
    /// the planar pixel data of picture 0. Returns (head, dict, graph).
    /// </summary>
    private static (byte[] Head, byte[] Dict, byte[] Graph) BuildArchive(
        (int w, int h)[] pics, Func<int, byte[]> pictureDataFactory)
    {
        var dict = BuildFullDictionary();

        // Chunk 0: pictable (with 4-byte length prefix)
        byte[] picTableChunk = BuildChunk(BuildPicTable(pics));

        // Chunks 1..N: planar picture data
        var pictureChunks = new List<byte[]>();
        for (int i = 0; i < pics.Length; i++)
        {
            var linear = new byte[pics[i].w * pics[i].h];
            for (int j = 0; j < linear.Length; j++)
                linear[j] = (byte)((i * 97 + j) & 0xFF);
            pictureChunks.Add(BuildChunk(Planarize(linear, pics[i].w, pics[i].h)));
        }

        // Lay out: [picTableChunk][pic0][pic1]...
        var chunks = new List<byte[]> { picTableChunk };
        chunks.AddRange(pictureChunks);

        int offset = 0;
        var offsets = new List<int?> { 0 };
        foreach (var chunk in chunks)
        {
            offset += chunk.Length;
            offsets.Add(offset);
        }

        var graph = new List<byte>();
        foreach (var chunk in chunks)
            graph.AddRange(chunk);

        return (BuildVgaHead(offsets.ToArray()), dict, graph.ToArray());
    }

    // ---------------- Tests ----------------

    [Fact]
    public void Load_Parses24BitOffsets_WithEmptySlots()
    {
        var dict = BuildFullDictionary();
        var head = BuildVgaHead(0, 0xFFFFFF, 10, 20);
        var graph = new byte[20];

        var archive = VgagraphArchive.Load(head, dict, graph);
        Assert.Equal(3, archive.ChunkCount); // 4 entries - 1 EOF sentinel
    }

    [Fact]
    public void GetPicture_DePlanarizes4PlanePixels()
    {
        int width = 8, height = 4;
        var linear = new byte[width * height];
        for (int i = 0; i < linear.Length; i++)
            linear[i] = (byte)(i & 0xFF);

        byte[] planar = Planarize(linear, width, height);
        byte[] picTableChunk = BuildChunk(BuildPicTable((width, height)));
        byte[] picChunk = BuildChunk(planar);

        int picTableEnd = picTableChunk.Length;
        var head = BuildVgaHead(0, picTableChunk.Length, picTableChunk.Length + picChunk.Length);
        var graph = new byte[picTableChunk.Length + picChunk.Length];
        picTableChunk.CopyTo(graph, 0);
        picChunk.CopyTo(graph, picTableChunk.Length);

        var archive = VgagraphArchive.Load(head, BuildFullDictionary(), graph);
        var pic = archive.GetPicture(0);

        Assert.Equal(8, pic.Width);
        Assert.Equal(4, pic.Height);
        for (int i = 0; i < linear.Length; i++)
            Assert.Equal(linear[i], pic.Pixels[i]);
    }

    [Fact]
    public void GetPicture_EmptyChunkSlot_Throws()
    {
        var head = BuildVgaHead(0, 0xFFFFFF, 0xFFFFFF);
        var archive = VgagraphArchive.Load(head, BuildFullDictionary(), new byte[10]);

        Assert.Throws<VgagraphFormatException>(() => archive.GetPicTable());
    }

    [Fact]
    public void GetPalette_Converts6BitTo8Bit()
    {
        var components = new byte[768];
        components[0] = 63; // R of color 0
        var palette = new VgaPalette(components);

        var (r, g, b) = palette.Get8Bit(0);
        Assert.Equal(255, r);
        Assert.Equal(0, g);
        Assert.Equal(0, b);
    }

    [Fact]
    public void GetPalette_WrongSize_Throws()
    {
        Assert.Throws<VgagraphFormatException>(() => new VgaPalette(new byte[100]));
    }

    [Fact]
    public void GetFont_ExtractsGlyphRows()
    {
        var fontData = new List<byte>();
        fontData.AddRange(BitConverter.GetBytes(8)); // height
        int glyphDataStart = 4 + 1024 + 256;
        var location = new int[256];
        for (int i = 0; i < 256; i++)
            location[i] = i == 65 ? 0 : 24;
        foreach (int loc in location)
            fontData.AddRange(BitConverter.GetBytes(loc));
        var widths = new byte[256];
        widths[65] = 3;
        fontData.AddRange(widths);
        for (int row = 0; row < 8; row++)
            fontData.AddRange(new byte[] { 1, 2, 3 });

        var font = VgaFont.Parse(fontData.ToArray());
        var glyph = font.GetGlyph('A');

        Assert.Equal(8, glyph.Length);
        Assert.All(glyph, row => Assert.Equal(3, row.Length));
        Assert.Equal(1, glyph[0][0]);
    }

    // ---------------- Optional real-data integration test ----------------

    private static readonly string AssetsDir =
        Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "assets");

    private static bool RealGraphAssetsAvailable =>
        File.Exists(Path.Combine(AssetsDir, "VGADICT.WL6")) &&
        File.Exists(Path.Combine(AssetsDir, "VGAHEAD.WL6")) &&
        File.Exists(Path.Combine(AssetsDir, "VGAGRAPH.WL6"));

    [Fact]
    public void Load_RealVgagraph_WhenAssetsPresent()
    {
        if (!RealGraphAssetsAvailable)
        {
            // Proprietary .WL6 assets are gitignored; CI skips this test.
            return;
        }

        var head = File.ReadAllBytes(Path.Combine(AssetsDir, "VGAHEAD.WL6"));
        var dict = File.ReadAllBytes(Path.Combine(AssetsDir, "VGADICT.WL6"));
        var graph = File.ReadAllBytes(Path.Combine(AssetsDir, "VGAGRAPH.WL6"));

        var archive = VgagraphArchive.Load(head, dict, graph);

        // STRUCTPIC pictable must parse and contain the known picture count
        var picTable = archive.GetPicTable();
        Assert.True(picTable.Length > 100, $"Expected 100+ pics, got {picTable.Length}");

        // First picture de-planarizes to its pictable dimensions
        var pic = archive.GetPicture(0);
        Assert.Equal(picTable[0].Width, pic.Width);
        Assert.Equal(picTable[0].Height, pic.Height);

        // Palette chunk (GAMEPAL) parses to 768 bytes of 6-bit components
        var palette = archive.GetPalette(archive.ChunkCount - 1);
        Assert.Equal(768, palette.Components.Length);
    }
}
