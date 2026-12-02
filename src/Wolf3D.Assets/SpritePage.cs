using System.Buffers.Binary;

namespace Wolf3D.Assets;

/// <summary>
/// Exception thrown when VSWAP data is malformed (bad signature, corrupt
/// page offsets/lengths, or truncated sprite/sound data).
/// </summary>
public class VswapFormatException : Exception
{
    public VswapFormatException(string message) : base(message) { }
}

/// <summary>
/// A decoded masked sprite page (t_compshape, WL_DEF.H:1072).
/// </summary>
/// <remarks>
/// <para>
/// A compiled sprite is a set of vertical column posts. The page starts
/// with <c>leftpix</c> and <c>rightpix</c> (16-bit LE), followed by
/// <c>dataofs[64]</c> — one 16-bit LE offset per screen column (only
/// <c>leftpix..rightpix</c> are valid; others are 0). Each column's data is
/// a sequence of posts: <c>(end, top, start)</c> 16-bit LE triplets where
/// <c>end</c> is the bottom row (exclusive, 0x10000-based), <c>top</c> is
/// the vertical offset into the 64-tall sprite, and <c>start</c> is where
/// the pixel bytes begin. A post with <c>end == 0</c> terminates the column.
/// </para>
/// </remarks>
public sealed class SpritePage
{
    /// <summary>First column index (0-63) containing pixel data.</summary>
    public int LeftPix { get; }

    /// <summary>Last column index (0-63) containing pixel data.</summary>
    public int RightPix { get; }

    /// <summary>Raw post data (after the 4-byte header + dataofs table).</summary>
    public ReadOnlyMemory<byte> PostData { get; }

    /// <summary>Per-column offset into PostData (index 0..63; -1 = empty column).</summary>
    private readonly int[] _columnOffsets;

    public SpritePage(int leftPix, int rightPix, ReadOnlyMemory<byte> postData, int[] columnOffsets)
    {
        LeftPix = leftPix;
        RightPix = rightPix;
        PostData = postData;
        _columnOffsets = columnOffsets;
    }

    /// <summary>True if the given column has any pixel data.</summary>
    public bool HasColumn(int x) =>
        x >= LeftPix && x <= RightPix && _columnOffsets[x] >= 0;

    /// <summary>
    /// Decodes the posts of column <paramref name="x"/> into (top, pixels)
    /// segments. Returns an empty list for empty columns.
    /// </summary>
    public IReadOnlyList<(int Top, byte[] Pixels)> GetColumnPosts(int x)
    {
        if (!HasColumn(x))
            return Array.Empty<(int, byte[])>();

        var posts = new List<(int, byte[])>();
        int pos = _columnOffsets[x];
        var data = PostData.Span;

        while (pos + 6 <= data.Length)
        {
            int end = data[pos] | (data[pos + 1] << 8);
            int top = data[pos + 2] | (data[pos + 3] << 8);
            int start = data[pos + 4] | (data[pos + 5] << 8);
            if (end == 0xFFFF)
                break;
            int pixelCount = end - top;
            if (pixelCount <= 0)
                break;
            var pixels = data.Slice(pos + 6, pixelCount).ToArray();
            top &= 0xFF; // top word: low byte = vertical offset, high byte = padding
            posts.Add((top, pixels));
            pos += 6 + pixelCount;
        }

        return posts;
    }
}
