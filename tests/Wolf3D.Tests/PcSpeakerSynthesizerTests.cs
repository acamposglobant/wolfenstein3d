using Wolf3D.Assets;
using Wolf3D.Platform;

namespace Wolf3D.Tests;

/// <summary>
/// Verifies the deterministic PC speaker synthesizer (SDL_PCService /
/// SDL_PlayPCSound parity): PIT divisor formula, square-wave oscillation,
/// silence gating, 140 Hz step progression, priority arbitration, and
/// completion reset.
/// </summary>
public class PcSpeakerSynthesizerTests
{
    private static PcSound MakeSound(params byte[] data) =>
        new(data.Length, priority: 10, data);

    [Fact]
    public void DivisorFormula_ByteTimes60()
    {
        // pcSoundLookup[i] = i * 60 (ID_SD.C:1995)
        Assert.Equal(0, PcSpeakerSynthesizer.DivisorFor(0));
        Assert.Equal(60, PcSpeakerSynthesizer.DivisorFor(1));
        Assert.Equal(6000, PcSpeakerSynthesizer.DivisorFor(100));
        Assert.Equal(15240, PcSpeakerSynthesizer.DivisorFor(254));
    }

    [Fact]
    public void PitFrequency_FormulaMatchesLegacy()
    {
        var synth = new PcSpeakerSynthesizer();
        synth.Play(1, MakeSound(100, 100), priority: 10);
        synth.Service(); // programs divisor 6000

        Assert.Equal(6000, synth.CurrentDivisor);
        Assert.Equal(1193181.0 / 6000.0, synth.CurrentFrequency, 5);
    }

    [Fact]
    public void SquareWave_OscillatesAtExpectedPeriod()
    {
        const int sampleRate = 44100;
        var synth = new PcSpeakerSynthesizer(sampleRate);
        // b = 100 -> divisor 6000 -> ~198.86 Hz -> period ~221.7 samples
        synth.Play(1, MakeSound(100, 100), priority: 10);
        synth.Service();

        var buffer = new short[sampleRate]; // 1 second
        synth.Render(buffer);

        // Count sign transitions: 2 per period -> ~2 * 198.86 transitions
        int transitions = 0;
        for (int i = 1; i < buffer.Length; i++)
            if ((buffer[i - 1] < 0) != (buffer[i] < 0))
                transitions++;

        double expectedPeriod = sampleRate / (1193181.0 / 6000.0);
        Assert.InRange(transitions, 2 * 198 - 4, 2 * 199 + 4);

        // Only two amplitude levels (+amp / -amp)
        var levels = buffer.Select(Math.Abs).Where(v => v != 0).Distinct().ToList();
        Assert.Single(levels);
    }

    [Fact]
    public void ZeroByte_GatesSpeakerToSilence()
    {
        var synth = new PcSpeakerSynthesizer();
        synth.Play(1, MakeSound(100, 0, 100, 100), priority: 10);

        synth.Service(); // b=100 -> on
        var on = new short[100];
        synth.Render(on);
        Assert.Contains(on, s => s != 0);

        synth.Service(); // b=0 -> gate off
        Assert.Equal(0, synth.CurrentDivisor);
        Assert.Equal(0.0, synth.CurrentFrequency);
        var off = new short[100];
        synth.Render(off);
        Assert.DoesNotContain(off, s => s != 0);

        synth.Service(); // b=100 -> back on
        var again = new short[100];
        synth.Render(again);
        Assert.Contains(again, s => s != 0);
    }

    [Fact]
    public void Service_StepsOneBytePerTick_At140HzParity()
    {
        var synth = new PcSpeakerSynthesizer();
        synth.Play(1, MakeSound(10, 20, 30, 40), priority: 10);

        Assert.True(synth.Service()); // byte 10
        Assert.Equal(600, synth.CurrentDivisor);

        Assert.True(synth.Service()); // byte 20
        Assert.Equal(1200, synth.CurrentDivisor);

        Assert.True(synth.Service()); // byte 30
        Assert.Equal(1800, synth.CurrentDivisor);

        Assert.False(synth.Service()); // byte 40 consumed -> data exhausted
        Assert.False(synth.IsPlaying);
    }

