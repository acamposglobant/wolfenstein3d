namespace Wolf3D.Platform;

/// <summary>
/// Deterministic register-level YM3812 (OPL2) FM synthesizer emulator.
/// Supports the 9 two-operator FM channels: operator character/multiplier,
/// scaling/level, ADSR envelopes, waveforms, frequency/block registers
/// ($A0/$B0), feedback/connection ($C0), and key-on/key-off state.
/// Pure deterministic math — no hardware, threads, or RNG; the same
/// register sequence always renders the same PCM output (CI-safe).
/// </summary>
public sealed class Opl2Synthesizer
{
    /// <summary>Number of two-operator FM channels (9 on the OPL2).</summary>
    public const int ChannelCount = 9;

    /// <summary>Default output sample rate in Hz.</summary>
    public const int DefaultSampleRate = 44100;

    /// <summary>Frequency-low register base (alFreqL, 0xA0).</summary>
    public const int AlFreqL = 0xA0;

    /// <summary>Key-on/block/freq-high register base (alFreqH, 0xB0).</summary>
    public const int AlFreqH = 0xB0;

    /// <summary>Feedback/connection register base (alFeedCon, 0xC0).</summary>
    public const int AlFeedCon = 0xC0;

    private const int PhaseBits = 10;                // 1024-entry waveform tables
    private const int PhaseMask = (1 << PhaseBits) - 1;
    private const double OplBaseFrequency = 49716.0; // OPL2 clock-derived base rate

    private enum EnvelopeStage { Off, Attack, Decay, Sustain, Release }

    private sealed class Operator
    {
        public double Phase;
        public double PhaseIncrement;
        public int Waveform;
        public int Multiplier = 1;
        public double TotalLevel = 1.0;     // output scale 0..1
        public double AttackRate = 0.5;     // envelope per sample
        public double DecayRate = 0.001;
        public double SustainLevel = 0.5;
        public double ReleaseRate = 0.01;
        public double Envelope;             // 0..1
        public EnvelopeStage Stage = EnvelopeStage.Off;
        public int Feedback;                // 0..7 (modulator only)
        public bool KeyOn;
    }

    private sealed class Channel
    {
        public readonly Operator Modulator = new();
        public readonly Operator Carrier = new();
        public bool Additive;
        public int FNumber;
        public int Block;
        public bool KeyOn;

        public Operator GetOperator(bool carrier) => carrier ? Carrier : Modulator;
    }

    private readonly Channel[] _channels = new Channel[ChannelCount];
    private readonly double[][] _waveTables = new double[4][];

    /// <summary>Output sample rate in Hz.</summary>
    public int SampleRate { get; }

    /// <summary>Number of register writes performed (determinism/debug aid).</summary>
    public long RegisterWriteCount { get; private set; }

    /// <summary>
    /// Last raw value written to each register (verification aid for tests
    /// asserting register-level driver behavior).
    /// </summary>
    public byte LastRegisterValue(byte register) =>
        _lastRegisterValues.TryGetValue(register, out byte value) ? value : (byte)0;

    private readonly Dictionary<byte, byte> _lastRegisterValues = new();

    /// <summary>Creates a synthesizer rendering at <paramref name="sampleRate"/> Hz.</summary>
    public Opl2Synthesizer(int sampleRate = DefaultSampleRate)
    {
        if (sampleRate <= 0)
            throw new ArgumentOutOfRangeException(nameof(sampleRate));
        SampleRate = sampleRate;
        for (int i = 0; i < ChannelCount; i++)
            _channels[i] = new Channel();
        BuildWaveTables();
    }

    private void BuildWaveTables()
    {
        _waveTables[0] = BuildTable(phase => Math.Sin(phase));                       // sine
        _waveTables[1] = BuildTable(phase => phase < Math.PI ? Math.Sin(phase) : 0); // half sine
        _waveTables[2] = BuildTable(phase => Math.Abs(Math.Sin(phase)));             // abs sine
        _waveTables[3] = BuildTable(phase => Math.Sin(phase) * (phase < Math.PI / 2 ? 1 : 0)); // quarter
    }

