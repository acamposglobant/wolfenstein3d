using System.Buffers.Binary;
using Wolf3D.Assets;

namespace Wolf3D.Tests;

/// <summary>
/// Tests for the AUDIOHED/AUDIOT parser (PC speaker SFX, AdLib SFX,
/// digitized stubs, IMF music) using synthetic fixtures.
/// </summary>
public class AudioArchiveTests
{
    private const int NumSounds = AudioArchive.NumSounds; // 87

    // ---------------- Fixture builders ----------------

    /// <summary>
    /// Builds an AUDIOHED (int32 offsets, final entry = EOF) and AUDIOT
    /// from a list of chunk payloads.
    /// </summary>
    private static (byte[] Head, byte[] Audiot) BuildAudio(params byte[][] chunks)
    {
        var head = new byte[(chunks.Length + 1) * 4];
        int offset = 0;
        for (int i = 0; i < chunks.Length; i++)
        {
            BinaryPrimitives.WriteInt32LittleEndian(head.AsSpan(i * 4, 4), offset);
            offset += chunks[i].Length;
        }
        BinaryPrimitives.WriteInt32LittleEndian(head.AsSpan(chunks.Length * 4, 4), offset);

        var audiot = new byte[offset];
        int pos = 0;
        foreach (var chunk in chunks)
        {
            chunk.CopyTo(audiot, pos);
            pos += chunk.Length;
        }
        return (head, audiot);
    }

    private static byte[] BuildPcSound(ushort priority, byte[] data)
    {
        var chunk = new List<byte>();
        chunk.AddRange(BitConverter.GetBytes(data.Length));
        chunk.AddRange(BitConverter.GetBytes(priority));
        chunk.AddRange(data);
        return chunk.ToArray();
    }

    private static byte[] BuildAdLibSound(ushort priority, byte block, byte[] data)
    {
        var chunk = new List<byte>();
        chunk.AddRange(BitConverter.GetBytes(data.Length));
        chunk.AddRange(BitConverter.GetBytes(priority));
        chunk.AddRange(new byte[16]); // instrument block
        chunk.Add(block);
        chunk.AddRange(data);
        return chunk.ToArray();
    }

    private static byte[] BuildDigiSound(ushort priority, int length)
    {
        var chunk = new byte[6];
        BinaryPrimitives.WriteInt32LittleEndian(chunk, length);
        BinaryPrimitives.WriteUInt16LittleEndian(chunk.AsSpan(4, 2), priority);
        return chunk;
    }

    private static byte[] BuildImfStream(params (byte reg, byte val, ushort delay)[] commands)
    {
        var chunk = new List<byte>();
        foreach (var (reg, val, delay) in commands)
        {
            chunk.Add(reg);
            chunk.Add(val);
            chunk.AddRange(BitConverter.GetBytes(delay));
        }
        return chunk.ToArray();
    }

    /// <summary>
    /// Builds a full synthetic archive: 87 PC sounds, 87 AdLib sounds,
    /// 87 digi stubs, and 1 IMF track.
    /// </summary>
    private static (byte[] Head, byte[] Audiot) BuildFullArchive()
    {
        var chunks = new List<byte[]>();
        for (int i = 0; i < NumSounds; i++)
            chunks.Add(BuildPcSound(100, new byte[] { 0x40, 0x30 }));
        for (int i = 0; i < NumSounds; i++)
            chunks.Add(BuildAdLibSound(200, 0x02, new byte[] { 0x10, 0x20 }));
        for (int i = 0; i < NumSounds; i++)
            chunks.Add(BuildDigiSound(200, 4096));
        chunks.Add(BuildImfStream((0x20, 0x01, 5), (0x40, 0x10, 10)));

        return BuildAudio(chunks.ToArray());
    }

    /// <summary>
    /// Builds a full synthetic archive with a custom PC sound at index 0
    /// and/or a custom IMF track.
    /// </summary>
    private static (byte[] Head, byte[] Audiot) BuildFullArchiveWith(
        byte[]? pcSound = null, byte[]? imfTrack = null)
    {
        var chunks = new List<byte[]>();
        for (int i = 0; i < NumSounds; i++)
            chunks.Add(pcSound ?? BuildPcSound(100, new byte[] { 0x40, 0x30 }));
        for (int i = 0; i < NumSounds; i++)
            chunks.Add(BuildAdLibSound(200, 0x02, new byte[] { 0x10, 0x20 }));
        for (int i = 0; i < NumSounds; i++)
            chunks.Add(BuildDigiSound(200, 4096));
        chunks.Add(imfTrack ?? BuildImfStream((0x20, 0x01, 5)));

        return BuildAudio(chunks.ToArray());
    }

    // ---------------- Tests ----------------

    [Fact]
    public void Load_ParsesOffsetsAndChunkCount()
    {
        var (head, audiot) = BuildAudio(new byte[10], new byte[20]);
        var archive = AudioArchive.Load(head, audiot);

        Assert.Equal(2, archive.ChunkCount);
    }

