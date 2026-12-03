using Wolf3D.Assets;

namespace Wolf3D.Platform;

/// <summary>
/// Deterministic PC speaker square-wave synthesizer (SDL_PCService /
/// SDL_PlayPCSound parity): steps <see cref="PcSound.Data"/> frequency bytes
/// at 140 Hz (700/5 tics), converts each non-zero byte to a PIT timer
/// divisor (<c>divisor = b * 60</c>, <c>freq = 1193181.0 / divisor</c> —
/// pcSoundLookup, ID_SD.C:1995) driving a clean square-wave oscillator, and
/// gates the speaker off (silence) for zero bytes. Priority arbitration
/// matches SDL_PlaySound: equal or higher priority preempts, lower priority
/// is rejected while a sound is active. Pure deterministic math — no
/// hardware, threads, or RNG (CI-safe).
/// </summary>
public sealed class PcSpeakerSynthesizer
{
    /// <summary>PC speaker register-step rate in Hz (700/5, ID_SD.C).</summary>
    public const int ServiceRate = 140;

    /// <summary>PIT chip input frequency in Hz (8253/8254 channel 2 clock).</summary>
    public const double PitFrequency = 1193181.0;

    /// <summary>Default output sample rate in Hz.</summary>
    public const int DefaultSampleRate = 44100;

    /// <summary>Byte value that gates the speaker off (silence).</summary>
    public const byte SilenceByte = 0;

    private PcSound? _sound;
    private int _position;
    private int _priority;
    private int _soundId = -1;
    private int _lastByte = -1;
    private double _phase;
    private bool _gateOn;

    /// <summary>Output sample rate in Hz.</summary>
    public int SampleRate { get; }

    /// <summary>Currently playing sound id, or -1 when idle.</summary>
    public int CurrentSoundId => _soundId;

    /// <summary>True while a PC speaker sound is playing.</summary>
    public bool IsPlaying => _soundId >= 0;

    /// <summary>Priority of the active sound (0 when idle).</summary>
    public int CurrentPriority => IsPlaying ? _priority : 0;

    /// <summary>
    /// The PIT divisor currently programmed (0 when the speaker is gated
    /// off or idle). Parity with the 8253/8254 channel 2 latch.
    /// </summary>
    public int CurrentDivisor { get; private set; }

    /// <summary>
    /// The speaker output frequency in Hz implied by the current divisor
    /// (0 when gated off or idle).
    /// </summary>
    public double CurrentFrequency => CurrentDivisor > 0 ? PitFrequency / CurrentDivisor : 0.0;

    /// <summary>Output volume scale (0..1), applied at render time.</summary>
    public float Volume { get; set; } = 1.0f;

    /// <summary>Creates a synthesizer rendering at <paramref name="sampleRate"/> Hz.</summary>
    public PcSpeakerSynthesizer(int sampleRate = DefaultSampleRate)
    {
        if (sampleRate <= 0)
            throw new ArgumentOutOfRangeException(nameof(sampleRate));
        SampleRate = sampleRate;
    }

    /// <summary>
    /// PIT divisor formula parity (pcSoundLookup, ID_SD.C:1995):
    /// <c>divisor = b * 60</c>, yielding <c>freq = 1193181.0 / divisor</c>.
    /// </summary>
    public static int DivisorFor(byte value) => value * 60;

    /// <summary>
    /// SDL_PlayPCSound parity: starts <paramref name="sound"/> as
    /// <paramref name="soundId"/>. A playing sound is preempted only by an
    /// equal-or-higher priority; a lower-priority request is rejected and
    /// playback continues unchanged.
    /// </summary>
    /// <returns>true if the sound started, false if rejected by priority.</returns>
    public bool Play(int soundId, PcSound sound, int priority)
    {
        if (IsPlaying && priority < _priority)
            return false;

        _sound = sound;
        _position = 0;
        _priority = priority;
        _soundId = soundId;
        _lastByte = -1;
        _phase = 0;
        _gateOn = false;
        CurrentDivisor = 0;
        return true;
    }

    /// <summary>SDL_PCStopSound parity: stops playback and gates the speaker off.</summary>
    public void Stop()
    {
        _sound = null;
        _position = 0;
        _soundId = -1;
        _priority = 0;
        _lastByte = -1;
        _gateOn = false;
        CurrentDivisor = 0;
    }

    /// <summary>
    /// SDL_PCService parity: one 140 Hz tick (700/5). Reads the next
    /// frequency byte — non-zero programs the PIT divisor (speaker on),
    /// zero gates the speaker off — and resets to idle when the data is
    /// exhausted (SDL_SoundFinished parity).
    /// </summary>
    /// <returns>true while the sound is still active.</returns>
    public bool Service()
    {
        if (_sound is null)
            return false;

        byte s = _sound.Data[_position++];
        if (s != _lastByte)
        {
            _lastByte = s;
            if (s != 0)
            {
                CurrentDivisor = DivisorFor(s);
                _gateOn = true;
            }
            else
            {
                _gateOn = false;
                CurrentDivisor = 0;
            }
        }

        if (_position >= _sound.Length)
        {
            Stop();
            return false;
        }
        return true;
    }

    /// <summary>
    /// Renders <paramref name="buffer"/> with the square-wave output of the
    /// active sound: +amplitude/-amplitude at the programmed PIT frequency,
    /// 0 while gated off, volume-scaled 16-bit signed PCM. Deterministic.
    /// </summary>
    public void Render(Span<short> buffer)
    {
        if (_sound is null || !_gateOn || CurrentDivisor == 0)
        {
            buffer.Fill(0);
            return;
        }

        double frequency = PitFrequency / CurrentDivisor;
        double phasePerSample = frequency / SampleRate;
        float amplitude = Volume * 16384f; // half-scale square wave

        for (int i = 0; i < buffer.Length; i++)
        {
            buffer[i] = (short)(_phase < 0.5 ? amplitude : -amplitude);
            _phase += phasePerSample;
            if (_phase >= 1.0)
                _phase -= Math.Floor(_phase);
        }
    }
}
