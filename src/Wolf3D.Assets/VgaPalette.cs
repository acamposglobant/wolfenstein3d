namespace Wolf3D.Assets;

/// <summary>
/// A 768-byte VGA DAC palette: 256 RGB triplets with 6-bit components
/// (0-63), plus helpers for 8-bit conversion.
/// </summary>
public sealed class VgaPalette
{
    public const int ColorCount = 256;
    public const int PaletteBytes = ColorCount * 3; // 768

    /// <summary>Raw 6-bit component values (0-63), 768 bytes.</summary>
    public byte[] Components { get; }

    public VgaPalette(byte[] components)
    {
        if (components.Length != PaletteBytes)
            throw new VgagraphFormatException(
                $"Palette must be {PaletteBytes} bytes, got {components.Length}.");
        Components = components;
    }

    /// <summary>Gets the 6-bit RGB triplet for a palette index.</summary>
    public (byte R, byte G, byte B) Get6Bit(int index)
    {
        if (index < 0 || index >= ColorCount)
            throw new ArgumentOutOfRangeException(nameof(index));
        return (Components[index * 3], Components[index * 3 + 1], Components[index * 3 + 2]);
    }

    /// <summary>Gets the 8-bit RGB triplet for a palette index (6-bit × 255/63).</summary>
    public (byte R, byte G, byte B) Get8Bit(int index)
    {
        var (r, g, b) = Get6Bit(index);
        return ((byte)(r * 255 / 63), (byte)(g * 255 / 63), (byte)(b * 255 / 63));
    }

    /// <summary>Converts the whole palette to 8-bit RGB bytes (768 bytes).</summary>
    public byte[] To8BitRgb()
    {
        var rgb = new byte[PaletteBytes];
        for (int i = 0; i < ColorCount; i++)
        {
            var (r, g, b) = Get8Bit(i);
            rgb[i * 3] = r;
            rgb[i * 3 + 1] = g;
            rgb[i * 3 + 2] = b;
        }
        return rgb;
    }

    /// <summary>Converts the whole palette to 8-bit RGBA bytes (1024 bytes, alpha 255).</summary>
    public byte[] To8BitRgba()
    {
        var rgba = new byte[ColorCount * 4];
        for (int i = 0; i < ColorCount; i++)
        {
            var (r, g, b) = Get8Bit(i);
            rgba[i * 4] = r;
            rgba[i * 4 + 1] = g;
            rgba[i * 4 + 2] = b;
            rgba[i * 4 + 3] = 255;
        }
        return rgba;
    }

    /// <summary>Parses a 768-byte palette chunk.</summary>
    public static VgaPalette Parse(ReadOnlySpan<byte> data)
    {
        if (data.Length < PaletteBytes)
            throw new VgagraphFormatException(
                $"Palette too small: {data.Length} bytes, need {PaletteBytes}.");
        return new VgaPalette(data.Slice(0, PaletteBytes).ToArray());
    }
}
