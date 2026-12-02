using System.Buffers.Binary;

namespace Wolf3D.Assets;

/// <summary>
/// Parses VSWAP.WL6 — the paged archive holding wall textures, masked
/// sprites, and digitized sounds. Reference: <c>PM_Startup</c> /
/// <c>PM_GetPage</c> (WOLFSRC/ID_PM.C) and <c>t_compshape</c>
/// (WOLFSRC/WL_DEF.H:1072).
/// </summary>
/// <remarks>
/// <para>
/// File layout: 6-byte header (<c>ushort chunksInFile, spriteStart,
/// soundStart</c>), then <c>uint32[chunksInFile]</c> page offsets, then
/// <c>ushort[chunksInFile]</c> page lengths. Pages are 4096 bytes when
/// uncompressed; sprite and sound pages are Carmack-compressed.
/// </para>
/// <para>
/// Page ranges: walls <c>[0, spriteStart)</c>, sprites
/// <c>[spriteStart, soundStart)</c>, sounds <c>[soundStart, chunksInFile)</c>.
/// </para>
/// </remarks>
public sealed class VswapArchive
{
    /// <summary>Uncompressed page size in bytes.</summary>
    public const int PageSize = 4096;

    /// <summary>Total number of pages in the archive.</summary>
    public int ChunksInFile { get; }

    /// <summary>First sprite page index (walls are [0, SpriteStart)).</summary>
    public int SpriteStart { get; }

    /// <summary>First sound page index (sprites are [SpriteStart, SoundStart)).</summary>
    public int SoundStart { get; }

    private readonly byte[] _data;
    private readonly uint[] _offsets;
    private readonly ushort[] _lengths;

    private VswapArchive(byte[] data, uint[] offsets, ushort[] lengths, int spriteStart, int soundStart)
    {
        _data = data;
        _offsets = offsets;
        _lengths = lengths;
        SpriteStart = spriteStart;
        SoundStart = soundStart;
        ChunksInFile = offsets.Length;
    }

    /// <summary>Parses a VSWAP file image and validates its page table.</summary>
    public static VswapArchive Load(ReadOnlySpan<byte> file)
    {
        if (file.Length < 6)
            throw new VswapFormatException($"VSWAP too small: {file.Length} bytes.");

        int chunksInFile = BinaryPrimitives.ReadUInt16LittleEndian(file);
        int spriteStart = BinaryPrimitives.ReadUInt16LittleEndian(file.Slice(2, 2));
        int soundStart = BinaryPrimitives.ReadUInt16LittleEndian(file.Slice(4, 2));

        if (spriteStart > soundStart || soundStart > chunksInFile)
            throw new VswapFormatException(
                $"Invalid VSWAP header: chunks={chunksInFile}, spriteStart={spriteStart}, soundStart={soundStart}.");

        int offsetsStart = 6;
        int lengthsOffset = offsetsStart + chunksInFile * 4;
        int dataStart = lengthsOffset + chunksInFile * 2;
        if (file.Length < dataStart)
            throw new VswapFormatException(
                $"VSWAP truncated: need {dataStart} bytes for header tables, file has {file.Length}.");

        var offsets = new uint[chunksInFile];
        for (int i = 0; i < chunksInFile; i++)
            offsets[i] = BinaryPrimitives.ReadUInt32LittleEndian(file.Slice(offsetsStart + i * 4, 4));

        var lengths = new ushort[chunksInFile];
        for (int i = 0; i < chunksInFile; i++)
            lengths[i] = BinaryPrimitives.ReadUInt16LittleEndian(file.Slice(lengthsOffset + i * 2, 2));

        // Validate offsets point inside the file
        for (int i = 0; i < chunksInFile; i++)
        {
            if (offsets[i] != 0 && (offsets[i] < dataStart || offsets[i] + lengths[i] > file.Length))
                throw new VswapFormatException(
                    $"Page {i}: offset {offsets[i]} + length {lengths[i]} outside file ({file.Length} bytes).");
        }

        return new VswapArchive(file.ToArray(), offsets, lengths, spriteStart, soundStart);
    }

    /// <summary>Number of wall pages ([0, SpriteStart)).</summary>
    public int WallCount => SpriteStart;

    /// <summary>Number of sprite pages ([SpriteStart, SoundStart)).</summary>
    public int SpriteCount => SoundStart - SpriteStart;

    /// <summary>Number of digitized sound pages ([SoundStart, ChunksInFile)).</summary>
    public int SoundPageCount => ChunksInFile - SoundStart;

    /// <summary>
    /// Returns the raw 4096-byte indexed-palette page for wall texture
    /// <paramref name="index"/> (64×64, column-major).
    /// </summary>
    public ReadOnlySpan<byte> GetWallPage(int index)
    {
        if (index < 0 || index >= SpriteStart)
            throw new ArgumentOutOfRangeException(nameof(index), $"Wall index {index} outside [0, {SpriteStart}).");
        return GetPageBytes(index);
    }

