using Wolf3D.Assets;

namespace Wolf3D.Platform;

/// <summary>
/// Manages the active 256-color RGBA palette, converting 6-bit VGA DAC
/// components (0-63) from <see cref="VgaPalette"/> to 8-bit RGBA
/// (0xAARRGGBB). Mirrors the palette handling in ID_VL.C (VL_SetPalette /
/// VL_SetPaletteIntensity).
/// </summary>
public sealed class PaletteManager
{
    private readonly uint[] _palette = new uint[256];

    /// <summary>The active 256-entry RGBA palette (0xAARRGGBB).</summary>
    public uint[] Palette => _palette;

    /// <summary>Raised after the palette changes.</summary>
    public event Action? PaletteChanged;

    /// <summary>Loads a palette from 768 6-bit components (0-63).</summary>
    public void Load6Bit(ReadOnlySpan<byte> sixBitComponents)
    {
        if (sixBitComponents.Length < 768)
            throw new ArgumentException("Expected 768 6-bit components (256 colors).", nameof(sixBitComponents));

        for (int i = 0; i < 256; i++)
        {
            byte r = Expand6To8(sixBitComponents[i * 3]);
            byte g = Expand6To8(sixBitComponents[i * 3 + 1]);
            byte b = Expand6To8(sixBitComponents[i * 3 + 2]);
            _palette[i] = 0xFF000000u | (uint)(r << 16) | (uint)(g << 8) | b;
        }
        PaletteChanged?.Invoke();
    }

    /// <summary>Loads a palette directly from 8-bit RGBA entries.</summary>
    public void LoadRgba(ReadOnlySpan<uint> rgba)
    {
        if (rgba.Length < 256)
            throw new ArgumentException("Expected 256 RGBA entries.", nameof(rgba));
        for (int i = 0; i < 256; i++)
            _palette[i] = rgba[i];
        PaletteChanged?.Invoke();
    }

    /// <summary>Expands a 6-bit VGA DAC value (0-63) to 8-bit (0-255).</summary>
    public static byte Expand6To8(byte sixBit)
    {
        if (sixBit > 63)
            throw new ArgumentOutOfRangeException(nameof(sixBit), $"6-bit component {sixBit} outside [0, 63].");
        return (byte)(sixBit * 255 / 63);
    }
}
