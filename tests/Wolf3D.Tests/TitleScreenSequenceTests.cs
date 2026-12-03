using Wolf3D.App;
using Wolf3D.Assets;
using Wolf3D.Platform;

namespace Wolf3D.Tests;

/// <summary>
/// Fake IAudioSystem recording music commands for assertions.
/// </summary>
public sealed class FakeAudioSystem : IAudioSystem
{
    public List<int> PlayedMusic { get; } = new();
    public bool MusicStopped { get; private set; }

    public void PlaySound(int soundId, int priority) { }
    public void PlayMusic(int musicId) => PlayedMusic.Add(musicId);
    public void StopMusic() => MusicStopped = true;
    public void SetVolume(float sfx, float music) { }
}

/// <summary>
/// Verifies the headless title screen sequence (PG13 + DemoLoop title page
/// parity): blitting, fades, music trigger, input skip, and tic progression.
/// </summary>
public class TitleScreenSequenceTests
{
    private static VgaPicture MakePicture(int width, int height, byte color) =>
        new(width, height, Enumerable.Repeat(color, width * height).ToArray());

    private static (VideoBuffer Video, PaletteEffects Palette, FakeAudioSystem Audio, TitleScreenSequence Sequence) Create(
        byte[]? basePalette = null)
    {
        var paletteData = basePalette ?? MakePalette();
        var palette = new PaletteEffects(paletteData);
        var video = new VideoBuffer();
        var audio = new FakeAudioSystem();
        var sequence = new TitleScreenSequence(video, palette, audio);
        return (Video: video, Palette: palette, Audio: audio, Sequence: sequence);
    }

    private static byte[] MakePalette()
    {
        // 256 entries x 3 bytes (RGB), distinct ramp
        var palette = new byte[256 * 3];
        for (int i = 0; i < 256; i++)
        {
            palette[i * 3] = (byte)i;
            palette[i * 3 + 1] = (byte)(i / 2);
            palette[i * 3 + 2] = (byte)(255 - i);
        }
        return palette;
    }

    [Fact]
    public void Pg13_BlitsPictureAtLegacyPosition()
    {
        var (video, palette, audio, sequence) = Create();
        var pg13 = MakePicture(32, 24, 0x11);
        sequence.SetPictures(pg13, null);
        sequence.Draw();

        // VWB_DrawPic(216,110,PG13PIC) parity
        Assert.Equal(0x11, video.GetPixel(216, 110));
        Assert.Equal(0x11, video.GetPixel(216 + 31, 110 + 23));
        // Outside the picture: background bar 0x82
        Assert.Equal(0x82, video.GetPixel(0, 0));
        Assert.Equal(0x82, video.GetPixel(215, 110));
    }

    [Fact]
    public void Pg13_FadesInAndOutAcrossTics()
    {
        var (_, palette, _, sequence) = Create();
        sequence.Draw();

        // Before any update: screen faded (VW_FadeOut precedes PG13)
        Assert.True(palette.ScreenFaded);

        // Fade-in progresses over FadeSteps tics
        for (int i = 0; i < TitleScreenSequence.FadeSteps; i++)
            sequence.Update();
        Assert.False(palette.ScreenFaded);

        // Hold completes, fade-out returns to black
        for (int i = 0; i < TitleScreenSequence.Pg13HoldTics + TitleScreenSequence.FadeSteps; i++)
            sequence.Update();

        Assert.True(palette.ScreenFaded);
        Assert.Equal(TitleScreenPhase.Title, sequence.Phase);
    }

    [Fact]
    public void TransitionToTitle_BlitsTitlePic_AndStartsNaziNor()
    {
        var (video, palette, audio, sequence) = Create();
        var title = MakePicture(320, 200, 0x33);
        sequence.SetPictures(null, title);

        // Run through the PG13 phase
        RunPhase(sequence, TitleScreenSequence.Pg13HoldTics);

        Assert.Equal(TitleScreenPhase.Title, sequence.Phase);
        Assert.True(sequence.TitleMusicStarted);
        Assert.Contains((int)MusicTrack.NaziNor, audio.PlayedMusic);

        // Title pic blitted full-screen
        sequence.Draw();
        Assert.Equal(0x33, video.GetPixel(0, 0));
        Assert.Equal(0x33, video.GetPixel(319, 199));
    }

    [Fact]
    public void TitlePhase_FadesInAndCompletes()
    {
        var (_, palette, audio, sequence) = Create();
        RunPhase(sequence, TitleScreenSequence.Pg13HoldTics);

        Assert.Equal(TitleScreenPhase.Title, sequence.Phase);
        RunPhase(sequence, TitleScreenSequence.TitleHoldTics);

        Assert.Equal(TitleScreenPhase.Complete, sequence.Phase);
        Assert.True(audio.MusicStopped);
    }

    [Fact]
    public void Skip_DuringPg13_AdvancesToTitle()
    {
        var (_, _, audio, sequence) = Create();
        sequence.Update(); // enter PG13

        sequence.Skip();

        Assert.Equal(TitleScreenPhase.Title, sequence.Phase);
        Assert.True(sequence.TitleMusicStarted);
        Assert.Contains((int)MusicTrack.NaziNor, audio.PlayedMusic);
    }

