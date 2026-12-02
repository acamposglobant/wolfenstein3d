using System.Buffers.Binary;
using System.Text;
using Wolf3D.Assets;

namespace Wolf3D.Tests;

/// <summary>
/// Tests for the VSWAP parser (walls, t_compshape sprites, digitized PCM
/// sounds) using synthetic archives.
/// </summary>
public class VswapArchiveTests
{
    // ---------------- Fixture builders ----------------

    /// <summary>
    /// Builds a VSWAP file image from wall pages, sprite pages (raw expanded
    /// sprite data, Carmack-compressed with literals only), and sound pages.
    /// </summary>
    private static byte[] BuildVswap(
        byte[][] walls, byte[][] sprites, byte[][] sounds,
        out int spriteStart, out int soundStart)
    {
        spriteStart = walls.Length;
        soundStart = walls.Length + sprites.Length;
        int chunks = walls.Length + sprites.Length + sounds.Length;

        int headerSize = 6 + chunks * 4 + chunks * 2;
        var offsets = new uint[chunks];
        var lengths = new ushort[chunks];

        var body = new List<byte>();
        int pos = headerSize;
        for (int i = 0; i < chunks; i++)
        {
            byte[] page = i < walls.Length ? walls[i]
                : i < walls.Length + sprites.Length ? sprites[i - walls.Length]
                : sounds[i - walls.Length - sprites.Length];

            offsets[i] = (uint)pos;
            lengths[i] = (ushort)page.Length;
            pos += page.Length;
        }

        var file = new List<byte>();
        file.Add((byte)(chunks & 0xFF));
        file.Add((byte)(chunks >> 8));
        file.Add((byte)(spriteStart & 0xFF));
        file.Add((byte)(spriteStart >> 8));
        file.Add((byte)(soundStart & 0xFF));
        file.Add((byte)(soundStart >> 8));
        foreach (uint o in offsets)
            file.AddRange(BitConverter.GetBytes(o));
        foreach (ushort l in lengths)
            file.AddRange(BitConverter.GetBytes(l));
        foreach (var page in walls.Concat(sprites).Concat(sounds))
            file.AddRange(page);

        return file.ToArray();
    }

    /// <summary>
    /// Carmack-compresses bytes using literals + escapes only (valid output).
    /// </summary>
    private static byte[] CarmackLiterals(byte[] data)
    {
        var outBytes = new List<byte>();
        for (int i = 0; i < data.Length; i += 2)
        {
            byte low = i < data.Length ? data[i] : (byte)0;
            byte high = i + 1 < data.Length ? data[i + 1] : (byte)0;
            if (high == 0xA7 || high == 0xA8)
            {
                outBytes.Add(0x00);
                outBytes.Add(high);
                outBytes.Add(low);
            }
            else
            {
                outBytes.Add(low);
                outBytes.Add(high);
            }
        }
        return outBytes.ToArray();
    }

    /// <summary>
    /// Builds a compressed sprite page: [expandedSize:word][carmack stream].
    /// </summary>
    private static byte[] BuildSpritePage(byte[] expandedSprite)
    {
        // Sprite data is word-aligned in real VSWAP files; pad to even length
        int expandedSize = expandedSprite.Length + (expandedSprite.Length % 2);
        var padded = new byte[expandedSize];
        expandedSprite.CopyTo(padded, 0);

        var chunk = new List<byte>
        {
            (byte)(expandedSize & 0xFF),
            (byte)(expandedSize >> 8)
        };
        chunk.AddRange(CarmackLiterals(padded));
        return chunk.ToArray();
    }

    /// <summary>
    /// Builds an expanded t_compshape sprite: a single opaque column.
    /// </summary>
    private static byte[] BuildSprite(int leftPix, int rightPix, int column, byte[] columnPixels, int top = 0)
    {
        var expanded = new List<byte>();
        expanded.Add((byte)(leftPix & 0xFF));
        expanded.Add((byte)(leftPix >> 8));
        expanded.Add((byte)(rightPix & 0xFF));
        expanded.Add((byte)(rightPix >> 8));

        // dataofs[64]: only the target column has data
        int postDataOffset = 4 + 64 * 2;
        for (int x = 0; x < 64; x++)
        {
            if (x == column)
            {
                expanded.Add((byte)(postDataOffset & 0xFF));
                expanded.Add((byte)(postDataOffset >> 8));
            }
            else
            {
                expanded.Add(0);
                expanded.Add(0);
            }
        }

        // Post: (end, top, start) + pixels + 0xFFFF terminator
        int end = top + columnPixels.Length;
        int start = 0;
        expanded.Add((byte)(end & 0xFF));
        expanded.Add((byte)(end >> 8));
        expanded.Add((byte)(top & 0xFF));
        expanded.Add((byte)(top >> 8));
        expanded.Add((byte)(start & 0xFF));
        expanded.Add((byte)(start >> 8));
        expanded.AddRange(columnPixels);
        expanded.Add(0xFF);
        expanded.Add(0xFF);

        return expanded.ToArray();
    }

