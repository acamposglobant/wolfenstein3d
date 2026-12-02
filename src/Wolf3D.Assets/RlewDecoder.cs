namespace Wolf3D.Assets;

/// <summary>
/// Exception thrown when an RLEW-compressed stream is malformed
/// (truncated input, misaligned trailing byte, or destination overflow).
/// </summary>
public class RlewFormatException : Exception
{
    public RlewFormatException(string message) : base(message) { }
}

/// <summary>
/// Port of <c>CA_RLEWexpand</c> (WOLFSRC/ID_CA.C:734) — the run-length
/// decompressor applied to Carmack-expanded map planes.
/// </summary>
/// <remarks>
/// <para>
/// The stream is a sequence of little-endian 16-bit words. A word equal to
/// the <c>rlewTag</c> (0xABCD for registered Wolf3D maps, taken from the
/// first word of the decompressed MAPTEMP header) introduces a compressed
/// run: the next two words are <c>count</c> and <c>value</c>; the run writes
/// <c>value</c> <c>count</c> times. Any other word is a literal.
/// </para>
/// <para>
/// Unlike the original x86 <c>rep stosw</c> implementation (which trusts the
/// data completely — see its own comment "A repeat count that produces
/// 0xfff0 bytes can blow this!"), this port enforces strict bounds on both
/// source and destination and throws <see cref="RlewFormatException"/> on
/// malformed input.
/// </para>
/// </remarks>
public static class RlewDecoder
{
    /// <summary>
    /// Expands an RLEW-compressed word stream into <paramref name="destination"/>.
    /// </summary>
    /// <param name="source">Compressed bytes (little-endian word stream). Must
    /// be an even number of bytes.</param>
    /// <param name="destination">Buffer receiving the expanded data. Expansion
    /// stops when it is full (matching the original's <c>length</c> semantics).</param>
    /// <param name="rlewTag">The tag word marking compressed runs (0xABCD for
    /// registered Wolf3D maps).</param>
    /// <returns>Number of bytes written to <paramref name="destination"/>.</returns>
    /// <exception cref="RlewFormatException">Truncated stream, misaligned
    /// trailing byte, or run overflowing the destination.</exception>
    public static int Expand(ReadOnlySpan<byte> source, Span<byte> destination, ushort rlewTag)
    {
        int sourcePos = 0;   // byte offset into source
        int outPos = 0;      // byte offset into destination
        int outWords = destination.Length / 2;
        int outWordCount = 0;

        while (outWordCount < outWords)
        {
            if (sourcePos + 2 > source.Length)
                throw new RlewFormatException(
                    $"Truncated stream: need a command word at output word {outWordCount}.");

            ushort word = ReadWord(source, ref sourcePos);

            if (word != rlewTag)
            {
                // Literal word.
                WriteWord(destination, outPos, word);
                outPos += 2;
                outWordCount++;
            }
            else
            {
                // Compressed run: count word, then value word.
                if (sourcePos + 4 > source.Length)
                    throw new RlewFormatException(
                        $"Truncated stream: run at output word {outWordCount} is missing count/value words.");

                int count = ReadWord(source, ref sourcePos);
                ushort value = ReadWord(source, ref sourcePos);

                if (count == 0)
                    throw new RlewFormatException(
                        "Zero-length run: RLEW runs must repeat at least once.");

                if (count > outWords - outWordCount)
                    throw new RlewFormatException(
                        $"Run of {count} words overflows destination ({outWords - outWordCount} words left).");

                for (int i = 0; i < count; i++)
                {
                    WriteWord(destination, outPos, value);
                    outPos += 2;
                }
                outWordCount += count;
            }
        }

        return outPos;
    }

    /// <summary>
    /// Word-view convenience overload: expands into a <c>ushort</c> destination.
    /// </summary>
    public static int Expand(ReadOnlySpan<byte> source, Span<ushort> destination, ushort rlewTag)
    {
        byte[] byteDest = new byte[destination.Length * 2];
        int written = Expand(source, byteDest, rlewTag);
        for (int i = 0; i < written / 2; i++)
            destination[i] = (ushort)(byteDest[i * 2] | (byteDest[i * 2 + 1] << 8));
        return written / 2;
    }

    /// <summary>Allocating convenience overload.</summary>
    public static byte[] Expand(ReadOnlySpan<byte> source, int expandedSize, ushort rlewTag)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(expandedSize);
        if (expandedSize % 2 != 0)
            throw new ArgumentException(
                $"Expanded size {expandedSize} is not a whole number of 16-bit words.",
                nameof(expandedSize));

        var destination = new byte[expandedSize];
        Expand(source, destination, rlewTag);
        return destination;
    }

    private static ushort ReadWord(ReadOnlySpan<byte> data, ref int position)
    {
        ushort value = (ushort)(data[position] | (data[position + 1] << 8));
        position += 2;
        return value;
    }

    private static void WriteWord(Span<byte> data, int position, ushort value)
    {
        data[position] = (byte)(value & 0xFF);
        data[position + 1] = (byte)(value >> 8);
    }
}
