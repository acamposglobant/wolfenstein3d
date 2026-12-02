using System.Buffers.Binary;

namespace Wolf3D.Assets;

/// <summary>
/// Exception thrown when a Carmack-compressed stream is malformed
/// (truncated input, out-of-range back-references, or destination overflow).
/// </summary>
public class CarmackFormatException : Exception
{
    public CarmackFormatException(string message) : base(message) { }
}

/// <summary>
/// Port of <c>CAL_CarmackExpand</c> (WOLFSRC/ID_CA.C:609) — the LZ-style
/// decompressor used for all Carmack-compressed lumps (GAMEMAPS planes,
/// VGAGRAPH chunks, AUDIOT chunks).
/// </summary>
/// <remarks>
/// <para>
/// The compressed stream is a sequence of little-endian 16-bit words.
/// A word whose <b>high</b> byte is a tag byte is a back-reference:
/// </para>
/// <list type="bullet">
///   <item><b>Near pointer</b> (<c>NEARTAG = 0xA7</c>): low byte is a run
///   <c>count</c>; the next <b>byte</b> is a distance in <i>words</i> backward
///   from the current output position. Copies <c>count</c> words.</list>
///   <item><b>Far pointer</b> (<c>FARTAG = 0xA8</c>): low byte is a run
///   <c>count</c>; the next <b>word</b> is an absolute word offset from the
///   start of the expanded output. Copies <c>count</c> words.</list>
///   <item><b>Literal escape</b> (<c>count == 0</c> on either tag): the next
///   byte is a literal low byte; the output word is
///   <c>(tag &lt;&lt; 8) | literal</c> — this is how a word whose high byte
///   happens to be a tag byte is stored verbatim.</list>
///   <item>Any other word is a literal.</list>
/// </list>
/// <para>
/// Unlike the original (which trusts the data completely), this port enforces
/// strict bounds on both source and destination and throws
/// <see cref="CarmackFormatException"/> on malformed input.
/// </para>
/// </remarks>
public static class CarmackDecoder
{
    private const byte NearTag = 0xA7;
    private const byte FarTag = 0xA8;

    /// <summary>
    /// Expands a Carmack-compressed stream into <paramref name="destination"/>.
    /// </summary>
    /// <param name="source">Compressed bytes (little-endian word stream).</param>
    /// <param name="destination">Buffer receiving the expanded data. Its
    /// length must equal the expanded size (the first word of a MAPTEMP/
    /// VGAGRAPH chunk header typically supplies it).</param>
    /// <returns>Number of bytes written to <paramref name="destination"/>.</returns>
    /// <exception cref="CarmackFormatException">Malformed or truncated input,
    /// or destination too small.</exception>
    public static int Expand(ReadOnlySpan<byte> source, Span<byte> destination)
    {
        // Note: the stream is NOT necessarily word-aligned overall — a
        // count==0 escape consumes a single byte after its command word,
        // so total source length can be odd. Bounds are checked per read.
        int sourcePos = 0;      // byte offset into source
        int outPos = 0;         // byte offset into destination
        int outWords = destination.Length / 2;
        int outWordCount = 0;   // words written so far (for pointer validation)

        while (outWordCount < outWords)
        {
            if (sourcePos + 2 > source.Length)
                throw new CarmackFormatException(
                    $"Truncated stream: need a command word at output word {outWordCount}.");

            ushort command = ReadWord(source, ref sourcePos);
            byte high = (byte)(command >> 8);
            int count = command & 0xFF;

            if (high == NearTag || high == FarTag)
            {
                if (count == 0)
                {
                    // Literal escape: insert a word containing the tag byte.
                    if (sourcePos + 1 > source.Length)
                        throw new CarmackFormatException(
                            "Truncated stream: literal escape missing its byte.");
                    byte literal = source[sourcePos++];
                    WriteWord(destination, outPos, (ushort)((high << 8) | literal));
                    outPos += 2;
                    outWordCount++;
                }
                else
                {
                    int offset;
                    if (high == NearTag)
                    {
                        // Near: single byte, distance in words backward.
                        if (sourcePos + 1 > source.Length)
                            throw new CarmackFormatException(
                                "Truncated stream: near pointer missing offset byte.");
                        offset = source[sourcePos++];
                        if (offset == 0)
                            throw new CarmackFormatException(
                                "Near pointer offset 0 would read uninitialized output.");
                        if (offset > outWordCount)
                            throw new CarmackFormatException(
                                $"Near pointer offset {offset} exceeds {outWordCount} words written.");
                    }
                    else
                    {
                        // Far: full word, absolute offset from output start.
                        if (sourcePos + 2 > source.Length)
                            throw new CarmackFormatException(
                                "Truncated stream: far pointer missing offset word.");
                        offset = ReadWord(source, ref sourcePos);
                        if (offset >= outWordCount)
                            throw new CarmackFormatException(
                                $"Far pointer offset {offset} is beyond {outWordCount} words written.");
                    }

                    if (count > outWords - outWordCount)
                        throw new CarmackFormatException(
                            $"Run of {count} words overflows destination ({outWords - outWordCount} words left).");

                    // Byte-wise copy (overlapping runs are legal — LZ semantics).
                    int copyFrom = high == NearTag
                        ? outPos - offset * 2
                        : offset * 2;
                    for (int i = 0; i < count; i++)
                    {
                        destination[outPos] = destination[copyFrom];
                        destination[outPos + 1] = destination[copyFrom + 1];
                        outPos += 2;
                        copyFrom += 2;
                    }
                    outWordCount += count;
                }
            }
            else
            {
                // Literal word.
                WriteWord(destination, outPos, command);
                outPos += 2;
                outWordCount++;
            }
        }

        return outPos;
    }

    /// <summary>Allocating convenience overload.</summary>
    public static byte[] Expand(ReadOnlySpan<byte> source, int expandedSize)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(expandedSize);
        if (expandedSize % 2 != 0)
            throw new ArgumentException(
                $"Expanded size {expandedSize} is not a whole number of 16-bit words.",
                nameof(expandedSize));

        var destination = new byte[expandedSize];
        Expand(source, destination);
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
