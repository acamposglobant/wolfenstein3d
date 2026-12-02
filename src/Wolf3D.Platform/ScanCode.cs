namespace Wolf3D.Platform;

/// <summary>
/// PC scan codes (ID_IN.H:20-60, byte ScanCode / sc_* defines).
/// </summary>
public enum ScanCode : byte
{
    None = 0x00,
    Escape = 0x01,
    BackSpace = 0x0E,
    Tab = 0x0F,
    Control = 0x1D,
    LShift = 0x2A,
    RShift = 0x36,
    Alt = 0x38,
    Space = 0x39,
    CapsLock = 0x3A,
    Enter = 0x1C,
    UpArrow = 0x48,
    DownArrow = 0x50,
    LeftArrow = 0x4B,
    RightArrow = 0x4D,
    Bad = 0xFF
}