    /// <summary>
    /// Builds a SoundInfoPage directory page.
    /// </summary>
    private static byte[] BuildSoundInfoPage(params (int startPage, int length)[] sounds)
    {
        var page = new byte[4096];
        BinaryPrimitives.WriteUInt16LittleEndian(page, (ushort)sounds.Length);
        for (int i = 0; i < sounds.Length; i++)
        {
            BinaryPrimitives.WriteInt32LittleEndian(page.AsSpan(2 + i * 8, 4), sounds[i].startPage);
            BinaryPrimitives.WriteInt32LittleEndian(page.AsSpan(2 + i * 8 + 4, 4), sounds[i].length);
        }
        return page;
    }

    // ---------------- Header parsing ----------------

    [Fact]
    public void Load_ParsesHeaderAndPageTable()
    {
        var wall = new byte[4096];
        var file = BuildVswap(new[] { wall }, Array.Empty<byte[]>(), Array.Empty<byte[]>(),
            out int spriteStart, out int soundStart);

        var archive = VswapArchive.Load(file);

        Assert.Equal(1, archive.ChunksInFile);
        Assert.Equal(1, archive.SpriteStart);
        Assert.Equal(1, archive.SoundStart);
        Assert.Equal(1, archive.WallCount);
        Assert.Equal(0, archive.SpriteCount);
        Assert.Equal(0, archive.SoundPageCount);
    }

    [Fact]
    public void Load_TruncatedFile_Throws()
    {
        Assert.Throws<VswapFormatException>(() => VswapArchive.Load(new byte[3]));
    }

    [Fact]
    public void Load_InvalidHeaderRanges_Throw()
    {
        // spriteStart > soundStart
        var file = new byte[100];
        BinaryPrimitives.WriteUInt16LittleEndian(file.AsSpan(0, 2), 3);   // chunks
        BinaryPrimitives.WriteUInt16LittleEndian(file.AsSpan(2, 2), 5);   // spriteStart
        BinaryPrimitives.WriteUInt16LittleEndian(file.AsSpan(4, 2), 2);   // soundStart

        Assert.Throws<VswapFormatException>(() => VswapArchive.Load(file));
    }

    [Fact]
    public void Load_OffsetPastFileEnd_Throws()
    {
        // 1 wall page whose offset points past the data area
        int chunks = 1;
        int headerSize = 6 + chunks * 6;
        var file = new byte[headerSize + 10];
        BinaryPrimitives.WriteUInt16LittleEndian(file.AsSpan(0, 2), (ushort)chunks);
        BinaryPrimitives.WriteUInt16LittleEndian(file.AsSpan(2, 2), 1);   // spriteStart
        BinaryPrimitives.WriteUInt16LittleEndian(file.AsSpan(4, 2), 1);   // soundStart
        BinaryPrimitives.WriteUInt32LittleEndian(file.AsSpan(6, 4), 99999);
        BinaryPrimitives.WriteUInt16LittleEndian(file.AsSpan(10, 2), 10);

        Assert.Throws<VswapFormatException>(() => VswapArchive.Load(file));
    }

    // ---------------- Walls ----------------

    [Fact]
    public void GetWallPage_ReturnsRawIndexedPage()
    {
        var wall = new byte[4096];
        wall[0] = 0x11;
        wall[4095] = 0x22;
        var file = BuildVswap(new[] { wall }, Array.Empty<byte[]>(), Array.Empty<byte[]>(), out _, out _);

        var archive = VswapArchive.Load(file);
        var page = archive.GetWallPage(0);

        Assert.Equal(4096, page.Length);
        Assert.Equal(0x11, page[0]);
        Assert.Equal(0x22, page[4095]);
    }

    [Fact]
    public void GetWallPage_IndexOutOfRange_Throws()
    {
        var wall = new byte[4096];
        var file = BuildVswap(new[] { wall }, Array.Empty<byte[]>(), Array.Empty<byte[]>(), out _, out _);
        var archive = VswapArchive.Load(file);

        Assert.Throws<ArgumentOutOfRangeException>(() => archive.GetWallPage(1));
    }

    // ---------------- Sprites ----------------