    [Fact]
    public void Skip_DuringTitle_CompletesAndStopsMusic()
    {
        var (_, _, audio, sequence) = Create();
        sequence.Update();
        sequence.Skip(); // -> Title

        sequence.Skip(); // -> Complete

        Assert.Equal(TitleScreenPhase.Complete, sequence.Phase);
        Assert.True(audio.MusicStopped);
    }

    [Fact]
    public void Skip_AfterComplete_IsNoOp()
    {
        var (_, _, _, sequence) = Create();
        sequence.Update();
        sequence.Skip();
        sequence.Skip();

        Assert.Equal(TitleScreenPhase.Complete, sequence.Phase);
        sequence.Skip(); // no-op
        Assert.Equal(TitleScreenPhase.Complete, sequence.Phase);
    }

    [Fact]
    public void Update_AfterComplete_IsNoOp()
    {
        var (_, _, _, sequence) = Create();
        sequence.Update();
        sequence.Skip();
        sequence.Skip();

        int tics = sequence.TicsInPhase;
        sequence.Update();
        Assert.Equal(TitleScreenPhase.Complete, sequence.Phase);
        Assert.Equal(0, sequence.TicsInPhase); // no progression after complete
    }

    [Fact]
    public void Update_IsDeterministic()
    {
        (VideoBuffer, PaletteEffects, FakeAudioSystem, TitleScreenSequence) Run()
        {
            var (video, palette, audio, sequence) = Create();
            var pg13 = MakePicture(32, 24, 0x44);
            sequence.SetPictures(pg13, null);
            sequence.Draw();
            for (int i = 0; i < 100; i++)
                sequence.Update();
            return (video, palette, audio, sequence);
        }

        var a = Run();
        var b = Run();
        Assert.Equal(a.Item1.Pixels, b.Item1.Pixels);
        Assert.Equal(a.Item2.ActivePalette, b.Item2.ActivePalette);
    }

    [Fact]
    public void HeadlessFallback_NoPictures_RendersBars()
    {
        var (video, _, _, sequence) = Create();
        sequence.Draw(); // PG13 with no picture: solid 0x82 bar
        Assert.Equal(0x82, video.GetPixel(0, 0));
        Assert.Equal(0x82, video.GetPixel(319, 199));
    }

    /// <summary>Runs exactly one phase's worth of tics.</summary>
    private static void RunPhase(TitleScreenSequence sequence, int holdTics)
    {
        int total = TitleScreenSequence.FadeSteps + holdTics + TitleScreenSequence.FadeSteps;
        for (int i = 0; i < total; i++)
            sequence.Update();
    }
}

/// <summary>
/// Optional CI-safe integration test: renders the real PG13PIC and TITLEPIC
/// from local .WL6 assets when present; skips silently otherwise.
/// </summary>
public class TitleScreenAssetIntegrationTests
{
    public static bool AssetsPresent =>
        File.Exists("VGADICT.WL6") && File.Exists("VGAHEAD.WL6") && File.Exists("VGAGRAPH.WL6");

    [Fact]
    public void RealAssets_Pg13AndTitle_RenderIntoVideoBuffer()
    {
        if (!AssetsPresent)
            return; // CI-safe: local .WL6 assets not present

        var vgaHead = File.ReadAllBytes("VGAHEAD.WL6");
        var vgaDict = File.ReadAllBytes("VGADICT.WL6");
        var vgaGraph = File.ReadAllBytes("VGAGRAPH.WL6");
        var archive = VgagraphArchive.Load(vgaHead, vgaDict, vgaGraph);

        var pg13 = archive.GetPicture(GraphicChunk.Pg13Pic);
        var title = archive.GetPicture(GraphicChunk.TitlePic);

        var paletteData = new byte[768];
        var gamePalette = archive.GetGamePalette().Components;
        // Expand 6-bit VGA components to 8-bit for PaletteEffects
        for (int i = 0; i < gamePalette.Length; i++)
            paletteData[i] = (byte)Math.Min((gamePalette[i] << 2) | (gamePalette[i] >> 4), 255);

        var video = new VideoBuffer();
        var palette = new PaletteEffects(paletteData);
        var audio = new FakeAudioSystem();
        var sequence = new TitleScreenSequence(video, palette, audio);
        sequence.SetPictures(pg13, title);

        // PG13 blit: picture pixels land at the legacy position
        sequence.Draw();
        Assert.Equal(pg13.GetPixel(0, 0), video.GetPixel(216, 110));

        // Full sequence runs to completion deterministically
        for (int i = 0; i < (TitleScreenSequence.FadeSteps + TitleScreenSequence.Pg13HoldTics + TitleScreenSequence.FadeSteps)
                      + (TitleScreenSequence.FadeSteps + TitleScreenSequence.TitleHoldTics + TitleScreenSequence.FadeSteps); i++)
            sequence.Update();

        Assert.Equal(TitleScreenPhase.Complete, sequence.Phase);
        Assert.True(audio.MusicStopped);
    }
}
