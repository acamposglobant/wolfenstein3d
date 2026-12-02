using Wolf3D.Assets;
using Wolf3D.Platform;

namespace Wolf3D.Tests;

/// <summary>
/// Verifies the 320×200 indexed framebuffer, VL_* primitives, and palette
/// conversion (ID_VL.C parity).
/// </summary>
public class VideoBufferTests
{
    [Fact]
    public void Dimensions_Match320x200()
    {
        Assert.Equal(320, VideoBuffer.Width);
        Assert.Equal(200, VideoBuffer.Height);
        Assert.Equal(64000, VideoBuffer.PixelCount);
        Assert.Equal(64000, new VideoBuffer().Pixels.Length);
    }

    [Fact]
    public void Plot_And_GetPixel_RoundTrip()
    {
        var buffer = new VideoBuffer();
        buffer.Plot(10, 20, 0x1F);
        Assert.Equal(0x1F, buffer.GetPixel(10, 20));
        Assert.Equal(0, buffer.GetPixel(0, 0));
    }

    [Fact]
    public void Plot_RowMajorLayout()
    {
        var buffer = new VideoBuffer();
        buffer.Plot(5, 3, 7);
        // index = y * 320 + x
        Assert.Equal(7, buffer.Pixels[3 * 320 + 5]);
    }

    [Fact]
    public void Plot_OutOfBounds_Throws()
    {
        var buffer = new VideoBuffer();
        Assert.Throws<ArgumentOutOfRangeException>(() => buffer.Plot(-1, 0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => buffer.Plot(320, 0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => buffer.Plot(0, -1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => buffer.Plot(0, 200, 1));
    }

    [Fact]
    public void Hlin_DrawsHorizontalSpan()
    {
        var buffer = new VideoBuffer();
        buffer.Hlin(10, 5, 20, 0x0A);
        for (int x = 10; x < 30; x++)
            Assert.Equal(0x0A, buffer.GetPixel(x, 5));
        Assert.Equal(0, buffer.GetPixel(9, 5));
        Assert.Equal(0, buffer.GetPixel(30, 5));
    }

    [Fact]
    public void Vlin_DrawsVerticalSpan()
    {
        var buffer = new VideoBuffer();
        buffer.Vlin(7, 11, 9, 0x33);
        for (int y = 11; y < 20; y++)
            Assert.Equal(0x33, buffer.GetPixel(7, y));
        Assert.Equal(0, buffer.GetPixel(7, 10));
        Assert.Equal(0, buffer.GetPixel(7, 20));
    }

    [Fact]
    public void Bar_FillsRectangle()
    {
        var buffer = new VideoBuffer();
        buffer.Bar(100, 50, 40, 30, 0x77);
        for (int y = 50; y < 80; y++)
            for (int x = 100; x < 140; x++)
                Assert.Equal(0x77, buffer.GetPixel(x, y));
        // Outside the bar remains untouched
        Assert.Equal(0, buffer.GetPixel(99, 50));
        Assert.Equal(0, buffer.GetPixel(100, 49));
        Assert.Equal(0, buffer.GetPixel(140, 50));
        Assert.Equal(0, buffer.GetPixel(100, 80));
    }

    [Fact]
    public void Hlin_Vlin_Bar_OutOfBounds_Throw()
    {
        var buffer = new VideoBuffer();
        Assert.Throws<ArgumentOutOfRangeException>(() => buffer.Hlin(300, 0, 21, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => buffer.Vlin(0, 195, 6, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => buffer.Bar(319, 0, 2, 2, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => buffer.Bar(0, 199, 1, 2, 1));
    }

    [Fact]
    public void Clear_FillsEntireBuffer()
    {
        var buffer = new VideoBuffer();
        buffer.Clear(0x2A);
        Assert.All(buffer.Pixels, p => Assert.Equal(0x2A, p));
    }

    [Fact]
    public void ToRgba_MapsIndexedColorsThroughPalette()
    {
        var buffer = new VideoBuffer();
        buffer.Plot(0, 0, 1);
        buffer.Plot(319, 199, 2);

        var palette = new uint[256];
        palette[1] = 0xFF112233;
        palette[2] = 0xFF445566;

        var rgba = buffer.ToRgba(palette);
        Assert.Equal(64000, rgba.Length);
        Assert.Equal(0xFF112233, rgba[0]);
        Assert.Equal(0xFF445566, rgba[63999]);
    }

    [Fact]
    public void ToRgbaBytes_Produces256000Bytes()
    {
        var buffer = new VideoBuffer();
        var rgba = buffer.ToRgbaBytes(new uint[256]);
        Assert.Equal(256000, rgba.Length);
    }

    [Fact]
    public void ToRgba_ShortPalette_Throws()
    {
        Assert.Throws<ArgumentException>(() => new VideoBuffer().ToRgba(new uint[255]));
    }
}

/// <summary>
/// Verifies 6-bit VGA DAC to 8-bit RGBA palette conversion.
/// </summary>
public class PaletteManagerTests
{
    [Fact]
    public void Expand6To8_MapsEndpointsAndMidpoints()
    {
        Assert.Equal(0, PaletteManager.Expand6To8(0));
        Assert.Equal(255, PaletteManager.Expand6To8(63));
        Assert.Equal(255 * 32 / 63, PaletteManager.Expand6To8(32));
    }

    [Fact]
    public void Expand6To8_OutOfRange_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => PaletteManager.Expand6To8(64));
    }

    [Fact]
    public void Load6Bit_ConvertsAll256Colors()
    {
        var manager = new PaletteManager();
        var components = new byte[768];
        // Color 1: (63, 0, 32) -> (255, 0, 129)
        components[3] = 63;
        components[5] = 32;
        // Color 255: (0, 63, 63) -> (0, 255, 255)
        components[255 * 3 + 1] = 63;
        components[255 * 3 + 2] = 63;

        manager.Load6Bit(components);

        Assert.Equal(0xFF000000u | 255u << 16 | 129u, manager.Palette[1]);
        Assert.Equal(0xFF000000u, manager.Palette[2]);
        Assert.Equal(0xFF000000u | 255u << 8 | 255u, manager.Palette[255]);
    }

    [Fact]
    public void Load6Bit_RoundTripsWithVgaPalette()
    {
        // Build a VgaPalette (Wolf3D.Assets) and feed it to PaletteManager
        var components = new byte[768];
        for (int i = 0; i < 768; i++)
            components[i] = (byte)(i % 64);
        var vgaPalette = VgaPalette.Parse(components);

        var manager = new PaletteManager();
        manager.Load6Bit(vgaPalette.Components);

        for (int i = 0; i < 256; i++)
        {
            var (r, g, b) = vgaPalette.Get6Bit(i);
            uint expected = 0xFF000000u
                | (uint)(PaletteManager.Expand6To8(r) << 16)
                | (uint)(PaletteManager.Expand6To8(g) << 8)
                | PaletteManager.Expand6To8(b);
            Assert.Equal(expected, manager.Palette[i]);
        }
    }

    [Fact]
    public void LoadRgba_CopiesEntries()
    {
        var manager = new PaletteManager();
        var rgba = new uint[256];
        rgba[7] = 0x8040C080;
        manager.LoadRgba(rgba);
        Assert.Equal(0x8040C080, manager.Palette[7]);
    }

    [Fact]
    public void PaletteChanged_FiresOnLoad()
    {
        var manager = new PaletteManager();
        int fired = 0;
        manager.PaletteChanged += () => fired++;
        manager.LoadRgba(new uint[256]);
        Assert.Equal(1, fired);
    }
}
