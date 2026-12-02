using System.Buffers.Binary;

namespace Wolf3D.Assets;

/// <summary>
/// A PC Speaker sound effect (PCSound, ID_SD.H:42): timer bytes played at
/// the PC speaker's ~1193180 Hz pit divisor.
/// </summary>
public sealed class PcSound
{
    /// <summary>Length of the data array in bytes.</summary>
    public int Length { get; }

    /// <summary>Playback priority (higher wins).</summary>
    public ushort Priority { get; }

    /// <summary>Timer/frequency bytes (one per tick).</summary>
    public byte[] Data { get; }

    public PcSound(int length, ushort priority, byte[] data)
    {
        if (data.Length != length)
            throw new AudioFormatException($"PC sound data {data.Length} != length {length}.");
        Length = length;
        Priority = priority;
        Data = data;
    }
}

/// <summary>
/// An AdLib/OPL2 sound effect (AdLibSound, ID_SD.H:127): a 16-byte
/// Instrument register block, a block number, and frequency register data.
/// </summary>
public sealed class AdLibSound
{
    public const int InstrumentSize = 16;

    public int Length { get; }
    public ushort Priority { get; }

    /// <summary>16-byte OPL2 instrument register block (Instrument, ID_SD.H:112).</summary>
    public byte[] Instrument { get; }

    /// <summary>AdLib block register (octave/freq multiple) for alFreqH.</summary>
    public byte Block { get; }

    /// <summary>Register $A0 frequency bytes (one per tick).</summary>
    public byte[] Data { get; }

    public AdLibSound(int length, ushort priority, byte[] instrument, byte block, byte[] data)
    {
        if (instrument.Length != InstrumentSize)
            throw new AudioFormatException($"Instrument block must be {InstrumentSize} bytes.");
        if (data.Length != length)
            throw new AudioFormatException($"AdLib data {data.Length} != length {length}.");
        Length = length;
        Priority = priority;
        Instrument = instrument;
        Block = block;
        Data = data;
    }
}

/// <summary>
/// A digitized sound chunk stub: length and priority metadata (the PCM
/// payload lives in the VSWAP digitized pages — see <see cref="VswapArchive"/>).
/// </summary>
public sealed class DigiSound
{
    public int Length { get; }
    public ushort Priority { get; }

    public DigiSound(int length, ushort priority)
    {
        Length = length;
        Priority = priority;
    }
}

/// <summary>
/// One IMF (Id Music Format) OPL2 command: register, value, and delay tics
/// (4 bytes total; the stream runs at 700 Hz).
/// </summary>
public readonly record struct ImfCommand(byte Register, byte Value, ushort Delay);

/// <summary>
/// An IMF music track: a sequence of OPL2 register/delay packets.
/// </summary>
public sealed class ImfTrack
{
    /// <summary>OPL2 command packets.</summary>
    public ImfCommand[] Commands { get; }

    /// <summary>True if the stream carried a Type-1 (length-prefixed) header.</summary>
    public bool HasLengthHeader { get; }

    public ImfTrack(ImfCommand[] commands, bool hasLengthHeader)
    {
        Commands = commands;
        HasLengthHeader = hasLengthHeader;
    }

    /// <summary>Total duration in tics (700 Hz).</summary>
    public int TotalTics
    {
        get
        {
            int tics = 0;
            foreach (var command in Commands)
                tics += command.Delay;
            return tics;
        }
    }
}
