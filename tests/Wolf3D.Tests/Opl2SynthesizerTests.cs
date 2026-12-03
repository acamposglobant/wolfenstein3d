using Wolf3D.Assets;
using Wolf3D.Platform;

namespace Wolf3D.Tests;

/// <summary>
/// Verifies the deterministic OPL2 synthesizer and AdLib driver
/// (SDL_ALSoundService / SDL_ALService parity).
/// </summary>
public class Opl2SynthesizerTests
{
    [Fact]
    public void RegisterWrites_AreCounted()
    {
        var synth = new Opl2Synthesizer();
        synth.WriteRegister(0xA0, 0x98);
        synth.WriteRegister(0xB0, 0x20);
        Assert.Equal(2, synth.RegisterWriteCount);
    }

    [Fact]
    public void KeyOn_ProducesNonZeroPcm()
    {
        var synth = new Opl2Synthesizer();
        // Channel 0: key-on with block 4, f-number 0x198 (A4-ish)
        synth.WriteRegister(0xA0, 0x98);
        synth.WriteRegister(0xB0, 0x24); // key-on | block 4 | freq high bits

        var buffer = new short[1000];
        synth.Render(buffer, buffer.Length);

        Assert.Contains(buffer, s => s != 0);
    }

    [Fact]
    public void KeyOff_DecaysToSilence()
    {
        var synth = new Opl2Synthesizer();
        synth.WriteRegister(0xA0, 0x98);
        synth.WriteRegister(0xB0, 0x24); // key-on
        var buffer = new short[1000];
        synth.Render(buffer, buffer.Length);
        Assert.Contains(buffer, s => s != 0);

        synth.WriteRegister(0xB0, 0x04); // key-off, same block
        var after = new short[20000];
        synth.Render(after, after.Length);
        // Release tail decays; after the release window the output is silence
        Assert.DoesNotContain(after.Skip(1000), s => s != 0);
    }

    [Fact]
    public void Render_IsDeterministic()
    {
        byte[] RunSequence()
        {
            var synth = new Opl2Synthesizer();
            synth.WriteRegister(0x20, 0x01);   // multiplier
            synth.WriteRegister(0xC0, 0x00);   // FM connection
            synth.WriteRegister(0xA0, 0x98);
            synth.WriteRegister(0xB0, 0x24);   // key-on
            var buffer = new short[500];
            synth.Render(buffer, buffer.Length);
            return buffer.Select(b => (byte)(b & 0xFF)).ToArray();
        }

        Assert.Equal(RunSequence(), RunSequence());
    }

    [Fact]
    public void AllNineChannels_KeyOn_ProduceOutput()
    {
        var synth = new Opl2Synthesizer();
        for (int c = 0; c < Opl2Synthesizer.ChannelCount; c++)
        {
            synth.WriteRegister((byte)(Opl2Synthesizer.AlFreqL + c), 0x98);
            synth.WriteRegister((byte)(Opl2Synthesizer.AlFreqH + c), 0x24);
        }
        var buffer = new short[500];
        synth.Render(buffer, buffer.Length);
        Assert.Contains(buffer, s => s != 0);
    }

