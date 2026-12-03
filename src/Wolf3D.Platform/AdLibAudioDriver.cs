using Wolf3D.Assets;

namespace Wolf3D.Platform;

/// <summary>
/// AdLib audio driver over the <see cref="Opl2Synthesizer"/>: AdLib SFX
/// (SDL_ALPlaySound/SDL_ALSoundService parity, 140 Hz = 700/5 register
/// stepping) and IMF music (SDL_ALService parity, 700 Hz packet stepping
/// with looping). Deterministic — no threads or hardware.
/// </summary>
public sealed class AdLibAudioDriver
{
    /// <summary>AdLib SFX register-step rate: 700/5 = 140 Hz (ID_SD.C).</summary>
    public const int SfxServiceRate = 140;

    /// <summary>IMF music packet rate in Hz (700 Hz timer parity).</summary>
    public const int MusicServiceRate = 700;

    private readonly Opl2Synthesizer _synth;

    private byte[]? _sfxData;
    private int _sfxPosition;
    private byte _alBlock;
    private int _sfxPriority;
    private int _sfxId = -1;

    private ImfTrack? _musicTrack;
    private int _musicPosition;
    private int _musicTicsLeft;
    private bool _musicLoop;
    private float _musicVolume = 1.0f;

    /// <summary>Currently playing SFX id, or -1.</summary>
    public int CurrentSfxId => _sfxId;

    /// <summary>True while an AdLib SFX is playing.</summary>
    public bool IsSfxPlaying => _sfxId >= 0;

    /// <summary>Currently playing music id, or -1.</summary>
    public int CurrentMusicId { get; private set; } = -1;

    /// <summary>True while IMF music is playing.</summary>
    public bool IsMusicPlaying => _musicTrack is not null;

    /// <summary>Music volume scale (0..1) applied by the mixer.</summary>
    public float MusicVolume
    {
        get => _musicVolume;
        set => _musicVolume = Math.Clamp(value, 0f, 1f);
    }

    /// <summary>Creates a driver over <paramref name="synthesizer"/>.</summary>
    public AdLibAudioDriver(Opl2Synthesizer synthesizer)
    {
        _synth = synthesizer ?? throw new ArgumentNullException(nameof(synthesizer));
    }

    /// <summary>
    /// SDL_ALPlaySound parity: loads the 16-byte Instrument into channel 0,
    /// sets Block, and prepares $A0 frequency stepping at 140 Hz. A playing
    /// sound is preempted only by an equal-or-higher priority.
    /// </summary>
    public void PlaySfx(int soundId, AdLibSound sound, int priority)
    {
        if (IsSfxPlaying && priority < _sfxPriority)
            return; // lower priority than the active sound: ignored

        StopSfx();

        // Load instrument registers into channel 0 (SDL_AlSetFXInst parity)
        WriteInstrument(0, sound.Instrument);

        // alBlock = ((block & 7) << 2) | 0x20 (key-on + block), ID_SD.C:1432
        _alBlock = (byte)(((sound.Block & 7) << 2) | 0x20);
        _sfxData = sound.Data;
        _sfxPosition = 0;
        _sfxId = soundId;
        _sfxPriority = priority;
    }

    /// <summary>SDL_ALStopSound parity: silences the SFX channel.</summary>
    public void StopSfx()
    {
        _sfxId = -1;
        _sfxData = null;
        _synth.WriteRegister(Opl2Synthesizer.AlFreqH + 0, 0);
    }

    /// <summary>
    /// SDL_ALSoundService parity: steps the next $A0 frequency byte at
    /// 140 Hz (700/5). Returns true while the sound is still active.
    /// </summary>
    public bool ServiceSfx()
    {
        if (_sfxData is null)
            return false;

        byte s = _sfxData[_sfxPosition++];
        if (s == 0)
        {
            _synth.WriteRegister(Opl2Synthesizer.AlFreqH + 0, 0); // silence this tic
        }
        else
        {
            _synth.WriteRegister(Opl2Synthesizer.AlFreqL + 0, s);
            _synth.WriteRegister(Opl2Synthesizer.AlFreqH + 0, _alBlock);
        }

        if (_sfxPosition >= _sfxData.Length)
        {
            StopSfx();
            return false;
        }
        return true;
    }

    /// <summary>Starts IMF music with optional looping.</summary>
    public void PlayMusic(ImfTrack track, bool loop = true)
    {
        _musicTrack = track;
        _musicPosition = 0;
        _musicTicsLeft = 0;
        _musicLoop = loop;
        CurrentMusicId++;
    }

    /// <summary>Stops music playback.</summary>
    public void StopMusic() => _musicTrack = null;

    /// <summary>
    /// SDL_ALService parity: one 700 Hz tick; writes packets whose delay
    /// has elapsed to the chip, looping when enabled.
    /// </summary>
    public void MusicService()
    {
        if (_musicTrack is null)
            return;

        var commands = _musicTrack.Commands;
        if (commands.Length == 0)
            return;

        _musicTicsLeft--;
        while (_musicTicsLeft <= 0 && _musicPosition < commands.Length)
        {
            var command = commands[_musicPosition++];
            _synth.WriteRegister(command.Register, command.Value);
            _musicTicsLeft += command.Delay;
        }

        if (_musicPosition >= commands.Length)
        {
            if (_musicLoop)
            {
                _musicPosition = 0;
                _musicTicsLeft = 1;
            }
            else
            {
                _musicTrack = null;
            }
        }
    }

    /// <summary>
    /// Renders <paramref name="count"/> 16-bit signed PCM samples from the
    /// synthesizer, scaling the mix by <see cref="MusicVolume"/> (music
    /// volume scaling parity with the legacy mixer).
    /// </summary>
    public void Render(short[] buffer, int count)
    {
        _synth.Render(buffer, count);
        if (_musicVolume >= 0.999f)
            return;
        for (int i = 0; i < count; i++)
            buffer[i] = (short)(buffer[i] * _musicVolume);
    }

    /// <summary>Writes the 16-byte instrument to channel operator registers.</summary>
    private void WriteInstrument(int channel, byte[] instrument)
    {
        // Instrument layout (ID_SD.H:112): mChar, cChar, mScale, cScale,
        // mAttack, cAttack, mSus, cSus, mWave, cWave, nConn
        byte m = (byte)(0x20 + channel);          // modulator base
        byte c = (byte)(0x20 + 3 + channel);      // carrier base (simplified)

        // Register offsets from the operator base (ID_SD.EQU): alChar=0x20,
        // alScale=0x40, alAttack=0x60, alSus=0x80, alWave=0xE0.
        _synth.WriteRegister((byte)(m + 0x00), instrument[0]); // mChar
        _synth.WriteRegister((byte)(m + 0x20), instrument[2]); // mScale
        _synth.WriteRegister((byte)(m + 0x40), instrument[4]); // mAttack
        _synth.WriteRegister((byte)(m + 0x60), instrument[6]); // mSus
        _synth.WriteRegister((byte)(m + 0xC0), instrument[8]); // mWave
        _synth.WriteRegister((byte)(c + 0x00), instrument[1]); // cChar
        _synth.WriteRegister((byte)(c + 0x20), instrument[3]); // cScale
        _synth.WriteRegister((byte)(c + 0x40), instrument[5]); // cAttack
        _synth.WriteRegister((byte)(c + 0x60), instrument[7]); // cSus
        _synth.WriteRegister((byte)(c + 0xC0), instrument[9]); // cWave
        _synth.WriteRegister(Opl2Synthesizer.AlFeedCon, instrument[10]);       // nConn
    }
}
