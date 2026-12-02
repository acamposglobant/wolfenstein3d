namespace Wolf3D.Platform;

/// <summary>
/// Indexed 320×200 VGA framebuffer with the VL_* drawing primitives from
/// WOLFSRC/ID_VL.C. Row-major: index = y * 320 + x.
/// </summary>
public sealed class VideoBuffer
{
    /// <summary>Screen width in pixels (320).</summary>
    public const int Width = 320;

    /// <summary>Screen height in pixels (200).</summary>
    public const int Height = 200;

    /// <summary>Total pixel count (64000).</summary>
    public const int PixelCount = Width * Height;

    private readonly byte[] _pixels = new byte[PixelCount];

    /// <summary>The raw indexed framebuffer (row-major, 320×200).</summary>
    public byte[] Pixels => _pixels;

    /// <summary>Reads the indexed color at (<paramref name="x"/>, <paramref name="y"/>).</summary>
    public byte GetPixel(int x, int y)
    {
        ValidateBounds(x, y);
        return _pixels[y * Width + x];
    }

    /// <summary>VL_Plot (ID_VL.C:601) — sets a single pixel.</summary>
    public void Plot(int x, int y, byte color)
    {
        ValidateBounds(x, y);
        _pixels[y * Width + x] = color;
    }

    /// <summary>VL_Hlin (ID_VL.C:620) — draws a horizontal line.</summary>
    public void Hlin(int x, int y, int width, byte color)
    {
        ValidateBounds(x, y);
        if (width < 0 || x + width > Width)
            throw new ArgumentOutOfRangeException(nameof(width), $"Hlin span [{x}, {x + width}) exceeds screen width {Width}.");
        Array.Fill(_pixels, color, y * Width + x, width);
    }

    /// <summary>VL_Vlin (ID_VL.C:665) — draws a vertical line.</summary>
    public void Vlin(int x, int y, int height, byte color)
    {
        ValidateBounds(x, y);
        if (height < 0 || y + height > Height)
            throw new ArgumentOutOfRangeException(nameof(height), $"Vlin span [{y}, {y + height}) exceeds screen height {Height}.");
        for (int row = y; row < y + height; row++)
            _pixels[row * Width + x] = color;
    }

    /// <summary>VL_Bar (ID_VL.C:692) — fills a rectangle.</summary>
    public void Bar(int x, int y, int width, int height, byte color)
    {
        if (width < 0 || x + width > Width)
            throw new ArgumentOutOfRangeException(nameof(width), $"Bar width [{x}, {x + width}) exceeds screen width {Width}.");
        if (height < 0 || y + height > Height)
            throw new ArgumentOutOfRangeException(nameof(height), $"Bar height [{y}, {y + height}) exceeds screen height {Height}.");
        for (int row = y; row < y + height; row++)
            Array.Fill(_pixels, color, row * Width + x, width);
    }

    /// <summary>Fills the entire framebuffer with <paramref name="color"/>.</summary>
    public void Clear(byte color = 0) => Array.Fill(_pixels, color);

    /// <summary>
    /// Converts the indexed framebuffer to RGBA using a 256-entry palette
    /// (0xAARRGGBB). Returns a uint[64000] suitable for GPU upload.
    /// </summary>
    public uint[] ToRgba(ReadOnlySpan<uint> palette)
    {
        if (palette.Length < 256)
            throw new ArgumentException("Palette must contain 256 entries.", nameof(palette));

        var output = new uint[PixelCount];
        for (int i = 0; i < PixelCount; i++)
            output[i] = palette[_pixels[i]];
        return output;
    }

    /// <summary>
    /// Converts the indexed framebuffer to RGBA bytes (BGRA byte order,
    /// 256000 bytes) for software surfaces.
    /// </summary>
    public byte[] ToRgbaBytes(ReadOnlySpan<uint> palette)
    {
        var rgba = ToRgba(palette);
        var output = new byte[PixelCount * 4];
        for (int i = 0; i < PixelCount; i++)
        {
            output[i * 4] = (byte)(rgba[i] & 0xFF);
            output[i * 4 + 1] = (byte)((rgba[i] >> 8) & 0xFF);
            output[i * 4 + 2] = (byte)((rgba[i] >> 16) & 0xFF);
            output[i * 4 + 3] = (byte)((rgba[i] >> 24) & 0xFF);
        }
        return output;
    }

    private static void ValidateBounds(int x, int y)
    {
        if (x < 0 || x >= Width)
            throw new ArgumentOutOfRangeException(nameof(x), $"x={x} outside [0, {Width}).");
        if (y < 0 || y >= Height)
            throw new ArgumentOutOfRangeException(nameof(y), $"y={y} outside [0, {Height}).");
    }
}
