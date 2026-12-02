using System.Buffers.Binary;

namespace Wolf3D.Assets;

/// <summary>
/// A VGA font (fontstruct, ID_VH.H:40): 256 glyphs with per-glyph width
/// and location tables.
/// </summary>
/// <remarks>
/// Layout: <c>int Height</c>, <c>int Location[256]</c>, <c>char Width[256]</c>.
/// Glyph pixel data follows the header; each glyph is <c>Width</c> bytes
/// wide × <c>Height</c> rows of palette indices.
/// </summary>
public sealed class VgaFont
{
    public const int GlyphCount = 256;

    public int Height { get; }
    public int[] Location { get; }
    public byte[] Width { get; }
    public byte[] GlyphData { get; }

    public VgaFont(int height, int[] location, byte[] width, byte[] glyphData)
    {
        if (location.Length != GlyphCount || width.Length != GlyphCount)
            throw new VgagraphFormatException("Font tables must have 256 entries.");
        Height = height;
        Location = location;
        Width = width;
        GlyphData = glyphData;
    }

    /// <summary>
    /// Extracts the pixel rows of glyph <paramref name="ch"/>:
    /// <c>Width[ch]</c> bytes per row × <c>Height</c> rows.
    /// </summary>
    public byte[][] GetGlyph(char ch)
    {
        int index = (int)ch;
        if (index < 0 || index >= GlyphCount)
            throw new ArgumentOutOfRangeException(nameof(ch), $"Glyph index {index} outside [0, 256).");

        int glyphWidth = Width[index];
        int location = Location[index];
        var rows = new byte[Height][];
        for (int row = 0; row < Height; row++)
        {
            var pixels = new byte[glyphWidth];
            int src = location + row * glyphWidth;
            for (int x = 0; x < glyphWidth; x++)
                pixels[x] = GlyphData[src + x];
            rows[row] = pixels;
        }
        return rows;
    }

    /// <summary>Parses a decompressed fontstruct chunk.</summary>
    public static VgaFont Parse(ReadOnlySpan<byte> data)
    {
        // int Height (4) + int Location[256] (1024) + char Width[256] (256)
        int headerSize = 4 + GlyphCount * 4 + GlyphCount;
        if (data.Length < headerSize)
            throw new VgagraphFormatException(
                $"Font data too small: {data.Length} bytes, need {headerSize}.");

        int height = (int)BinaryPrimitives.ReadUInt32LittleEndian(data);
        var location = new int[GlyphCount];
        for (int i = 0; i < GlyphCount; i++)
            location[i] = (int)BinaryPrimitives.ReadInt32LittleEndian(data.Slice(4 + i * 4, 4));

        var width = new byte[GlyphCount];
        data.Slice(4 + GlyphCount * 4, GlyphCount).ToArray().CopyTo(width, 0);

        return new VgaFont(height, location, width, data.Slice(headerSize).ToArray());
    }
}
