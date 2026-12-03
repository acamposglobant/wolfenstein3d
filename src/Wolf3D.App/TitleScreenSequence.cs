using Wolf3D.Assets;
using Wolf3D.Platform;

namespace Wolf3D.App;

/// <summary>
/// Intro/title screen progression states (PG13 + DemoLoop title page parity,
/// WL_INTER.C:310 / WL_MAIN.C:1411).
/// </summary>
public enum TitleScreenPhase
{
    /// <summary>PG-13 notice screen (WL_INTER.C PG13()).</summary>
    Pg13,

    /// <summary>Main title screen with theme music (DemoLoop title page).</summary>
    Title,

    /// <summary>Sequence finished (menu would take over).</summary>
    Complete
}

/// <summary>
/// Headless-testable intro/title screen sequence (PG13 + DemoLoop title page
/// parity): blits PG13PIC at (216,110) over a black bar with FadeIn / timed
/// hold (TickBase*7 = 490 tics) / FadeOut, then transitions to TITLEPIC with
/// FadeIn, starts the title theme (MusicTrack.NaziNor) on
/// <see cref="IAudioSystem"/>, holds TickBase*15 = 1050 tics, and fades out.
/// Any key or mouse press skips the current screen's hold cleanly.
/// Deterministic <see cref="Update"/> progression at 70 Hz (TickBase).
/// </summary>
public sealed class TitleScreenSequence
{
    /// <summary>Game tics per second (TickBase, WL_DEF.H).</summary>
    public const int TickBase = 70;

    /// <summary>PG-13 hold duration in tics (TickBase*7, WL_INTER.C:322).</summary>
    public const int Pg13HoldTics = 70 * 7;

    /// <summary>Title hold duration in tics (TickBase*15, WL_MAIN.C:1522).</summary>
    public const int TitleHoldTics = 70 * 15;

    /// <summary>Fade duration in tics (VL_FadeIn/VL_FadeOut 30-step parity).</summary>
    public const int FadeSteps = 30;

    private const int Pg13X = 216;
    private const int Pg13Y = 110;
    private const byte Pg13Background = 0x82;

    private readonly VideoBuffer _video;
    private readonly PaletteEffects _palette;
    private readonly IAudioSystem _audio;

    private VgaPicture? _pg13Pic;
    private VgaPicture? _titlePic;

    private int _ticsInPhase;
    private bool _musicStarted;

    /// <summary>Creates a sequence rendering into <paramref name="video"/>.</summary>
    public TitleScreenSequence(VideoBuffer video, PaletteEffects palette, IAudioSystem audio)
    {
        _video = video ?? throw new ArgumentNullException(nameof(video));
        _palette = palette ?? throw new ArgumentNullException(nameof(palette));
        _audio = audio ?? throw new ArgumentNullException(nameof(audio));

        // VW_FadeOut() precedes PG13 (WL_INTER.C:312): start fully faded
        _palette.FadeOut(FadeSteps, FadeSteps);
    }

    /// <summary>Current phase of the sequence.</summary>
    public TitleScreenPhase Phase { get; private set; } = TitleScreenPhase.Pg13;

    /// <summary>True once the title theme music has been started.</summary>
    public bool TitleMusicStarted => _musicStarted;

    /// <summary>Tics elapsed in the current phase (deterministic clock).</summary>
    public int TicsInPhase => _ticsInPhase;

    /// <summary>
    /// Supplies the pictures to present. When omitted, screens render as
    /// solid bars (headless fallback with no assets).
    /// </summary>
    public void SetPictures(VgaPicture? pg13, VgaPicture? title)
    {
        _pg13Pic = pg13;
        _titlePic = title;
    }

    /// <summary>
    /// Advances the sequence by one 70 Hz tic: fade interpolation, hold
    /// timing, and phase transitions (PG13 → Title → Complete).
    /// </summary>
    public void Update()
    {
        if (Phase == TitleScreenPhase.Complete)
            return;

        _ticsInPhase++;

        // Fade in for FadeSteps tics, hold, then fade out for FadeSteps tics
        int holdTics = Phase == TitleScreenPhase.Pg13 ? Pg13HoldTics : TitleHoldTics;
        int totalPhaseTics = FadeSteps + holdTics + FadeSteps;

        int step = _ticsInPhase <= FadeSteps
            ? _ticsInPhase
            : _ticsInPhase > FadeSteps + holdTics ? _ticsInPhase - (FadeSteps + holdTics) : 0;

        if (_ticsInPhase <= FadeSteps)
        {
            _palette.FadeIn(step, FadeSteps);
        }
        else if (_ticsInPhase > FadeSteps + holdTics)
        {
            _palette.FadeOut(step, FadeSteps);
            if (_ticsInPhase >= totalPhaseTics)
                AdvancePhase();
        }
    }

    /// <summary>
    /// IN_UserInput parity: any key or mouse press skips the current
    /// screen's hold and advances the sequence cleanly.
    /// </summary>
    public void Skip()
    {
        if (Phase == TitleScreenPhase.Complete)
            return;
        AdvancePhase();
    }

    private void AdvancePhase()
    {
        if (Phase == TitleScreenPhase.Pg13)
        {
            Phase = TitleScreenPhase.Title;
            if (!_musicStarted)
            {
                // StartCPMusic parity: title theme starts with the title page
                _audio.PlayMusic((int)MusicTrack.NaziNor);
                _musicStarted = true;
            }
        }
        else
        {
            Phase = TitleScreenPhase.Complete;
            _audio.StopMusic();
        }
        _ticsInPhase = 0;
    }

    /// <summary>
    /// Redraws the current screen into the video buffer (VWB_DrawPic /
    /// VWB_Bar parity): PG13PIC at (216,110) over a 0x82 bar, or TITLEPIC
    /// full-screen.
    /// </summary>
    public void Draw()
    {
        if (Phase == TitleScreenPhase.Pg13)
        {
            _video.Bar(0, 0, VideoBuffer.Width, VideoBuffer.Height, Pg13Background);
            if (_pg13Pic is not null)
                Blit(_pg13Pic, Pg13X, Pg13Y);
        }
        else if (Phase == TitleScreenPhase.Title && _titlePic is not null)
        {
            Blit(_titlePic, 0, 0);
        }
    }

    private void Blit(VgaPicture picture, int x, int y)
    {
        for (int row = 0; row < picture.Height; row++)
        {
            int targetY = y + row;
            if (targetY < 0 || targetY >= VideoBuffer.Height)
                continue;
            int sourceBase = row * picture.Width;
            int targetBase = targetY * VideoBuffer.Width;
            for (int column = 0; column < picture.Width; column++)
            {
                int targetX = x + column;
                if (targetX < 0 || targetX >= VideoBuffer.Width)
                    continue;
                _video.Pixels[targetBase + targetX] = picture.Pixels[sourceBase + column];
            }
        }
    }
}