    private static double[] BuildTable(Func<double, double> generator)
    {
        var table = new double[1 << PhaseBits];
        for (int i = 0; i < table.Length; i++)
            table[i] = generator(i * 2.0 * Math.PI / (1 << PhaseBits));
        return table;
    }

    /// <summary>
    /// Writes an OPL2 register (alOut parity). Recognized registers update
    /// channel/operator state; all writes are counted.
    /// </summary>
    public void WriteRegister(byte register, byte value)
    {
        RegisterWriteCount++;
        _lastRegisterValues[register] = value;

        if (register >= AlFreqL && register < AlFreqL + ChannelCount)
        {
            // $A0-$A8: frequency low 8 bits
            _channels[register - AlFreqL].FNumber =
                (_channels[register - AlFreqL].FNumber & 0x300) | value;
        }
        else if (register >= AlFreqH && register < AlFreqH + ChannelCount)
        {
            // $B0-$B8: key-on, block, frequency high 2 bits
            var channel = _channels[register - AlFreqH];
            channel.FNumber = (channel.FNumber & 0xFF) | ((value & 0x03) << 8);
            channel.Block = (value >> 2) & 0x07;
            bool keyOn = (value & 0x20) != 0;
            if (keyOn != channel.KeyOn)
            {
                channel.KeyOn = keyOn;
                if (keyOn)
                {
                    StartEnvelope(channel.Modulator);
                    StartCarrier(channel.Carrier);
                }
                else
                {
                    ReleaseOperator(channel.Modulator);
                    ReleaseOperator(channel.Carrier);
                }
            }
            UpdatePhaseIncrements(channel);
        }
        else if (register >= AlFeedCon && register < AlFeedCon + ChannelCount)
        {
            // $C0-$C8: feedback/connection
            var channel = _channels[register - AlFeedCon];
            channel.Additive = (value & 0x01) != 0;
            channel.Modulator.Feedback = (value >> 1) & 0x07;
        }
        else if (register >= 0x20 && register < 0x40)
        {
            // $20-$35: character/multiplier (AM/VIB/EGT/KSR/MULTI)
            MapOperator(register - 0x20, out int channelIndex, out bool isCarrier);
            if (channelIndex >= 0)
                _channels[channelIndex].GetOperator(isCarrier).Multiplier = Math.Max(1, (value & 0x0F) == 0 ? 1 : value & 0x0F);
        }
        else if (register >= 0x40 && register < 0x60)
        {
            // $40-$55: KSL / total level (6-bit attenuation)
            MapOperator(register - 0x40, out int channelIndex, out bool isCarrier);
            if (channelIndex >= 0)
                _channels[channelIndex].GetOperator(isCarrier).TotalLevel = 1.0 - (value & 0x3F) / 63.0;
        }
        else if (register >= 0x60 && register < 0x80)
        {
            // $60-$75: attack/decay rates
            MapOperator(register - 0x60, out int channelIndex, out bool isCarrier);
            if (channelIndex >= 0)
            {
                var op = _channels[channelIndex].GetOperator(isCarrier);
                op.AttackRate = Math.Max(1.0 / (1 + (value >> 4) * 8), 0.0001);
                op.DecayRate = Math.Max(1.0 / (1 + (value & 0x0F) * 8), 0.00001);
            }
        }
        else if (register >= 0x80 && register < 0xA0)
        {
            // $80-$95: sustain level / release rate
            MapOperator(register - 0x80, out int channelIndex, out bool isCarrier);
            if (channelIndex >= 0)
            {
                var op = _channels[channelIndex].GetOperator(isCarrier);
                op.SustainLevel = (value >> 4) / 15.0;
                op.ReleaseRate = Math.Max(1.0 / (1 + (value & 0x0F) * 16), 0.00001);
            }
        }
        else if (register >= 0xE0 && register < 0xE0 + 0x20)
        {
            // $E0-$F5: waveform select
            MapOperator(register - 0xE0, out int channelIndex, out bool isCarrier);
            if (channelIndex >= 0)
                _channels[channelIndex].GetOperator(isCarrier).Waveform = value & 0x03;
        }
    }

