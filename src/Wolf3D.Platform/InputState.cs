namespace Wolf3D.Platform;

/// <summary>
/// 8-way movement direction (dirtype, WL_DEF.H:565).
/// </summary>
public enum Direction
{
    East = 0,
    NorthEast = 1,
    North = 2,
    NorthWest = 3,
    West = 4,
    SouthWest = 5,
    South = 6,
    SouthEast = 7,
    NoDir = 8
}

/// <summary>
/// Aggregated per-frame control state (ControlInfo, ID_IN.H:135) ready for
/// Wolf3D.Simulation: axes, buttons, 8-way direction, and raw mouse turn.
/// </summary>
public readonly record struct ControlFrame(
    int XAxis,
    int YAxis,
    bool Button0Fire,
    bool Button1Strafe,
    bool Button2Use,
    bool Button3Run,
    Direction Direction,
    int MouseTurnDelta);

/// <summary>
/// Virtual scan-code state table and key bindings (ID_IN.C: Keyboard[],
/// LastScan, IN_ReadControl). Keyboard + mouse delta + optional gamepad
/// axes aggregate into a deterministic <see cref="ControlFrame"/>.
/// </summary>
public sealed class InputMapper
{
    /// <summary>Virtual scan-code table size (0x80 sc_ codes).</summary>
    public const int ScanTableSize = 128;

    private readonly bool[] _keysDown = new bool[128];
    private readonly bool[] _keysPressedThisFrame = new bool[128];

    /// <summary>Most recently pressed scan code (LastScan, ID_IN.C).</summary>
    public ScanCode LastScan { get; private set; }

    /// <summary>True when the pause key was pressed (Paused flag).</summary>
    public bool Paused { get; set; }

    /// <summary>Accumulated mouse movement since the last poll.</summary>
    public (int DeltaX, int DeltaY) MouseDelta { get; private set; }

    /// <summary>Mouse buttons currently held (index 0 = left).</summary>
    public bool[] MouseButtonsDown { get; } = new bool[8];

    /// <summary>Configurable action bindings.</summary>
    public Dictionary<string, ScanCode[]> Bindings { get; } = new();

    /// <summary>Creates a mapper with default Wolf3D + WASD bindings.</summary>
    public InputMapper()
    {
        // Default Wolf3D bindings (WL_SETUP.C key defaults) + modern WASD
        Bind("Up", ScanCode.UpArrow);
        Bind("Down", ScanCode.DownArrow);
        Bind("Left", ScanCode.LeftArrow);
        Bind("Right", ScanCode.RightArrow);
        Bind("Fire", ScanCode.Control);
        Bind("Strafe", ScanCode.Alt);
        Bind("Use", ScanCode.Space);
        Bind("Run", ScanCode.LShift, ScanCode.RShift);
        Bind("Weapon1", (ScanCode)0x02);
        Bind("Weapon2", (ScanCode)0x03);
        Bind("Weapon3", (ScanCode)0x04);
        Bind("Weapon4", (ScanCode)0x05);
        // Modern additions
        Bind("W", (ScanCode)0x11);
        Bind("S", (ScanCode)0x1F);
        Bind("A", (ScanCode)0x1E);
        Bind("D", (ScanCode)0x20);
    }

    /// <summary>Binds an action to one or more scan codes (replaces prior).</summary>
    public void Bind(string action, params ScanCode[] codes) => Bindings[action] = codes;

    /// <summary>Returns the scan codes bound to an action (empty if unbound).</summary>
    public ScanCode[] GetBinding(string action) =>
        Bindings.TryGetValue(action, out var codes) ? codes : Array.Empty<ScanCode>();

    /// <summary>True while any key bound to the action is held.</summary>
    public bool IsActionDown(string action) =>
        GetBinding(action).Any(code => _keysDown[(int)code]);

    /// <summary>True when any bound key went down this frame (edge).</summary>
    public bool WasActionPressed(string action) =>
        GetBinding(action).Any(code => _keysPressedThisFrame[(int)code]);

    /// <summary>Sets a mouse button state (buttondown/buttonup parity).</summary>
    public void SetMouseButton(int button, bool down) => MouseButtonsDown[button] = down;

    /// <summary>True while mouse button <paramref name="button"/> is held.</summary>
    public bool IsMouseButtonPressed(int button) => MouseButtonsDown[button];

    /// <summary>Marks a key as pressed (keydown event).</summary>
    public void PressKey(ScanCode code)
    {
        _keysDown[(int)code] = true;
        _keysPressedThisFrame[(int)code] = true;
        LastScan = code;
    }

    /// <summary>Marks a key as released.</summary>
    public void ReleaseKey(ScanCode code) => _keysDown[(int)code] = false;

    /// <summary>Clears all key state (IN_ClearKeysDown, ID_IN.C).</summary>
    public void ClearKeysDown()
    {
        Array.Clear(_keysDown);
        Array.Clear(_keysPressedThisFrame);
        LastScan = ScanCode.None;
    }

    /// <summary>Accumulates mouse movement (call from the platform poll).</summary>
    public void AccumulateMouse(int deltaX, int deltaY) =>
        MouseDelta = (MouseDelta.DeltaX + deltaX, MouseDelta.DeltaY + deltaY);

    /// <summary>
    /// Aggregates keyboard + mouse + optional gamepad axes into a
    /// <see cref="ControlFrame"/> and resets per-frame edge state.
    /// </summary>
    public ControlFrame ReadControlFrame(int gamepadX = 0, int gamepadY = 0)
    {
        int xAxis = 0, yAxis = 0;

        if (IsDown("Left")) xAxis -= 1;
        if (IsDown("Right")) xAxis += 1;
        if (IsDown("Up")) yAxis += 1;
        if (IsDown("Down")) yAxis -= 1;

        // WASD contributes to the axes as well
        if (IsDown("A")) xAxis -= 1;
        if (IsDown("D")) xAxis += 1;
        if (IsDown("W")) yAxis += 1;
        if (IsDown("S")) yAxis -= 1;

        // Gamepad axes (analog) are additive and clamped
        xAxis = Math.Clamp(xAxis + gamepadX, -1, 1);
        yAxis = Math.Clamp(yAxis + gamepadY, -1, 1);

        var frame = new ControlFrame(
            XAxis: xAxis,
            YAxis: yAxis,
            Button0Fire: IsDown("Fire") || IsMouseButtonPressed(0),
            Button1Strafe: IsDown("Strafe") || IsMouseButtonPressed(1),
            Button2Use: IsDown("Use"),
            Button3Run: IsDown("Run"),
            Direction: ResolveDirection(xAxis, yAxis),
            MouseTurnDelta: MouseDelta.DeltaX);

        // Reset per-frame state
        Array.Clear(_keysPressedThisFrame);
        MouseDelta = (0, 0);

        return frame;
    }

    private bool IsDown(string action) => GetBinding(action).Any(code => _keysDown[(int)code]);

    private static Direction ResolveDirection(int x, int y)
    {
        if (x == 0 && y == 0) return Direction.NoDir;
        if (x == 1 && y == 0) return Direction.East;
        if (x == 1 && y == 1) return Direction.NorthEast;
        if (x == 0 && y == 1) return Direction.North;
        if (x == -1 && y == 1) return Direction.NorthWest;
        if (x == -1 && y == 0) return Direction.West;
        if (x == -1 && y == -1) return Direction.SouthWest;
        if (x == 0 && y == -1) return Direction.South;
        return Direction.SouthEast; // x == 1 && y == -1
    }
}