    [Fact]
    public void Service_RepeatedSameByte_KeepsDivisor()
    {
        var synth = new PcSpeakerSynthesizer();
        synth.Play(1, MakeSound(50, 50, 50), priority: 10);

        synth.Service();
        Assert.Equal(3000, synth.CurrentDivisor);

        // pcLastSample parity: unchanged byte does not reprogram the PIT
        synth.Service();
        Assert.Equal(3000, synth.CurrentDivisor);
        Assert.True(synth.IsPlaying);
    }

    [Fact]
    public void Priority_LowerRejected_EqualAndHigherPreempt()
    {
        var synth = new PcSpeakerSynthesizer();
        var sound = MakeSound(10, 20);

        Assert.True(synth.Play(1, sound, priority: 50));
        Assert.Equal(1, synth.CurrentSoundId);

        // Lower priority is rejected
        Assert.False(synth.Play(2, sound, priority: 5));
        Assert.Equal(1, synth.CurrentSoundId);

        // Equal priority preempts
        Assert.True(synth.Play(2, sound, priority: 50));
        Assert.Equal(2, synth.CurrentSoundId);

        // Higher priority preempts
        Assert.True(synth.Play(3, sound, priority: 99));
        Assert.Equal(3, synth.CurrentSoundId);
    }

    [Fact]
    public void Completion_ResetsToIdle()
    {
        var synth = new PcSpeakerSynthesizer();
        synth.Play(7, MakeSound(10, 20, 30), priority: 10);
        Assert.True(synth.IsPlaying);
        Assert.Equal(10, synth.CurrentPriority);

        Assert.True(synth.Service());
        Assert.True(synth.Service());
        Assert.False(synth.Service()); // last byte consumed -> idle

        Assert.False(synth.IsPlaying);
        Assert.Equal(-1, synth.CurrentSoundId);
        Assert.Equal(0, synth.CurrentPriority);
        Assert.Equal(0, synth.CurrentDivisor);

        // After completion the output is silence
        var after = new short[100];
        synth.Render(after);
        Assert.DoesNotContain(after, s => s != 0);
    }

    [Fact]
    public void Stop_ResetsToIdle()
    {
        var synth = new PcSpeakerSynthesizer();
        synth.Play(7, MakeSound(10, 20), priority: 10);
        Assert.True(synth.IsPlaying);

        synth.Stop();

        Assert.False(synth.IsPlaying);
        Assert.Equal(-1, synth.CurrentSoundId);
        Assert.Equal(0, synth.CurrentDivisor);
    }

    [Fact]
    public void VolumeScaling_ScalesAmplitude()
    {
        short[] RenderAt(float volume)
        {
            var synth = new PcSpeakerSynthesizer { Volume = volume };
            synth.Play(1, MakeSound(100, 100), priority: 10);
            synth.Service();
            var buffer = new short[100];
            synth.Render(buffer);
            return buffer;
        }

        var full = RenderAt(1.0f);
        var half = RenderAt(0.5f);

        int fullPeak = full.Max(Math.Abs);
        int halfPeak = half.Max(Math.Abs);
        Assert.True(fullPeak > 0);
        Assert.Equal(fullPeak / 2, halfPeak);
    }

    [Fact]
    public void Render_IsDeterministic()
    {
        short[] Run()
        {
            var synth = new PcSpeakerSynthesizer();
            synth.Play(1, MakeSound(100, 0, 200, 100), priority: 10);
            synth.Service();
            var buffer = new short[500];
            synth.Render(buffer);
            return buffer;
        }

        Assert.Equal(Run(), Run());
    }

    [Fact]
    public void InvalidSampleRate_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new PcSpeakerSynthesizer(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PcSpeakerSynthesizer(-1));
    }

    [Fact]
    public void Render_WhenIdle_FillsSilence()
    {
        var synth = new PcSpeakerSynthesizer();
        var buffer = new short[50];
        Array.Fill(buffer, (short)999);
        synth.Render(buffer);
        Assert.DoesNotContain(buffer, s => s != 0);
    }
}