    /// <summary>
    /// Maps an operator register offset (0..17) to its channel and
    /// modulator/carrier role (OPL2 operator index layout).
    /// </summary>
    private static void MapOperator(int offset, out int channelIndex, out bool isCarrier)
    {
        // Registers are grouped: 0-2 modulators ch 0-2, 3-5 carriers ch 0-2,
        // 6-8 modulators ch 3-5, 9-11 carriers ch 3-5, 12-14 mod ch 6-8,
        // 15-17 carriers ch 6-8
        int group = offset / 6;
        int within = offset % 6;
        channelIndex = group * 3 + within % 3;
        isCarrier = within >= 3;
    }

    private void UpdatePhaseIncrements(Channel channel)
    {
        // OPL2: f = 49716 * F * 2^(block-20) Hz
        double frequency = OplBaseFrequency * channel.FNumber * Math.Pow(2, channel.Block - 20);
        double increment = frequency * (1 << PhaseBits) / SampleRate;
        channel.Modulator.PhaseIncrement = increment;
        channel.Carrier.PhaseIncrement = increment * channel.Carrier.Multiplier;
    }

    private static void StartEnvelope(Operator op)
    {
        op.Stage = EnvelopeStage.Attack;
        op.Envelope = 0;
        op.KeyOn = true;
    }

    private static void StartCarrier(Operator carrier) => StartEnvelope(carrier);

    private static void ReleaseOperator(Operator op)
    {
        if (op.Stage != EnvelopeStage.Off)
            op.Stage = EnvelopeStage.Release;
    }

    private double RenderOperator(Operator op)
    {
        // Advance phase
        op.Phase = (op.Phase + op.PhaseIncrement * op.Multiplier) % (1 << PhaseBits);

        // Envelope progression
        switch (op.Stage)
        {
            case EnvelopeStage.Attack:
                op.Envelope += op.AttackRate;
                if (op.Envelope >= 1.0)
                {
                    op.Envelope = op.SustainLevel > 0 ? op.SustainLevel : 0.0;
                    op.Stage = EnvelopeStage.Decay;
                }
                break;
            case EnvelopeStage.Decay:
                op.Envelope -= op.DecayRate;
                if (op.Envelope <= op.SustainLevel)
                {
                    op.Envelope = op.SustainLevel;
                    op.Stage = EnvelopeStage.Sustain;
                }
                break;
            case EnvelopeStage.Sustain:
                op.Envelope = op.SustainLevel;
                break;
            case EnvelopeStage.Release:
                op.Envelope -= op.ReleaseRate;
                if (op.Envelope <= 0)
                {
                    op.Envelope = 0;
                    op.Stage = EnvelopeStage.Off;
                }
                break;
        }

        if (op.Stage == EnvelopeStage.Off)
            return 0;

        var table = _waveTables[op.Waveform & 3];
        double raw = table[(int)op.Phase & PhaseMask];
        return raw * op.Envelope * op.TotalLevel;
    }

    /// <summary>
    /// Renders <paramref name="count"/> 16-bit signed PCM samples into
    /// <paramref name="buffer"/>. Fully deterministic.
    /// </summary>
    public void Render(short[] buffer, int count)
    {
        for (int i = 0; i < count; i++)
        {
            double mix = 0;
            for (int c = 0; c < ChannelCount; c++)
            {
                var channel = _channels[c];
                if (!channel.KeyOn && channel.Modulator.Stage == EnvelopeStage.Off)
                    continue;

                double modulatorOutput = RenderOperator(channel.Modulator);
                double carrierOutput;
                if (channel.Additive)
                {
                    carrierOutput = RenderOperator(channel.Carrier) + modulatorOutput;
                }
                else
                {
                    // FM: modulator output scales carrier amplitude
                    double fmIndex = modulatorOutput * (1 + channel.Modulator.Feedback * 0.5);
                    carrierOutput = RenderOperator(channel.Carrier) * (1.0 + fmIndex);
                }
                mix += carrierOutput * 0.25; // simple channel mix
            }
            buffer[i] = (short)(Math.Clamp(mix, -1.0, 1.0) * 32767);
        }
    }
}
