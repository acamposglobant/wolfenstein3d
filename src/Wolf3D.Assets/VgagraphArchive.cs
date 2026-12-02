using System.Buffers.Binary;

namespace Wolf3D.Assets;

/// <summary>
/// Parses VGAGRAPH.WL6 — the paged archive of fonts, pictures, and palettes.
/// Port of <c>CAL_SetupGrFile</c> (ID_CA.C:861), <c>CAL_ExpandGrChunk</c>
/// (ID_CA.C:1261), and <c>CA_CacheGrChunk</c> (ID_CA.C:1318).
/// </summary>
/// <remarks>
/// <para>
/// <b>VGAHEAD</b>: <c>(NUMCHUNKS+1)</c> 3-byte (24-bit LE) file offsets;
/// <c>0xFFFFFF</c> marks an unused chunk; the final entry is the EOF offset.
/// <b>VGADICT</b>: the 255-node Huffman dictionary (see <see cref="HuffmanDecoder"/>).
/// </para>
/// <para>
/// Chunk 0 (<c>STRUCTPIC</c>) decompresses to the <c>pictabletype</c> array
/// (<c>int width, int height</c> per picture, ID_VH.H:35). PIC chunks then
/// compute their expanded size as <c>Width × Height</c> from that table and
/// store VGA 4-plane latched pixels: <c>plane = x &amp; 3</c>,
/// <c>planeOffset = (y × (Width >> 2)) + (x >> 2)</c>. Non-picture chunks
/// carry a 4-byte <c>int32 expandedLength</c> prefix (ID_CA.C:1293).
/// </para>
/// </remarks>
public sealed class VgagraphArchive
{
    /// <summary>24-bit offset marking an unused chunk.</summary>
    public const int EmptyOffset = 0xFFFFFF;

    /// <summary>Size of each VGAHEAD entry in bytes.</summary>
    public const int OffsetEntrySize = 3;

    /// <summary>Chunk index of the pictable STRUCTPIC lump.</summary>
    public const int StructPicChunk = 0;

    private readonly byte[] _graph;
    private readonly int[] _offsets;
    private readonly HuffmanDecoder.HuffmanTable _huffman;

    private VgagraphArchive(byte[] graph, int[] offsets, HuffmanDecoder.HuffmanTable huffman)
    {
        _graph = graph;
        _offsets = offsets;
        _huffman = huffman;
    }

    /// <summary>Number of chunks (VGAHEAD entries minus the EOF sentinel).</summary>
    public int ChunkCount => _offsets.Length - 1;

    /// <summary>Loads a VGAGRAPH archive from its three component files.</summary>
    public static VgagraphArchive Load(ReadOnlySpan<byte> vgaHead, ReadOnlySpan<byte> vgaDict, ReadOnlySpan<byte> vgaGraph)
    {
        if (vgaHead.Length < OffsetEntrySize)
            throw new VgagraphFormatException($"VGAHEAD too small: {vgaHead.Length} bytes.");

        var huffman = HuffmanDecoder.HuffmanTable.Parse(vgaDict);

        int entryCount = vgaHead.Length / OffsetEntrySize;
        if (entryCount < 2)
            throw new VgagraphFormatException($"VGAHEAD has {entryCount} entries; need at least 2.");

        var offsets = new int[entryCount];
        for (int i = 0; i < entryCount; i++)
        {
            int baseIndex = i * OffsetEntrySize;
            offsets[i] = vgaHead[baseIndex] | (vgaHead[baseIndex + 1] << 8) | (vgaHead[baseIndex + 2] << 16);
        }

        return new VgagraphArchive(vgaGraph.ToArray(), offsets, huffman);
    }

    // ---------------- chunk access ----------------

    /// <summary>
    /// Decompresses chunk <paramref name="index"/> with an explicit
    /// 4-byte expanded-length prefix (CAL_ExpandGrChunk default path).
    /// </summary>
    public byte[] GetRawChunk(int index)
    {
        var compressed = GetCompressedChunk(index);
        int expandedLength = BinaryPrimitives.ReadInt32LittleEndian(compressed);
        if (expandedLength < 0)
            throw new VgagraphFormatException($"Chunk {index}: negative expanded length {expandedLength}.");
        return HuffmanDecoder.Expand(compressed.Slice(4), expandedLength, _huffman);
    }

