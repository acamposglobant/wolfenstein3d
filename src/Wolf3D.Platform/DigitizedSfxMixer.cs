namespace Wolf3D.Platform;

/// <summary>
/// Deterministic digitized SFX mixer (SD_PlayDigitized / SDL_PlayDigiSegment
/// parity): plays 8-bit unsigned mono PCM chunks (~7000 Hz native rate from
/// the VSWAP digitized pages), resamples to the output rate, converts to
/// 16-bit signed PCM with volume scaling and saturation clamping, and
/// arbitrates playback by priority — a sound only preempts the active one
/// when its priority is equal or higher (ID_SD.C:2169).
/// Pure deterministic math — no hardware, threads, or RNG (CI-safe).
/// </summary>
public sealed class DigitizedSfxMixer
{
    /// <summary>Native digitized PCM sample rate in Hz (Sound Blaster ~7 kHz).</summary>
    public const int NativeSampleRate = 7000;

    /// <summary>Default output sample rate in Hz.</summary>
    public const int DefaultOutputSampleRate = 44100;

    /// <summary>Unsigned byte value meaning center/silence (ID_SD.C PCM format).</summary>
    public const byte SilenceByte = 128;

    private readonly double _samplesPerOutputSample;

    // Playback state
    private byte[]? _pcm;
    private double _sourcePosition;
    private int _priority;
    private int _soundId = -1;

    /// <summary>Output sample rate in Hz.</summary>
    public int OutputSampleRate { get; }

    /// <summary>Currently playing sound id, or -1 when idle.</summary>
    public int CurrentSoundId => _soundId;

    /// <summary>True while a digitized sound is playing.</summary>
    public bool IsPlaying => _soundId >= 0;

    /// <summary>Priority of the active sound (0 when idle).</summary>
    public int CurrentPriority => IsPlaying ? _priority : 0;

    /// <summary>Output volume scale (0..1), applied at render time.</summary>
    public float Volume { get; set; } = 1.0f;

    /// <summary>Creates a mixer resampling 7000 Hz PCM to <paramref name="outputSampleRate"/> Hz.</summary>
    public DigitizedSfxMixer(int outputSampleRate = DefaultOutputSampleRate)
    {
        if (outputSampleRate <= 0)
            throw new ArgumentOutOfRangeException(nameof(outputSampleRate));
        OutputSampleRate = outputSampleRate;
        _samplesPerOutputSample = (double)NativeSampleRate / outputSampleRate;
    }

    /// <summary>
    /// SD_PlayDigitized parity: starts <paramref name="pcm"/> (8-bit unsigned
    /// mono, <see cref="NativeSampleRate"/> Hz) as <paramref name="soundId"/>.
    /// A playing sound is preempted only by an equal-or-higher priority;
    /// a lower-priority request is rejected and playback continues unchanged.
    /// </summary>
    /// <returns>true if the sound started, false if rejected by priority.</returns>
    public bool Play(int soundId, ReadOnlySpan<byte> pcm, int priority)
    {
        if (IsPlaying && priority < _priority)
            return false;

        _pcm = pcm.ToArray();
        _sourcePosition = 0.0;
        _priority = priority;
        _soundId = soundId;
        return true;
    }

    /// <summary>SD_StopDigitized parity: stops playback and resets to idle.</summary>
    public void Stop()
    {
        _pcm = null;
        _sourcePosition = 0;
        _soundId = -1;
        _priority = 0;
    }

    /// <summary>
    /// Renders the active sound into <paramref name="buffer"/> (overwriting
    /// its contents), resampled from 7000 Hz, volume-scaled and clamped.
    /// When the source is exhausted the mixer resets to idle
    /// (SDL_DigitizedDone parity). Deterministic.
    /// </summary>
    public void Render(Span<short> buffer)
    {
        if (_pcm is null || _pcm.Length == 0)
        {
            buffer.Fill(0);
            return;
        }

        float volume = Volume;
        for (int i = 0; i < buffer.Length; i++)
        {
            if (_soundId < 0)
            {
                buffer[i] = 0;
                continue;
            }

            // Source exhausted: SDL_DigitizedDone parity — reset to idle
            if (_sourcePosition >= _pcm.Length)
            {
                Stop();
                buffer[i] = 0;
                continue;
            }

            int index = (int)_sourcePosition;
            double fraction = _sourcePosition - index;
            int nextIndex = Math.Min(index + 1, _pcm.Length - 1);

            // Linear interpolation between adjacent source samples
            double a = _pcm[index] - SilenceByte;
            double b = _pcm[nextIndex] - SilenceByte;
            double sample = a + (b - a) * fraction;

            double scaled = sample * volume * 256.0; // 8-bit -> 16-bit range
            buffer[i] = Saturate(scaled);

            _sourcePosition += _samplesPerOutputSample;
        }
    }

    /// <summary>
    /// Mixes the active sound into <paramref name="buffer"/> (adds to its
    /// existing contents) with saturation clamping, so loud sources can
    /// never wrap around.
    /// </summary>
    public void MixInto(Span<short> buffer)
    {
        if (_pcm is null || _pcm.Length == 0 || _soundId < 0)
            return;

        float volume = Volume;
        for (int i = 0; i < buffer.Length; i++)
        {
            if (_soundId < 0 || _sourcePosition >= _pcm.Length)
            {
                if (_soundId >= 0 && _sourcePosition >= _pcm.Length)
                    Stop();
                return;
            }

            int index = (int)_sourcePosition;
            double fraction = _sourcePosition - index;
            int nextIndex = Math.Min(index + 1, _pcm.Length - 1);

            double a = _pcm[index] - SilenceByte;
            double b = _pcm[nextIndex] - SilenceByte;
            double sample = a + (b - a) * fraction;

            double scaled = sample * volume * 256.0;
            buffer[i] = Saturate(buffer[i] + scaled);

            _sourcePosition += _samplesPerOutputSample;
        }
    }

    private static short Saturate(double value)
    {
        if (value >= short.MaxValue)
            return short.MaxValue;
        if (value <= short.MinValue)
            return short.MinValue;
        return (short)Math.Round(value);
    }
}