    [Fact]
    public void GetSpritePage_DecodesColumnPosts()
    {
        // Sprite with one column (x=10) of 5 opaque pixels starting at row 3
        byte[] pixels = { 1, 2, 3, 4, 5 };
        byte[] expanded = BuildSprite(leftPix: 10, rightPix: 10, column: 10, pixels, top: 3);
        byte[] compressed = BuildSpritePage(expanded);

        var file = BuildVswap(Array.Empty<byte[]>(), new[] { compressed }, Array.Empty<byte[]>(),
            out _, out _);
        var archive = VswapArchive.Load(file);

        var sprite = archive.GetSpritePage(0);
        Assert.Equal(10, sprite.LeftPix);
        Assert.Equal(10, sprite.RightPix);
        Assert.True(sprite.HasColumn(10));
        Assert.False(sprite.HasColumn(9));

        var posts = sprite.GetColumnPosts(10);
        Assert.Single(posts);
        Assert.Equal(3, posts[0].Top);
        Assert.Equal(pixels, posts[0].Pixels);
    }

    [Fact]
    public void GetSpritePage_EmptyColumn_ReturnsNoPosts()
    {
        byte[] expanded = BuildSprite(10, 10, 10, new byte[] { 5 }, top: 0);
        byte[] compressed = BuildSpritePage(expanded);
        var file = BuildVswap(Array.Empty<byte[]>(), new[] { compressed }, Array.Empty<byte[]>(), out _, out _);

        var sprite = VswapArchive.Load(file).GetSpritePage(0);
        Assert.Empty(sprite.GetColumnPosts(0));
        Assert.Empty(sprite.GetColumnPosts(63));
    }

    // ---------------- Sounds ----------------

    [Fact]
    public void GetSoundPage_ReassemblesMultiPageSound()
    {
        // 2 sound pages: sound 0 = 5000 bytes spanning 2 pages
        var soundData = new byte[5000];
        for (int i = 0; i < soundData.Length; i++)
            soundData[i] = (byte)(i & 0xFF);

        var page0 = soundData.AsSpan(0, 4096).ToArray();
        var page1 = soundData.AsSpan(4096, 904).ToArray();
        var infoPage = BuildSoundInfoPage((0, 5000));

        var file = BuildVswap(Array.Empty<byte[]>(), Array.Empty<byte[]>(),
            new[] { page0, page1, infoPage }, out _, out _);

        var archive = VswapArchive.Load(file);
        var pcm = archive.GetSoundPage(0);

        Assert.Equal(5000, pcm.Length);
        for (int i = 0; i < 5000; i++)
            Assert.Equal((byte)(i & 0xFF), pcm.Span[i]);
    }

    [Fact]
    public void GetSoundInfo_ParsesDirectory()
    {
        var infoPage = BuildSoundInfoPage((0, 100), (1, 2000));
        var file = BuildVswap(Array.Empty<byte[]>(), Array.Empty<byte[]>(),
            new[] { infoPage }, out _, out _);

        var archive = VswapArchive.Load(file);
        var (startPage, length) = archive.GetSoundInfo(1);

        Assert.Equal(1, startPage);
        Assert.Equal(2000, length);
    }

    [Fact]
    public void GetSoundInfo_IndexOutOfRange_Throws()
    {
        var infoPage = BuildSoundInfoPage((0, 100));
        var file = BuildVswap(Array.Empty<byte[]>(), Array.Empty<byte[]>(), new[] { infoPage }, out _, out _);

        var archive = VswapArchive.Load(file);
        Assert.Throws<ArgumentOutOfRangeException>(() => archive.GetSoundInfo(5));
    }

    // ---------------- Optional real-data integration test ----------------

    private static readonly string AssetsDir =
        Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "assets");

    private static bool RealVswapAvailable =>
        File.Exists(Path.Combine(AssetsDir, "VSWAP.WL6"));

    [Fact]
    public void Load_RealVswap_WhenAssetsPresent()
    {
        if (!RealVswapAvailable)
        {
            // Proprietary .WL6 assets are gitignored; CI skips this test.
            return;
        }

        var file = File.ReadAllBytes(Path.Combine(AssetsDir, "VSWAP.WL6"));
        var archive = VswapArchive.Load(file);

        // Registered WL6: 144 walls, 42 sprites (pages), sounds after
        Assert.True(archive.WallCount >= 100, $"Expected 100+ walls, got {archive.WallCount}");
        Assert.True(archive.SpriteCount > 0);
        Assert.True(archive.SoundPageCount > 0);

        // Wall pages are full 4096-byte indexed pages
        var wall = archive.GetWallPage(0);
        Assert.Equal(4096, wall.Length);
        Assert.Contains(wall.ToArray(), b => b != 0);

        // First sprite decodes without error
        var sprite = archive.GetSpritePage(0);
        Assert.InRange(sprite.LeftPix, 0, 63);
        Assert.InRange(sprite.RightPix, sprite.LeftPix, 63);

        // Sound 0 reassembles to a non-empty PCM buffer
        var pcm = archive.GetSoundPage(0);
        Assert.True(pcm.Length > 0);
    }
}
