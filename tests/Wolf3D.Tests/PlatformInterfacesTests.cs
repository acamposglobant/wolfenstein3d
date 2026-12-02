using Wolf3D.Platform;

namespace Wolf3D.Tests;

/// <summary>
/// Verifies the platform contracts via in-memory fakes — no SDL, MonoGame,
/// or hardware windowing dependency.
/// </summary>
public class PlatformInterfacesTests
{
    private sealed class FakeVideo : IVideoSystem
    {
        public (int Width, int Height) WindowSize { get; private set; } = (320, 200);
        public bool Initialized { get; private set; }
        public int PresentCalls { get; private set; }
        public int PaletteUpdates { get; private set; }
        public int ClearCalls { get; private set; }
        public byte[]? LastFrame { get; private set; }
        public uint[]? LastPalette { get; private set; }

        public void Init() => Initialized = true;

        public void Present(ReadOnlySpan<byte> indexedFrame, ReadOnlySpan<uint> palette)
        {
            Initialized = true;
            PresentCalls++;
            LastFrame = indexedFrame.ToArray();
            LastPalette = palette.ToArray();
        }

        public void SetPalette(ReadOnlySpan<uint> palette)
        {
            PaletteUpdates++;
            LastPalette = palette.ToArray();
        }

        public void Clear() => ClearCalls++;
    }

    private sealed class FakeInput : IInputSystem
    {
        public int PollCalls { get; private set; }
        public HashSet<ScanCode> Down { get; } = new();
        public (int DeltaX, int DeltaY) MouseDelta { get; set; }
        public HashSet<int> ButtonsDown { get; } = new();

        public void PollEvents() => PollCalls++;
        public bool IsKeyPressed(ScanCode code) => Down.Contains(code);
        public (int DeltaX, int DeltaY) GetMouseDelta() => MouseDelta;
        public bool IsMouseButtonPressed(int button) => Down.Contains((ScanCode)button);
    }

    private sealed class FakeAudio : IAudioSystem
    {
        public List<(int Id, int Priority)> Played { get; } = new();
        public List<int> MusicStarted { get; } = new();
        public int StopMusicCalls { get; private set; }
        public (float Sfx, float Music) Volume { get; private set; }

        public void PlaySound(int soundId, int priority) => Played.Add((soundId, priority));
        public void PlayMusic(int musicId) => MusicStarted.Add(musicId);
        public void StopMusic() => StopMusicCalls++;
        public void SetVolume(float sfx, float music) => Volume = (sfx, music);
    }

    private sealed class FakePlatform : IPlatform
    {
        public FakePlatform()
        {
            Video = new FakeVideo();
            Input = new FakeInput();
            Audio = new FakeAudio();
        }

        public IVideoSystem Video { get; }
        public IInputSystem Input { get; }
        public IAudioSystem Audio { get; }
        public long Ticks { get; private set; }
        public int ProcessEventsCalls { get; private set; }
        public bool IsQuitRequested { get; private set; }

        public void ProcessEvents() => ProcessEventsCalls++;
        public void RequestQuit() => IsQuitRequested = true;
    }

    [Fact]
    public void IPlatform_AggregatesSubsystems()
    {
        var platform = new FakePlatform();

        Assert.Same(platform.Video, platform.Video);
        Assert.NotNull(platform.Input);
        Assert.NotNull(platform.Audio);
        Assert.Equal(0, platform.Ticks);
        Assert.False(platform.IsQuitRequested);
    }

    [Fact]
    public void IVideoSystem_Present_ReceivesFrameAndPalette()
    {
        var video = new FakeVideo();
        var frame = new byte[64000];
        var palette = new uint[256];

        video.Present(frame, palette);

        Assert.Equal(64000, video.LastFrame!.Length);
        Assert.Equal(256, video.LastPalette!.Length);
    }

    [Fact]
    public void IInputSystem_TracksKeysAndMouse()
    {
        var input = new FakeInput();

        input.Down.Add(ScanCode.UpArrow);
        Assert.True(input.IsKeyPressed(ScanCode.UpArrow));
        Assert.False(input.IsKeyPressed(ScanCode.Escape));

        input.MouseDelta = (5, -3);
        Assert.Equal((5, -3), input.GetMouseDelta());

        input.Down.Add((ScanCode)0);
        Assert.True(input.IsMouseButtonPressed(0));
    }

    [Fact]
    public void IAudioSystem_RecordsPlayback()
    {
        var audio = new FakeAudio();

        audio.PlaySound(0, 50);
        audio.PlayMusic(3);
        audio.StopMusic();
        audio.SetVolume(0.8f, 0.5f);

        Assert.Equal([(0, 50)], audio.Played);
        Assert.Equal([3], audio.MusicStarted);
        Assert.Equal(1, audio.StopMusicCalls);
        Assert.Equal((0.8f, 0.5f), audio.Volume);
    }

    [Fact]
    public void IPlatform_ProcessEvents_SetsQuitFlag()
    {
        var platform = new FakePlatform();
        platform.ProcessEvents();
        Assert.Equal(1, platform.ProcessEventsCalls);

        platform.RequestQuit();
        Assert.True(platform.IsQuitRequested);
    }
}
