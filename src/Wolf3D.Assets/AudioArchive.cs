using System.Buffers.Binary;

namespace Wolf3D.Assets;

/// <summary>
/// Parses AUDIOHED.WL6 + AUDIOT.WL6 — the chunked audio archive holding
/// PC speaker SFX, AdLib/OPL2 SFX, digitized sound metadata, and IMF music.
/// Reference: <c>SD_Startup</c> / <c>CA_CacheAudioChunk</c> (WOLFSRC/ID_SD.C,
/// ID_CA.C) and the sound structs in WOLFSRC/ID_SD.H.
/// </summary>
/// <remarks>
/// <para>
/// <b>AUDIOHED</b>: <c>int32[]</c> chunk offsets into AUDIOT; adjacent
/// offsets define each chunk's length; the final entry is the EOF offset.
/// </para>
/// <para>
/// <b>AUDIOT</b> banks (NUMSOUNDS = 87 in .WL6):
/// <list type="bullet">
///   <item>Bank 0 <c>[0, N)</c>: PC speaker SFX (<c>PCSound</c>, ID_SD.H:42).</item>
///   <item>Bank 1 <c>[N, 2N)</c>: AdLib SFX (<c>AdLibSound</c>, ID_SD.H:127).</item>
///   <item>Bank 2 <c>[2N, 3N)</c>: digitized sound stubs (length + priority;
///   PCM payload lives in VSWAP digitized pages).</item>
///   <item>Bank 3 <c>[3N, end)</c>: IMF music tracks.</item>
/// </list>
/// </para>
/// </remarks>
public sealed class AudioArchive
{
    /// <summary>Number of sound slots per bank (NUMSOUNDS, 87 in .WL6).</summary>
    public const int NumSounds = 87;

    private readonly byte[] _audiot;
    private readonly int[] _offsets;

    private AudioArchive(byte[] audiot, int[] offsets)
    {
        _audiot = audiot;
        _offsets = offsets;
    }

    /// <summary>Number of chunks (AUDIOHED entries minus the EOF sentinel).</summary>
    public int ChunkCount => _offsets.Length - 1;

    /// <summary>Loads an audio archive from AUDIOHED + AUDIOT.</summary>
    public static AudioArchive Load(ReadOnlySpan<byte> audioHead, ReadOnlySpan<byte> audiot)
    {
        if (audioHead.Length < 4)
            throw new AudioFormatException($"AUDIOHED too small: {audioHead.Length} bytes.");

        int entryCount = audioHead.Length / 4;
        if (entryCount < 2)
            throw new AudioFormatException($"AUDIOHED has {entryCount} entries; need at least 2.");

        var offsets = new int[entryCount];
        for (int i = 0; i < entryCount; i++)
            offsets[i] = BinaryPrimitives.ReadInt32LittleEndian(audioHead.Slice(i * 4, 4));

        return new AudioArchive(audiot.ToArray(), offsets);
    }

    /// <summary>Gets the raw bytes of chunk <paramref name="index"/>.</summary>
    public ReadOnlySpan<byte> GetChunk(int index)
    {
        if (index < 0 || index >= ChunkCount)
            throw new ArgumentOutOfRangeException(nameof(index), $"Chunk {index} outside [0, {ChunkCount}).");

        int start = _offsets[index];
        int end = _offsets[index + 1];
        if (start < 0 || start > end || end > _audiot.Length)
            throw new AudioFormatException(
                $"Chunk {index}: invalid range [{start}, {end}) for file of {_audiot.Length} bytes.");

        return _audiot.AsSpan(start, end - start);
    }

    /// <summary>Parses PC speaker SFX <paramref name="index"/> (bank 0).</summary>
    public PcSound GetPcSound(int index)
    {
        var data = GetChunk(ValidateBank(index, 0));

        // SoundCommon: int32 length + ushort priority = 6 bytes
        if (data.Length < 6)
            throw new AudioFormatException($"PC sound chunk too small ({data.Length} bytes).");

        int length = BinaryPrimitives.ReadInt32LittleEndian(data);
        ushort priority = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(4, 2));
        var soundData = data.Slice(6).ToArray();