    /// <summary>
    /// Decompresses the STRUCTPIC chunk and returns the pictable
    /// (pictabletype: int width, int height per picture).
    /// </summary>
    public (int Width, int Height)[] GetPicTable()
    {
        var raw = GetRawChunk(StructPicChunk);
        var table = new (int Width, int Height)[raw.Length / 8];
        for (int i = 0; i < table.Length; i++)
        {
            int width = BinaryPrimitives.ReadInt32LittleEndian(raw.AsSpan(i * 8, 4));
            int height = BinaryPrimitives.ReadInt32LittleEndian(raw.AsSpan(i * 8 + 4, 4));
            table[i] = (width, height);
        }
        return table;
    }

    /// <summary>
    /// Decompresses and de-planarizes picture chunk <paramref name="picIndex"/>
    /// (0-based index into the pictable) into a linear indexed bitmap.
    /// </summary>
    public VgaPicture GetPicture(int picIndex)
    {
        var picTable = GetPicTable();
        if (picIndex < 0 || picIndex >= picTable.Length)
            throw new ArgumentOutOfRangeException(nameof(picIndex), $"Picture {picIndex} outside [0, {picTable.Length}).");

        var (width, height) = picTable[picIndex];
        if (width <= 0 || height <= 0)
            throw new VgagraphFormatException($"Picture {picIndex}: invalid size {width}×{height}.");

        // Picture chunks follow STRUCTPIC: chunk index = 1 + picIndex
        int chunk = 1 + picIndex;
        var raw = GetRawChunk(chunk);
        int expected = width * height;
        if (raw.Length < expected)
            throw new VgagraphFormatException(
                $"Picture {picIndex}: expanded {raw.Length} bytes, need {expected}.");

        // De-planarize VGA 4-plane latched pixels:
        // plane = x & 3, planeOffset = y * (Width >> 2) + (x >> 2)
        var pixels = new byte[expected];
        int planes = width >> 2;
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                int plane = x & 3;
                int planeOffset = y * planes + (x >> 2);
                pixels[y * width + x] = raw[plane * (height * planes) + planeOffset];
            }
        }
        return new VgaPicture(width, height, pixels);
    }

    /// <summary>Parses a font chunk (fontstruct layout).</summary>
    public VgaFont GetFont(int chunkIndex) => VgaFont.Parse(GetRawChunk(chunkIndex));

    /// <summary>Parses a 768-byte palette chunk.</summary>
    public VgaPalette GetPalette(int chunkIndex) => VgaPalette.Parse(GetRawChunk(chunkIndex));

    // ---------------- strongly-typed lookups ----------------

    /// <summary>
    /// Decompresses a raw chunk by VGAGRAPH chunk index constant
    /// (e.g. <see cref="GraphicChunk.StartFont"/> + n, or an ENDART lump).
    /// </summary>
    public byte[] GetChunk(int chunkIndex) => GetRawChunk(chunkIndex);

    /// <summary>Parses a font chunk by its VGAGRAPH chunk index constant.</summary>
    public VgaFont GetFontAt(int chunkIndex) => GetFont(chunkIndex);

    /// <summary>Parses the GAMEPAL palette chunk (last chunk in VGAGRAPH).</summary>
    public VgaPalette GetGamePalette() => GetPalette(GraphicChunk.NumChunks - 1);

    // ---------------- internals ----------------

    private ReadOnlySpan<byte> GetCompressedChunk(int index)
    {
        if (index < 0 || index >= ChunkCount)
            throw new ArgumentOutOfRangeException(nameof(index), $"Chunk {index} outside [0, {ChunkCount}).");

        int start = _offsets[index];
        int end = _offsets[index + 1];
        if (start == EmptyOffset)
            throw new VgagraphFormatException($"Chunk {index} is empty (0xFFFFFF).");
        if (start > end || end > _graph.Length)
            throw new VgagraphFormatException(
                $"Chunk {index}: invalid range [{start}, {end}) for file of {_graph.Length} bytes.");

        return _graph.AsSpan(start, end - start);
    }
}
