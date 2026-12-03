using Wolf3D.Platform;

namespace Wolf3D.Tests;

/// <summary>
/// Verifies the deterministic digitized SFX mixer (SD_PlayDigitized parity):
/// silence mapping, 7000 Hz resampling, priority arbitration, completion,
/// volume scaling, and clipping safety.
/// </summary>
public class DigitizedSfxMixerTests
{
    [Fact]
    public void SilenceByte_MapsToZero()
    {
        var mixer = new DigitizedSfxMixer();
        mixer.Play(1, new byte[] { 128, 128, 128, 128 }, priority: 10);

        var buffer = new short[100];
        mixer.Render(buffer);

        Assert.DoesNotContain(buffer, s => s != 0);
    }

    [Fact]
    public void CenterOffset_ConvertsUnsignedToSigned()
    {
        var mixer = new DigitizedSfxMixer();
        // 129 = +1 above center -> small positive sample; 127 = -1 below
        mixer.Play(1, new byte[] { 129, 129, 129, 129 }, priority: 10);
        var positive = new short[10];
        mixer.Render(positive);
        Assert.All(positive, s => Assert.True(s > 0));

        mixer.Play(2, new byte[] { 127, 127, 127, 127 }, priority: 10);
        var negative = new short[10];
        mixer.Render(negative);
        Assert.All(negative, s => Assert.True(s < 0));
    }

    [Fact]
    public void Resample_7000To44100_ProducesExpectedDuration()
    {
        var mixer = new DigitizedSfxMixer(outputSampleRate: 44100);
        const int sourceSamples = 7000; // exactly 1 second at 7000 Hz
        mixer.Play(1, Enumerable.Repeat((byte)200, sourceSamples).ToArray(), priority: 10);

        // Count exact output samples until the mixer goes idle
        int rendered = 0;
        var one = new short[1];
        while (mixer.IsPlaying)
        {
            mixer.Render(one);
            rendered++;
        }

        // 1 second of source at 7000 Hz -> ~44100 output samples (±1)
        Assert.InRange(rendered, 44100 - 2, 44100 + 2);
    }

    [Fact]
    public void Resample_IsDeterministic()
    {
        short[] Run()
        {
            var mixer = new DigitizedSfxMixer();
            mixer.Play(1, new byte[] { 128, 200, 128, 56, 128, 200, 128 }, priority: 5);
            var buffer = new short[200];
            mixer.Render(buffer);
            return buffer.ToArray();
        }

        Assert.Equal(Run(), Run());
    }

    [Fact]
    public void Priority_LowerRejected_EqualAndHigherPreempt()
    {
        var mixer = new DigitizedSfxMixer();
        var pcm = new byte[] { 128, 200, 128, 56 };

        Assert.True(mixer.Play(1, pcm, priority: 50));
        Assert.Equal(1, mixer.CurrentSoundId);

        // Lower priority is rejected
        Assert.False(mixer.Play(2, pcm, priority: 5));
        Assert.Equal(1, mixer.CurrentSoundId);

        // Equal priority preempts
        Assert.True(mixer.Play(2, pcm, priority: 50));
        Assert.Equal(2, mixer.CurrentSoundId);

        // Higher priority preempts
        Assert.True(mixer.Play(3, pcm, priority: 99));
        Assert.Equal(3, mixer.CurrentSoundId);
    }

    [Fact]
    public void Completion_ResetsToIdle()
    {
        var mixer = new DigitizedSfxMixer();
        mixer.Play(7, new byte[] { 128, 200, 128, 56, 128 }, priority: 10);
        Assert.True(mixer.IsPlaying);

        // Render far more output than the source can fill
        var buffer = new short[10000];
        mixer.Render(buffer);

        Assert.False(mixer.IsPlaying);
        Assert.Equal(-1, mixer.CurrentSoundId);
        Assert.Equal(0, mixer.CurrentPriority);

        // After completion the mixer renders silence
        var after = new short[100];
        mixer.Render(after);
        Assert.DoesNotContain(after, s => s != 0);
    }

    [Fact]
    public void Stop_ResetsToIdle()
    {
        var mixer = new DigitizedSfxMixer();
        mixer.Play(7, new byte[] { 128, 200, 128, 56 }, priority: 10);
        Assert.True(mixer.IsPlaying);

        mixer.Stop();

        Assert.False(mixer.IsPlaying);
        Assert.Equal(-1, mixer.CurrentSoundId);
        Assert.Equal(0, mixer.CurrentPriority);
    }

    [Fact]
    public void VolumeScaling_HalvesAmplitude()
    {
        short[] RenderAt(float volume)
        {
            var mixer = new DigitizedSfxMixer { Volume = volume };
            mixer.Play(1, new byte[] { 128, 255, 128, 255, 128 }, priority: 10);
            var buffer = new short[100];
            mixer.Render(buffer);
            return buffer;
        }

        var full = RenderAt(1.0f);
        var half = RenderAt(0.5f);

        int fullPeak = full.Max(Math.Abs);
        int halfPeak = half.Max(Math.Abs);
        Assert.True(fullPeak > 0);
        Assert.InRange(halfPeak, fullPeak / 2 - 1, fullPeak / 2 + 1); // rounding tolerance
    }

    [Fact]
    public void Clipping_SaturatesWithoutWraparound()
    {
        var mixer = new DigitizedSfxMixer();
        // Full-scale square wave: 255 (+127) and 0 (-128)
        var pcm = Enumerable.Repeat((byte)255, 50).Concat(Enumerable.Repeat((byte)0, 50)).ToArray();
        mixer.Play(1, pcm, priority: 10);

        var buffer = new short[100];
        // Pre-fill with a loud signal so mixing must clamp, not wrap
        Array.Fill(buffer, (short)(short.MaxValue - 100));
        mixer.MixInto(buffer);

        Assert.All(buffer, s => Assert.True(s <= short.MaxValue));
        Assert.Contains(buffer, s => s == short.MaxValue);
    }

    [Fact]
    public void InvalidOutputSampleRate_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new DigitizedSfxMixer(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new DigitizedSfxMixer(-1));
    }

    [Fact]
    public void Render_WhenIdle_FillsSilence()
    {
        var mixer = new DigitizedSfxMixer();
        var buffer = new short[50];
        Array.Fill(buffer, (short)1234);
        mixer.Render(buffer);
        Assert.DoesNotContain(buffer, s => s != 0);
    }
}
