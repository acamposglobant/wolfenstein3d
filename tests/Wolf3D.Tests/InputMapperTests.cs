using Wolf3D.Platform;

namespace Wolf3D.Tests;

/// <summary>
/// Verifies the virtual scan-code state table, key bindings, and
/// ControlFrame aggregation (ID_IN.C parity).
/// </summary>
public class InputMapperTests
{
    [Fact]
    public void PressRelease_TracksKeyState()
    {
        var input = new InputMapper();
        Assert.False(input.IsActionDown("Fire"));

        input.PressKey(ScanCode.Control);
        Assert.True(input.IsActionDown("Fire"));

        input.ReleaseKey(ScanCode.Control);
        Assert.False(input.IsActionDown("Fire"));
    }

    [Fact]
    public void PressKey_UpdatesLastScan()
    {
        var input = new InputMapper();
        input.PressKey(ScanCode.Escape);
        Assert.Equal(ScanCode.Escape, input.LastScan);

        input.PressKey(ScanCode.Space);
        Assert.Equal(ScanCode.Space, input.LastScan);
    }

    [Fact]
    public void ClearKeysDown_ResetsAllState()
    {
        var input = new InputMapper();
        input.PressKey(ScanCode.UpArrow);
        input.PressKey(ScanCode.Space);
        input.AccumulateMouse(5, 5);

        input.ClearKeysDown();

        Assert.False(input.IsActionDown("Up"));
        Assert.False(input.IsActionDown("Use"));
        Assert.Equal(ScanCode.None, input.LastScan);
    }

    [Fact]
    public void OpposingKeys_CancelToZeroXAxis()
    {
        var input = new InputMapper();
        input.PressKey(ScanCode.LeftArrow);
        input.PressKey(ScanCode.RightArrow);

        var frame = input.ReadControlFrame();
        Assert.Equal(0, frame.XAxis);
        Assert.Equal(Direction.NoDir, frame.Direction);
    }

    [Fact]
    public void EightWayDirection_ResolvedFromAxes()
    {
        var input = new InputMapper();

        input.PressKey(ScanCode.UpArrow);
        Assert.Equal(Direction.North, input.ReadControlFrame().Direction);

        input.PressKey(ScanCode.RightArrow);
        Assert.Equal(Direction.NorthEast, input.ReadControlFrame().Direction);

        input.ReleaseKey(ScanCode.UpArrow);
        Assert.Equal(Direction.East, input.ReadControlFrame().Direction);

        input.PressKey(ScanCode.DownArrow);
        Assert.Equal(Direction.SouthEast, input.ReadControlFrame().Direction);

        input.ReleaseKey(ScanCode.RightArrow);
        input.ReleaseKey(ScanCode.DownArrow);
        Assert.Equal(Direction.NoDir, input.ReadControlFrame().Direction);
    }

    [Fact]
    public void MouseDelta_AccumulatesAndResetsPerPoll()
    {
        var input = new InputMapper();
        input.AccumulateMouse(5, 0);
        input.AccumulateMouse(3, -2);

        var frame = input.ReadControlFrame();
        Assert.Equal(8, frame.MouseTurnDelta);

        // Reset after poll
        Assert.Equal((0, 0), input.MouseDelta);
        Assert.Equal(0, input.ReadControlFrame().MouseTurnDelta);
    }

    [Fact]
    public void CustomRebinding_ReplacesDefaults()
    {
        var input = new InputMapper();
        input.Bind("Fire", ScanCode.Space);

        input.PressKey(ScanCode.Control);
        Assert.False(input.IsActionDown("Fire"));

        input.PressKey(ScanCode.Space);
        Assert.True(input.IsActionDown("Fire"));

        var frame = input.ReadControlFrame();
        Assert.True(frame.Button0Fire);
    }

    [Fact]
    public void MouseButtons_MapToFireAndStrafe()
    {
        var input = new InputMapper();
        input.SetMouseButton(0, true);

        var frame = input.ReadControlFrame();
        Assert.True(frame.Button0Fire);
        Assert.False(frame.Button1Strafe);

        input.SetMouseButton(0, false);
        input.SetMouseButton(1, true);
        Assert.True(input.ReadControlFrame().Button1Strafe);
    }

    [Fact]
    public void GamepadAxes_AreAdditiveAndClamped()
    {
        var input = new InputMapper();
        input.PressKey(ScanCode.RightArrow); // keyboard +1

        var frame = input.ReadControlFrame(gamepadX: 1);
        Assert.Equal(1, frame.XAxis); // clamped, not 2

        var neutral = new InputMapper().ReadControlFrame(gamepadY: -1);
        Assert.Equal(-1, neutral.YAxis);
        Assert.Equal(Direction.South, neutral.Direction);
    }

    [Fact]
    public void RunAndUse_Buttons()
    {
        var input = new InputMapper();
        input.PressKey(ScanCode.LShift);
        input.PressKey(ScanCode.Space);

        var frame = input.ReadControlFrame();
        Assert.True(frame.Button3Run);
        Assert.True(frame.Button2Use);
    }

    [Fact]
    public void EdgeTracking_WasActionPressed_OnlyOnKeyDown()
    {
        var input = new InputMapper();
        input.PressKey(ScanCode.Space);
        Assert.True(input.WasActionPressed("Use"));

        // Edge state resets after ReadControlFrame
        input.ReadControlFrame();
        Assert.False(input.WasActionPressed("Use"));

        // Holding the key does not re-trigger the edge
        input.PressKey(ScanCode.Space);
        Assert.True(input.WasActionPressed("Use"));
    }

    [Fact]
    public void Paused_Flag()
    {
        var input = new InputMapper();
        Assert.False(input.Paused);
        input.Paused = true;
        Assert.True(input.Paused);
    }

    [Fact]
    public void DefaultBindings_IncludeWolf3dAndWasd()
    {
        var input = new InputMapper();
        Assert.Contains(ScanCode.UpArrow, input.GetBinding("Up"));
        Assert.Contains(ScanCode.Control, input.GetBinding("Fire"));
        Assert.Contains((ScanCode)0x11, input.GetBinding("W"));
        Assert.Contains(ScanCode.LShift, input.GetBinding("Run"));
    }

    [Fact]
    public void WeaponSwitch_Bindings()
    {
        var input = new InputMapper();
        input.PressKey((ScanCode)0x02); // '1'
        Assert.True(input.WasActionPressed("Weapon1"));

        input.ReadControlFrame();
        input.ReleaseKey((ScanCode)0x02);
        Assert.False(input.IsActionDown("Weapon1"));
    }
}
