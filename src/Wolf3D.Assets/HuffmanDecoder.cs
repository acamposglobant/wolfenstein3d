namespace Wolf3D.Assets;

/// <summary>
/// Exception thrown when a Huffman-compressed stream or dictionary is
/// malformed (truncated input, out-of-range node index, or dictionary cycle).
/// </summary>
public class HuffmanFormatException : Exception
{
    public HuffmanFormatException(string message) : base(message) { }
}

/// <summary>
/// Port of <c>CAL_HuffExpand</c> (WOLFSRC/ID_CA.C:418) and the
/// <c>huffnode</c> dictionary (<c>bit0, bit1</c> — ID_CA.C:33) used for
/// VGAGRAPH and AUDIOT chunks.
/// </summary>
/// <remarks>
/// <para>
/// The dictionary is 255 nodes of two 16-bit LE words (<c>bit0</c>,
/// <c>bit1</c>) = 1020 bytes (VGADICT.WL6 pads to 1024). A node entry value
/// <c>&lt; 256</c> is a terminal byte literal; <c>&gt;= 256</c> is an index
/// into the node table (<c>val - 256</c>). Decompression always starts at
/// <b>node 254</b> (<c>headptr = hufftable + 254</c>, ID_CA.C:427).
/// </para>
/// <para>
/// Compressed data is walked <b>LSB-first</b> per byte: bit 0 takes the
/// node's <c>bit0</c> entry, bit 1 takes <c>bit1</c>. When a terminal byte
/// is reached it is written to the output and traversal restarts at the
/// root, until <c>expandedLength</c> bytes are produced.
/// </para>
/// </remarks>
public static class HuffmanDecoder
{
    public const int NodeCount = 255;
    public const int RootNode = 254;
    public const int DictionaryBytes = NodeCount * 4; // 1020 bytes

    /// <summary>
    /// A parsed Huffman dictionary: 255 nodes of (bit0, bit1) 16-bit entries.
    /// </summary>
    public sealed class HuffmanTable
    {
        private readonly ushort[,] _nodes = new ushort[NodeCount, 2];

        /// <summary>Gets the raw code for <paramref name="bit"/> (0 or 1) of <paramref name="node"/>.</summary>
        public ushort GetCode(int node, int bit)
        {
            if (node < 0 || node >= NodeCount)
                throw new HuffmanFormatException($"Node index {node} out of range [0, {NodeCount}).");
            return _nodes[node, bit];
        }

        /// <summary>Parses a 1020-byte (255 nodes × 4 bytes) VGADICT table.</summary>
        public static HuffmanTable Parse(ReadOnlySpan<byte> dictionary)
        {
            if (dictionary.Length < NodeCount * 4)
                throw new HuffmanFormatException(
                    $"Dictionary too small: {dictionary.Length} bytes, need {NodeCount * 4}.");

            var table = new HuffmanTable();
            for (int node = 0; node < NodeCount; node++)
            {
                table._nodes[node, 0] = (ushort)(dictionary[node * 4] | (dictionary[node * 4 + 1] << 8));
                table._nodes[node, 1] = (ushort)(dictionary[node * 4 + 2] | (dictionary[node * 4 + 3] << 8));
            }
            return table;
        }
    }

    /// <summary>
    /// Expands a Huffman-compressed stream using the given dictionary.
    /// </summary>
    /// <param name="source">Compressed bytes, walked LSB-first per byte.</param>
    /// <param name="destination">Buffer receiving the expanded data. Expansion
    /// stops when it is full (matching the original's <c>length</c> semantics).</param>
    /// <param name="table">The 255-node Huffman table (VGADICT/AUDIODICT).</param>
    /// <returns>Number of bytes written to <paramref name="destination"/>.</returns>
    /// <exception cref="HuffmanFormatException">Truncated input or out-of-range
    /// node reference.</exception>
    public static int Expand(ReadOnlySpan<byte> source, Span<byte> destination, HuffmanTable table)
    {
        ArgumentNullException.ThrowIfNull(table);

        int outPos = 0;
        int sourcePos = 0;
        int bitPos = 0;
        int node = RootNode;

        // Cycle guard: a valid Huffman code for 256 symbols can never need
        // more than 255 node hops before hitting a terminal byte.
        const int maxHops = NodeCount;
        int hops = 0;

        while (outPos < destination.Length)
        {
            if (sourcePos >= source.Length)
                throw new HuffmanFormatException(
                    $"Truncated stream: ran out of compressed data at output byte {outPos}.");

            int bit = (source[sourcePos] >> bitPos) & 1;
            bitPos++;
            if (bitPos == 8)
            {
                bitPos = 0;
                sourcePos++;
            }

            ushort code = table.GetCode(node, bit);

            if (code < 256)
            {
                // Terminal: emit byte, restart at root.
                destination[outPos++] = (byte)code;
                node = RootNode;
                hops = 0;
            }
            else
            {
                int next = code - 256;
                if (next < 0 || next >= NodeCount)
                    throw new HuffmanFormatException(
                        $"Node {node} references invalid node index {next}.");
                node = next;
                if (++hops > maxHops)
                    throw new HuffmanFormatException(
                        $"Dictionary cycle detected: more than {maxHops} hops without a terminal byte.");
            }
        }

        return outPos;
    }

    /// <summary>Allocating convenience overload.</summary>
    public static byte[] Expand(ReadOnlySpan<byte> source, int expandedLength, HuffmanTable table)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(expandedLength);
        var destination = new byte[expandedLength];
        Expand(source, destination, table);
        return destination;
    }
}