        if (soundData.Length < length)
            throw new AudioFormatException(
                $"PC sound: data {soundData.Length} < declared length {length}.");

        return new PcSound(length, priority, soundData);
    }

    /// <summary>Parses AdLib SFX <paramref name="index"/> (bank 1).</summary>
    public AdLibSound GetAdLibSound(int index)
    {
        var data = GetChunk(ValidateBank(index, 1));

        // SoundCommon (6) + Instrument (16) + block (1) = 23-byte header
        if (data.Length < 23)
            throw new AudioFormatException($"AdLib sound chunk too small ({data.Length} bytes).");

        int length = BinaryPrimitives.ReadInt32LittleEndian(data);
        ushort priority = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(4, 2));
        var instrument = data.Slice(6, 16).ToArray();
        byte block = data[22];
        var soundData = data.Slice(23).ToArray();

        if (soundData.Length < length)
            throw new AudioFormatException(
                $"AdLib sound: data {soundData.Length} < declared length {length}.");

        return new AdLibSound(length, priority, instrument, block, soundData);
    }

    /// <summary>Parses digitized sound stub <paramref name="index"/> (bank 2).</summary>
    public DigiSound GetDigiSound(int index)
    {
        var data = GetChunk(ValidateBank(index, 2));

        if (data.Length < 6)
            throw new AudioFormatException($"Digi sound chunk too small ({data.Length} bytes).");

        int length = BinaryPrimitives.ReadInt32LittleEndian(data);
        ushort priority = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(4, 2));
        return new DigiSound(length, priority);
    }

    /// <summary>Parses IMF music track <paramref name="index"/> (bank 3).</summary>
    public ImfTrack GetImfTrack(int index)
    {
        int chunk = 3 * NumSounds + index;
        if (chunk < 0 || chunk >= ChunkCount)
            throw new ArgumentOutOfRangeException(nameof(index), $"IMF track {index} outside chunk table.");

        var data = GetChunk(chunk);
        if (data.Length < 2)
            throw new AudioFormatException($"IMF chunk too small ({data.Length} bytes).");

        // Type-1 IMF: leading uint16 = byte length of the register/delay
        // stream. Type-0 (Songlib) has no header; heuristic: a Type-1 header
        // equals the remaining stream length exactly.
        int dataOffset = 0;
        bool hasLengthHeader = false;
        if (BinaryPrimitives.ReadUInt16LittleEndian(data) == data.Length - 2)
        {
            hasLengthHeader = true;
            dataOffset = 2;
        }

        var commands = new List<ImfCommand>();
        int pos = dataOffset;
        while (pos + 4 <= data.Length)
        {
            byte register = data[pos];
            byte value = data[pos + 1];
            ushort delay = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(pos + 2, 2));
            commands.Add(new ImfCommand(register, value, delay));
            pos += 4;
        }

        return new ImfTrack(commands.ToArray(), hasLengthHeader);
    }

    // ---------------- strongly-typed lookups ----------------

    /// <summary>Parses PC speaker SFX by <see cref="SoundName"/>.</summary>
    public PcSound GetPcSound(SoundName sound) => GetPcSound((int)sound);

    /// <summary>Parses AdLib SFX by <see cref="SoundName"/>.</summary>
    public AdLibSound GetAdLibSound(SoundName sound) => GetAdLibSound((int)sound);

    /// <summary>Parses digitized sound stub by <see cref="SoundName"/>.</summary>
    public DigiSound GetDigiSound(SoundName sound) => GetDigiSound((int)sound);

    /// <summary>Parses IMF music track by <see cref="MusicTrack"/>.</summary>
    public ImfTrack GetMusic(MusicTrack track) => GetImfTrack((int)track);

    // ---------------- internals ----------------

    private int ValidateBank(int index, int bank)
    {
        if (index < 0 || index >= NumSounds)
            throw new ArgumentOutOfRangeException(nameof(index), $"Sound {index} outside [0, {NumSounds}).");
        return bank * NumSounds + index;
    }
}