    /// <summary>
    /// Decodes sprite page <paramref name="index"/> (0-based within the
    /// sprite range) into a <see cref="SpritePage"/>.
    /// </summary>
    public SpritePage GetSpritePage(int index)
    {
        int pageIndex = SpriteStart + index;
        if (index < 0 || pageIndex >= SoundStart)
            throw new ArgumentOutOfRangeException(nameof(index), $"Sprite index {index} outside [0, {SoundStart - SpriteStart}).");

        ReadOnlySpan<byte> compressed = GetPageBytes(pageIndex);
        byte[] expanded = CarmackDecoder.Expand(compressed.Slice(2),
            BinaryPrimitives.ReadUInt16LittleEndian(compressed));

        return ParseSprite(expanded);
    }

    /// <summary>
    /// Reassembles digitized sound <paramref name="index"/> (0-based) from
    /// its contiguous pages into unsigned 8-bit PCM samples.
    /// </summary>
    public ReadOnlyMemory<byte> GetSoundPage(int index)
    {
        var (startPage, length) = GetSoundInfo(index);
        var pcm = new byte[length];
        int written = 0;
        int page = SoundStart + startPage;
        while (written < length && page < ChunksInFile)
        {
            ReadOnlySpan<byte> pageData = GetPageBytes(page);
            int toCopy = Math.Min(pageData.Length, length - written);
            pageData.Slice(0, toCopy).CopyTo(pcm.AsSpan(written));
            written += toCopy;
            page++;
        }
        if (written < length)
            throw new VswapFormatException(
                $"Sound {index}: truncated after {written} of {length} bytes.");
        return pcm;
    }

    /// <summary>
    /// Reads the SoundInfoPage directory (stored in the final chunk(s)) and
    /// returns (startPage, length) for digitized sound <paramref name="index"/>.
    /// </summary>
    public (int StartPage, int Length) GetSoundInfo(int index)
    {
        // The sound info directory lives in the last pages of the file.
        // Format: ushort count, then count × (long startPage, long length).
        // It is located by scanning the final 4096-byte page for the
        // directory start; the original stores it as the last "sound".
        var lastPage = GetPageBytes(ChunksInFile - 1);

        // The directory is at the START of the last page:
        // [ushort count][count × (int32 startPage, int32 length)]
        int count = BinaryPrimitives.ReadUInt16LittleEndian(lastPage);
        if (count == 0 || count > 512)
            throw new VswapFormatException($"SoundInfoPage count {count} out of range.");

        if (index < 0 || index >= count)
            throw new ArgumentOutOfRangeException(nameof(index), $"Sound index {index} outside [0, {count}).");

        int entryOffset = 2 + index * 8;
        if (entryOffset + 8 > PageSize)
            throw new VswapFormatException($"SoundInfoPage entry {index} past page end.");

        int startPage = BinaryPrimitives.ReadInt32LittleEndian(lastPage.Slice(entryOffset, 4));
        int length = BinaryPrimitives.ReadInt32LittleEndian(lastPage.Slice(entryOffset + 4, 4));
        return (startPage, length);
    }

    // ---------------- internals ----------------

    private ReadOnlySpan<byte> GetPageBytes(int index)
    {
        if (index < 0 || index >= ChunksInFile)
            throw new ArgumentOutOfRangeException(nameof(index));
        int offset = (int)_offsets[index];
        int length = _lengths[index];
        if (offset + length > _data.Length)
            throw new VswapFormatException(
                $"Page {index}: offset {offset} + {length} exceeds file size {_data.Length}.");
        return _data.AsSpan(offset, length);
    }

    private static SpritePage ParseSprite(ReadOnlySpan<byte> expanded)
    {
        if (expanded.Length < 4)
            throw new VswapFormatException($"Sprite page too small: {expanded.Length} bytes.");

        int leftPix = BinaryPrimitives.ReadUInt16LittleEndian(expanded);
        int rightPix = BinaryPrimitives.ReadUInt16LittleEndian(expanded.Slice(2, 2));
        if (leftPix > rightPix || rightPix > 63)
            throw new VswapFormatException($"Sprite column range [{leftPix}, {rightPix}] invalid.");

        var columnOffsets = new int[64];
        Array.Fill(columnOffsets, -1);
        for (int x = leftPix; x <= rightPix; x++)
        {
            int ofs = BinaryPrimitives.ReadUInt16LittleEndian(expanded.Slice(4 + x * 2, 2));
            columnOffsets[x] = ofs;
        }

        // Post data begins after the 4-byte header + 64-entry dataofs table;
        // dataofs entries are absolute page offsets, so normalize to PostData.
        int postDataStart = 4 + 64 * 2;
        for (int x = leftPix; x <= rightPix; x++)
            columnOffsets[x] -= postDataStart;
        return new SpritePage(leftPix, rightPix, expanded.ToArray().AsMemory(postDataStart), columnOffsets);
    }
}
