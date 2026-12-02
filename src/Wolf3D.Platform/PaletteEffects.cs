namespace Wolf3D.Platform;

/// <summary>
/// Palette fade and gameplay flash effects, computed per frame from an
/// immutable base palette. Ports VL_FadeOut/VL_FadeIn (ID_VL.C:450/500)
/// and the damage/bonus palette shifts from WL_PLAY.C:1054-1215
/// (InitRedShifts, StartDamageFlash, StartBonusFlash, UpdatePaletteShifts).
/// The base palette is never mutated — every effect produces a fresh
/// ActivePalette each frame.
/// </summary>
public sealed class PaletteEffects
{
    /// <summary>Number of red (damage) shift levels (WL_PLAY.C:1054).</summary>
    public const int NumRedShifts = 6;

    /// <summary>Red shift interpolation steps (WL_PLAY.C:1055).</summary>
    public const int RedSteps = 8;

    /// <summary>Number of white/gold (bonus) shift levels (WL_PLAY.C:1057).</summary>
    public const int NumWhiteShifts = 3;

    /// <summary>White shift interpolation steps (WL_PLAY.C:1058).</summary>
    public const int WhiteSteps = 20;

    /// <summary>Tics each white shift level lasts (WL_PLAY.C:1059).</summary>
    public const int WhiteTics = 6;

    /// <summary>Damage count divisor for red level (WL_PLAY.C:1189).</summary>
    public const int DamageDivisor = 10;

    private readonly byte[] _basePalette = new byte[768];

    /// <summary>Immutable base palette (768 6-bit components). Never mutated by effects.</summary>
    public ReadOnlySpan<byte> BasePalette => _basePalette;

    /// <summary>Current computed palette (768 6-bit components) after fades/shifts.</summary>
    public byte[] ActivePalette { get; private set; }

    /// <summary>Current red (damage) shift level, 0..NumRedShifts.</summary>
    public int RedShift { get; private set; }

    /// <summary>Current white/gold (bonus) shift level, 0..NumWhiteShifts.</summary>
    public int WhiteShift { get; private set; }

    /// <summary>True while the screen is fully faded out (screenfaded parity).</summary>
    public bool ScreenFaded { get; private set; }

    /// <summary>Accumulated damage (damagecount, WL_PLAY.C:1061).</summary>
    public int DamageCount { get; private set; }

    /// <summary>Remaining bonus flash tics (bonuscount, WL_PLAY.C:1060).</summary>
    public int BonusCount { get; private set; }

    /// <summary>Creates effects over a 768-byte 6-bit base palette.</summary>
    public PaletteEffects(ReadOnlySpan<byte> basePalette)
    {
        if (basePalette.Length < 768)
            throw new ArgumentException("Expected 768 6-bit components (256 colors).", nameof(basePalette));
        _basePalette = basePalette.ToArray();
        ActivePalette = (byte[])_basePalette.Clone();
    }

    /// <summary>
    /// One interpolation frame of VL_FadeOut (ID_VL.C:450): linear step from
    /// the base palette toward the target color. Step 0 = base palette,
    /// step == totalSteps = fully at target.
    /// </summary>
    public void FadeOut(int step, int totalSteps, byte targetR = 0, byte targetG = 0, byte targetB = 0)
    {
        ValidateSteps(step, totalSteps);
        for (int i = 0; i < 256; i++)
        {
            ActivePalette[i * 3] = Lerp(_basePalette[i * 3], targetR, step, totalSteps);
            ActivePalette[i * 3 + 1] = Lerp(_basePalette[i * 3 + 1], targetG, step, totalSteps);
            ActivePalette[i * 3 + 2] = Lerp(_basePalette[i * 3 + 2], targetB, step, totalSteps);
        }
        ScreenFaded = step >= totalSteps;
    }

