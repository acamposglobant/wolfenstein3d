namespace Wolf3D.Assets;

/// <summary>
/// A de-planarized VGA picture: linear row-major indexed bitmap.
/// </summary>
public sealed class VgaPicture
{
    public int Width { get; }
    public int Height { get; }

    /// <summary>Row-major indexed pixels (palette indices 0-255).</summary>
    public byte[] Pixels { get; }

    public VgaPicture(int width, int height, byte[] pixels)
    {
        if (pixels.Length != width * height)
            throw new VgagraphFormatException(
                $"Pixel buffer {pixels.Length} != {width}×{height}.");
        Width = width;
        Height = height;
        Pixels = pixels;
    }

    /// <summary>Gets the palette index at (x, y) with bounds checking.</summary>
    public byte GetPixel(int x, int y)
    {
        if (x < 0 || x >= Width || y < 0 || y >= Height)
            throw new ArgumentOutOfRangeException(nameof(x), $"Pixel ({x}, {y}) outside {Width}×{Height}.");
        return Pixels[y * Width + x];
    }
}