    [Fact]
    public void InvalidSampleRate_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Opl2Synthesizer(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new Opl2Synthesizer(-1));
    }

    [Fact]
    public void SustainReleaseRegister_UpdatesEnvelopeRates()
    {
        var synth = new Opl2Synthesizer();
        // $80 (channel 0 modulator sustain/release): sustain level 8/15,
        // release rate 3
        synth.WriteRegister(0x80, 0x83);
        synth.WriteRegister(0xA0, 0x98);
        synth.WriteRegister(0xB0, 0x24); // key-on

        var buffer = new short[500];
        synth.Render(buffer, buffer.Length);
        Assert.Contains(buffer, s => s != 0);
    }

    [Fact]
    public void WaveformSelect_ChangesOutput()
    {
        byte[] RenderWithWaveform(byte waveform)
        {
            var synth = new Opl2Synthesizer();
            synth.WriteRegister(0xE0, waveform); // channel 0 modulator waveform
            synth.WriteRegister(0xA0, 0x98);
            synth.WriteRegister(0xB0, 0x34); // key-on, block 5 (~230 Hz)
            var buffer = new short[500];
            synth.Render(buffer, buffer.Length);
            return buffer.Select(b => (byte)(b & 0xFF)).ToArray();
        }

        // Waveform 0 (sine) and waveform 2 (abs sine) must differ
        Assert.NotEqual(RenderWithWaveform(0), RenderWithWaveform(2));
    }

    [Fact]
    public void FeedbackConnection_RegisterUpdatesChannel()
    {
        var synth = new Opl2Synthesizer();
        synth.WriteRegister(0xC0, 0x0F); // additive + max feedback
        synth.WriteRegister(0xA0, 0x98);
        synth.WriteRegister(0xB0, 0x24);

        var buffer = new short[500];
        synth.Render(buffer, buffer.Length);
        Assert.Contains(buffer, s => s != 0);
    }
}

/// <summary>
/// Verifies AdLib SFX (140 Hz) and IMF music (700 Hz) driver behavior.
/// </summary>
public class AdLibAudioDriverTests
{
    private static AdLibSound MakeSound(byte block, params byte[] data)
    {
        var instrument = new byte[16];
        instrument[0] = 0x01;  // mChar
        instrument[10] = 0x00; // nConn
        return new AdLibSound(data.Length, 50, instrument, block, data);
    }

    [Fact]
    public void PlaySfx_LoadsInstrumentAndStarts()
    {
        var synth = new Opl2Synthesizer();
        var driver = new AdLibAudioDriver(synth);
        var sound = MakeSound(block: 2, data: new byte[] { 0x10, 0x20, 0x30 });

        driver.PlaySfx(5, sound, priority: 10);

        Assert.True(driver.IsSfxPlaying);
        Assert.Equal(5, driver.CurrentSfxId);
    }

    [Fact]
    public void ServiceSfx_StepsA0Registers_At140HzParity()
    {
        var synth = new Opl2Synthesizer();
        var driver = new AdLibAudioDriver(synth);
        var sound = MakeSound(block: 2, data: new byte[] { 0x11, 0x22, 0x33 });
        driver.PlaySfx(0, sound, priority: 10);

        Assert.True(driver.ServiceSfx()); // steps byte 0x11
        Assert.True(driver.IsSfxPlaying);
        Assert.True(driver.ServiceSfx()); // steps 0x22
        Assert.False(driver.ServiceSfx()); // steps 0x33, last byte -> finished
        Assert.False(driver.IsSfxPlaying); // finished
        Assert.False(driver.ServiceSfx());
    }

    [Fact]
    public void SfxPriority_LowerPriorityIgnored_HigherPreempts()
    {
        var synth = new Opl2Synthesizer();
        var driver = new AdLibAudioDriver(synth);
        var sound = MakeSound(block: 1, data: new byte[] { 0x10, 0x20 });

        driver.PlaySfx(1, sound, priority: 50);
        Assert.True(driver.IsSfxPlaying);

        // Lower priority is ignored
        driver.PlaySfx(2, sound, priority: 5);
        Assert.Equal(1, driver.CurrentSfxId);

        // Equal/higher priority preempts
        driver.PlaySfx(2, sound, priority: 50);
        Assert.Equal(2, driver.CurrentSfxId);
    }

    [Fact]
    public void MusicService_StepsPacketsAt700Hz()
    {
        var synth = new Opl2Synthesizer();
        var driver = new AdLibAudioDriver(synth);
        var track = new ImfTrack(new[]
        {
            new ImfCommand(0x20, 0x01, 0),  // delay 0: next packet same tick
            new ImfCommand(0x40, 0x22, 3),  // wait 3 tics
            new ImfCommand(0x40, 0x44, 2),
        }, hasLengthHeader: true);

        driver.PlayMusic(track, loop: false);

        driver.MusicService(); // tick 1: writes cmd 0 (delay 0), cmd 1 (delay 3)
        Assert.Equal(2, synth.RegisterWriteCount);

        driver.MusicService(); // tick 2
        driver.MusicService(); // tick 3: writes cmd 2, track ends (no loop)
        Assert.False(driver.IsMusicPlaying);
    }

