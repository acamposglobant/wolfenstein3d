using System;

namespace Wolf3D.Platform;

/// <summary>
/// Video presentation surface (ID_VL.C — VL_* video primitives).
/// The platform backend receives indexed 320×200 frames plus the active
/// 256-color palette and is responsible for windowing/presentation.
/// </summary>
public interface IVideoSystem
{
    /// <summary>Current window/surface size in pixels.</summary>
    (int Width, int Height) WindowSize { get; }

    /// <summary>Initializes the video backend.</summary>
    void Init();

    /// <summary>
    /// Presents an indexed 320×200 frame mapped through the given 256-entry
    /// RGBA palette.
    /// </summary>
    void Present(ReadOnlySpan<byte> indexedFrame, ReadOnlySpan<uint> palette);

    /// <summary>Updates the active 256-color RGBA palette.</summary>
    void SetPalette(ReadOnlySpan<uint> palette);

    /// <summary>Clears the presentation surface.</summary>
    void Clear();
}

/// <summary>
/// Keyboard/mouse input (ID_IN.C — IN_* input primitives).
/// </summary>
public interface IInputSystem
{
    /// <summary>Polls the OS event queue; call once per frame.</summary>
    void PollEvents();

    /// <summary>Returns true while <paramref name="code"/> is held down.</summary>
    bool IsKeyPressed(ScanCode code);

    /// <summary>Returns the accumulated mouse movement since the last poll.</summary>
    (int DeltaX, int DeltaY) GetMouseDelta();

    /// <summary>Returns true while mouse button <paramref name="button"/> is held.</summary>
    bool IsMouseButtonPressed(int button);
}

/// <summary>
/// Sound and music playback (ID_SD.C — SD_* sound primitives).
/// </summary>
public interface IAudioSystem
{
    /// <summary>Starts PC/AdLib/digitized sound <paramref name="soundId"/> if its priority allows.</summary>
    void PlaySound(int soundId, int priority);

    /// <summary>Starts IMF music track <paramref name="musicId"/>.</summary>
    void PlayMusic(int musicId);

    /// <summary>Stops the current music track.</summary>
    void StopMusic();

    /// <summary>Sets SFX and music volume (0.0 – 1.0).</summary>
    void SetVolume(float sfx, float music);
}

/// <summary>
/// Aggregates the platform backends and the millisecond clock that replaces
/// the DOS 18.2 Hz timer tick (TimeCount in ID_SD.C).
/// </summary>
public interface IPlatform
{
    IVideoSystem Video { get; }

    IInputSystem Input { get; }

    IAudioSystem Audio { get; }

    /// <summary>Milliseconds since platform start (replaces DOS timer ticks).</summary>
    long Ticks { get; }

    /// <summary>Pumps the OS event queue (input + quit handling).</summary>
    void ProcessEvents();

    /// <summary>True when the user requested application exit.</summary>
    bool IsQuitRequested { get; }
}