    [Fact]
    public void GetPcSound_ParsesHeaderAndData()
    {
        byte[] pcData = { 0x40, 0x30, 0x20 };
        var (head, audiot) = BuildFullArchiveWith(pcSound: BuildPcSound(50, pcData));
        var archive = AudioArchive.Load(head, audiot);

        var sound = archive.GetPcSound(0);
        Assert.Equal(3, sound.Length);
        Assert.Equal(50, sound.Priority);
        Assert.Equal(pcData, sound.Data);
    }

    [Fact]
    public void GetAdLibSound_ParsesInstrumentBlockAndBlock()
    {
        var (head, audiot) = BuildFullArchive();
        var archive = AudioArchive.Load(head, audiot);

        var sound = archive.GetAdLibSound(0);
        Assert.Equal(16, sound.Instrument.Length);
        Assert.Equal(0x02, sound.Block);
        Assert.Equal(200, sound.Priority);
    }

    [Fact]
    public void GetDigiSound_ParsesStub()
    {
        var (head, audiot) = BuildFullArchive();
        var archive = AudioArchive.Load(head, audiot);

        var sound = archive.GetDigiSound(5);
        Assert.Equal(4096, sound.Length);
        Assert.Equal(200, sound.Priority);
    }

    [Fact]
    public void GetImfTrack_ParsesType1HeaderAndCommands()
    {
        // Build an IMF stream with a Type-1 length header
        var commands = new (byte, byte, ushort)[] { (0x20, 0x01, 5), (0x40, 0x02, 10) };
        byte[] stream = BuildImfStream(commands);
        var chunk = new List<byte>();
        chunk.AddRange(BitConverter.GetBytes((ushort)stream.Length)); // Type-1 header
        chunk.AddRange(stream);

        var (head, audiot) = BuildFullArchiveWith(imfTrack: chunk.ToArray());
        var archive = AudioArchive.Load(head, audiot);

        var track = archive.GetImfTrack(0);
        Assert.True(track.HasLengthHeader);
        Assert.Equal(2, track.Commands.Length);
        Assert.Equal(0x20, track.Commands[0].Register);
        Assert.Equal(0x01, track.Commands[0].Value);
        Assert.Equal(5, track.Commands[0].Delay);
        Assert.Equal(15, track.TotalTics);
    }

    [Fact]
    public void GetImfTrack_Type0Stream_HasNoHeader()
    {
        byte[] stream = BuildImfStream((0x01, 0x02, 3));
        var (head, audiot) = BuildFullArchiveWith(imfTrack: stream);
        var archive = AudioArchive.Load(head, audiot);

        var track = archive.GetImfTrack(0);
        Assert.False(track.HasLengthHeader);
        Assert.Single(track.Commands);
    }

    [Fact]
    public void GetChunk_InvalidRange_Throws()
    {
        var (head, audiot) = BuildAudio(new byte[10]);
        // Corrupt: second offset smaller than first
        var head2 = new byte[8];
        BinaryPrimitives.WriteInt32LittleEndian(head2.AsSpan(0, 4), 5);
        BinaryPrimitives.WriteInt32LittleEndian(head2.AsSpan(4, 4), 3);

        var archive = AudioArchive.Load(head2, audiot);
        Assert.Throws<AudioFormatException>(() => archive.GetChunk(0));
    }

    [Fact]
    public void GetPcSound_IndexOutOfRange_Throws()
    {
        var (head, audiot) = BuildFullArchive();
        var archive = AudioArchive.Load(head, audiot);

        Assert.Throws<ArgumentOutOfRangeException>(() => archive.GetPcSound(87));
    }

    [Fact]
    public void Load_TooFewEntries_Throws()
    {
        Assert.Throws<AudioFormatException>(
            () => AudioArchive.Load(new byte[4], new byte[10]));
    }

    // ---------------- Optional real-data integration test ----------------

    private static readonly string AssetsDir =
        Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "assets");

    private static bool RealAudioAssetsAvailable =>
        File.Exists(Path.Combine(AssetsDir, "AUDIOHED.WL6")) &&
        File.Exists(Path.Combine(AssetsDir, "AUDIOT.WL6"));

    [Fact]
    public void Load_RealAudiot_WhenAssetsPresent()
    {
        if (!RealAudioAssetsAvailable)
        {
            // Proprietary .WL6 assets are gitignored; CI skips this test.
            return;
        }

        var head = File.ReadAllBytes(Path.Combine(AssetsDir, "AUDIOHED.WL6"));
        var audiot = File.ReadAllBytes(Path.Combine(AssetsDir, "AUDIOT.WL6"));
        var archive = AudioArchive.Load(head, audiot);

        // Registered WL6: 87 PC + 87 AdLib + 87 digi + 6 IMF tracks
        Assert.True(archive.ChunkCount >= 3 * AudioArchive.NumSounds);

        // First PC sound parses with a positive length
        var pc = archive.GetPcSound(0);
        Assert.True(pc.Length > 0);

        // First AdLib sound parses with a 16-byte instrument
        var adlib = archive.GetAdLibSound(0);
        Assert.Equal(16, adlib.Instrument.Length);

        // First IMF track parses with commands
        var track = archive.GetImfTrack(0);
        Assert.True(track.Commands.Length > 0);
    }
}
