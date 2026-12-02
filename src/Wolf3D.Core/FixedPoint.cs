using System.Runtime.CompilerServices;

namespace Wolf3D.Core;

/// <summary>
/// 16.16 fixed-point math primitives ported from the original Wolfenstein 3D
/// engine (WL_MAIN.C / ID_ASM.ASM <c>FixedByFrac</c> and WL_DEF.H constants).
/// </summary>
public static class FixedPoint
{
    public const int FractionalBits = 16;
    public const int One = 1 << FractionalBits; // TILEGLOBAL / GLOBAL1

    /// <summary>
    /// Port of <c>FixedByFrac</c> (WL_MAIN.C): multiplies two 16.16 fixed-point
    /// values using a 64-bit intermediate, matching the original x86 asm's
    /// unchecked 32-bit wrap-around semantics.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int FixedByFrac(int a, int b) => (int)(((long)a * b) >> FractionalBits);

    /// <summary>Port of the <c>SIGN</c> macro (WL_DEF.H).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int Sign(int x) => x > 0 ? 1 : -1;

    /// <summary>Port of the <c>ABS</c> macro (WL_DEF.H).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int Abs(int x) => x > 0 ? x : -x;
}