    /// <summary>
    /// One interpolation frame of VL_FadeIn (ID_VL.C:500): linear step from
    /// black toward the base palette. Step 0 = fully faded (black),
    /// step == totalSteps = exact base palette restoration.
    /// </summary>
    public void FadeIn(int step, int totalSteps)
    {
        ValidateSteps(step, totalSteps);
        for (int i = 0; i < 256; i++)
        {
            ActivePalette[i * 3] = Lerp(0, _basePalette[i * 3], step, totalSteps);
            ActivePalette[i * 3 + 1] = Lerp(0, _basePalette[i * 3 + 1], step, totalSteps);
            ActivePalette[i * 3 + 2] = Lerp(0, _basePalette[i * 3 + 2], step, totalSteps);
        }
        ScreenFaded = false;
    }

    /// <summary>StartDamageFlash (WL_PLAY.C:1155) — accumulates damage.</summary>
    public void TriggerDamageFlash(int damage) => DamageCount += damage;

    /// <summary>StartBonusFlash (WL_PLAY.C:1143) — full white/gold flash.</summary>
    public void TriggerBonusFlash() => BonusCount = NumWhiteShifts * WhiteTics;

    /// <summary>ClearPaletteShifts (WL_PLAY.C:1131).</summary>
    public void ClearPaletteShifts() => BonusCount = DamageCount = 0;

    /// <summary>
    /// UpdatePaletteShifts (WL_PLAY.C:1168) — recomputes red/white shift
    /// levels and decays the flash counters by <paramref name="tics"/>.
    /// </summary>
    public void UpdateShifts(int tics)
    {
        if (tics < 0)
            throw new ArgumentOutOfRangeException(nameof(tics));

        if (BonusCount > 0)
        {
            WhiteShift = Math.Min(BonusCount / WhiteTics + 1, NumWhiteShifts);
            BonusCount = Math.Max(BonusCount - tics, 0);
        }
        else
        {
            WhiteShift = 0;
        }

        if (DamageCount > 0)
        {
            RedShift = Math.Min(DamageCount / DamageDivisor + 1, NumRedShifts);
            DamageCount = Math.Max(DamageCount - tics, 0);
        }
        else
        {
            RedShift = 0;
        }

        ApplyShifts();
    }

    private void ApplyShifts()
    {
        if (RedShift > 0)
        {
            // InitRedShifts red: R -> 64, G/B -> 0 (6-bit), delta * i / REDSTEPS
            for (int i = 0; i < 256; i++)
            {
                ActivePalette[i * 3] = ShiftComponent(_basePalette[i * 3], 64, RedShift, RedSteps);
                ActivePalette[i * 3 + 1] = ShiftComponent(_basePalette[i * 3 + 1], 0, RedShift, RedSteps);
                ActivePalette[i * 3 + 2] = ShiftComponent(_basePalette[i * 3 + 2], 0, RedShift, RedSteps);
            }
        }
        else if (WhiteShift > 0)
        {
            // InitRedShifts white: R->64, G->62, B->0 (6-bit), delta * i / WHITESTEPS
            for (int i = 0; i < 256; i++)
            {
                ActivePalette[i * 3] = ShiftComponent(_basePalette[i * 3], 64, WhiteShift, WhiteSteps);
                ActivePalette[i * 3 + 1] = ShiftComponent(_basePalette[i * 3 + 1], 62, WhiteShift, WhiteSteps);
                ActivePalette[i * 3 + 2] = ShiftComponent(_basePalette[i * 3 + 2], 0, WhiteShift, WhiteSteps);
            }
        }
        else
        {
            ActivePalette = (byte[])_basePalette.Clone();
        }
    }

    private static byte ShiftComponent(byte baseValue, int target, int level, int steps) =>
        (byte)(baseValue + (target - baseValue) * level / steps);

    private static byte Lerp(byte from, byte to, int step, int totalSteps) =>
        (byte)(from + (to - from) * step / totalSteps);

    private static void ValidateSteps(int step, int totalSteps)
    {
        if (totalSteps <= 0)
            throw new ArgumentOutOfRangeException(nameof(totalSteps));
        if (step < 0 || step > totalSteps)
            throw new ArgumentOutOfRangeException(nameof(step));
    }
}