    [Fact]
    public void MusicLooping_RestartsFromBeginning()
    {
        var synth = new Opl2Synthesizer();
        var driver = new AdLibAudioDriver(synth);
        var track = new ImfTrack(new[]
        {
            new ImfCommand(0x20, 0x01, 1),
            new ImfCommand(0x40, 0x02, 1),
        }, hasLengthHeader: false);

        driver.PlayMusic(track, loop: true);

        long writesBefore = synth.RegisterWriteCount;
        for (int i = 0; i < 20; i++)
            driver.MusicService();

        Assert.True(driver.IsMusicPlaying);
        Assert.True(synth.RegisterWriteCount > writesBefore);
    }

    [Fact]
    public void MusicVolume_Clamped()
    {
        var synth = new Opl2Synthesizer();
        var driver = new AdLibAudioDriver(synth);
        driver.MusicVolume = 2.0f;
        Assert.Equal(1.0f, driver.MusicVolume);
        driver.MusicVolume = -1.0f;
        Assert.Equal(0.0f, driver.MusicVolume);
    }

    [Fact]
    public void StopMusic_StopsPlayback()
    {
        var synth = new Opl2Synthesizer();
        var driver = new AdLibAudioDriver(synth);
        driver.PlayMusic(new ImfTrack(new[] { new ImfCommand(0x20, 0x01, 1) }, false));
        Assert.True(driver.IsMusicPlaying);

        driver.StopMusic();
        Assert.False(driver.IsMusicPlaying);
    }

    [Fact]
    public void PlaySfx_WritesInstrumentToCorrectRegisters()
    {
        var synth = new Opl2Synthesizer();
        var driver = new AdLibAudioDriver(synth);
        var instrument = new byte[16];
        instrument[0] = 0x11;  // mChar  -> $20
        instrument[1] = 0x22;  // cChar  -> $23
        instrument[2] = 0x33;  // mScale -> $40
        instrument[4] = 0x55;  // mAttack -> $60
        instrument[6] = 0x77;  // mSus   -> $80 (alSus = 0x80, ID_SD.EQU)
        instrument[8] = 0x99;  // mWave  -> $E0
        instrument[10] = 0x01; // nConn  -> $C0
        var sound = new AdLibSound(1, 10, instrument, block: 2, new byte[] { 0x10 });

        driver.PlaySfx(0, sound, priority: 10);

        // The instrument load must have written the sustain byte to $80,
        // not collided with the attack register $60.
        Assert.Equal(0x77, synth.LastRegisterValue(0x80));
        Assert.Equal(0x55, synth.LastRegisterValue(0x60));
        Assert.Equal(0x11, synth.LastRegisterValue(0x20));
        Assert.Equal(0x22, synth.LastRegisterValue(0x23));
        Assert.Equal(0x33, synth.LastRegisterValue(0x40));
        Assert.Equal(0x99, synth.LastRegisterValue(0xE0));
        Assert.Equal(0x01, synth.LastRegisterValue(0xC0));
    }

    [Fact]
    public void Render_AppliesMusicVolumeScaling()
    {
        var synth = new Opl2Synthesizer();
        var driver = new AdLibAudioDriver(synth) { MusicVolume = 0.5f };
        synth.WriteRegister(0xA0, 0x98);
        synth.WriteRegister(0xB0, 0x24); // key-on

        var scaled = new short[500];
        driver.Render(scaled, scaled.Length);

        var reference = new Opl2Synthesizer();
        reference.WriteRegister(0xA0, 0x98);
        reference.WriteRegister(0xB0, 0x24);
        var unscaled = new short[500];
        reference.Render(unscaled, unscaled.Length);

        for (int i = 0; i < scaled.Length; i++)
            Assert.Equal((short)(unscaled[i] * 0.5f), scaled[i]);
    }
}
