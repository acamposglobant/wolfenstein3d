using Wolf3D.Platform;

namespace Wolf3D.Tests;

/// <summary>
/// Verifies palette fades (VL_FadeOut/VL_FadeIn parity) and gameplay
/// palette shifts (WL_PLAY.C damage/bonus flashes).
/// </summary>
public class PaletteEffectsTests
{
    private static byte[] MakeBasePalette()
    {
        var palette = new byte[768];
        for (int i = 0; i < 768; i++)
            palette[i] = (byte)(i % 64);
        return palette;
    }

    [Fact]
    public void FadeOut_Step0_EqualsBasePalette()
    {
        var basePalette = MakeBasePalette();
        var effects = new PaletteEffects(basePalette);

        effects.FadeOut(0, 10);

        Assert.Equal(basePalette, effects.ActivePalette);
        Assert.False(effects.ScreenFaded);
    }

    [Fact]
    public void FadeOut_FinalStep_AtTargetColor()
    {
        var effects = new PaletteEffects(MakeBasePalette());
        effects.FadeOut(10, 10, targetR: 20, targetG: 30, targetB: 40);

        for (int i = 0; i < 256; i++)
        {
            Assert.Equal(20, effects.ActivePalette[i * 3]);
            Assert.Equal(30, effects.ActivePalette[i * 3 + 1]);
            Assert.Equal(40, effects.ActivePalette[i * 3 + 2]);
        }
        Assert.True(effects.ScreenFaded);
    }

    [Fact]
    public void FadeOut_MidStep_InterpolatesLinearly()
    {
        var basePalette = new byte[768];
        basePalette[0] = 0;   // R of color 0
        basePalette[1] = 20;  // G of color 0

        var effects = new PaletteEffects(basePalette);
        effects.FadeOut(4, 8, targetR: 64, targetG: 0);

        // R: 0 + (64-0)*4/8 = 32; G: 20 + (0-20)*4/8 = 10
        Assert.Equal(32, effects.ActivePalette[0]);
        Assert.Equal(10, effects.ActivePalette[1]);
    }

    [Fact]
    public void FadeIn_Step0_Black_FinalStep_RestoresBase()
    {
        var basePalette = MakeBasePalette();
        var effects = new PaletteEffects(basePalette);

        effects.FadeIn(0, 8);
        Assert.All(effects.ActivePalette, c => Assert.Equal(0, c));

        effects.FadeIn(8, 8);
        Assert.Equal(basePalette, effects.ActivePalette);
        Assert.False(effects.ScreenFaded);
    }

    [Fact]
    public void FadeCycle_OutThenIn_RestoresBaseExactly()
    {
        var basePalette = MakeBasePalette();
        var effects = new PaletteEffects(basePalette);

        for (int step = 0; step <= 8; step++)
            effects.FadeOut(step, 8);
        Assert.True(effects.ScreenFaded);

        for (int step = 0; step <= 8; step++)
            effects.FadeIn(step, 8);

        Assert.Equal(basePalette, effects.ActivePalette);
        Assert.False(effects.ScreenFaded);
    }

    [Fact]
    public void Fade_InvalidSteps_Throw()
    {
        var effects = new PaletteEffects(new byte[768]);
        Assert.Throws<ArgumentOutOfRangeException>(() => effects.FadeOut(-1, 8));
        Assert.Throws<ArgumentOutOfRangeException>(() => effects.FadeOut(9, 8));
        Assert.Throws<ArgumentOutOfRangeException>(() => effects.FadeOut(0, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => effects.FadeIn(-1, 8));
        Assert.Throws<ArgumentOutOfRangeException>(() => effects.FadeIn(9, 8));
        Assert.Throws<ArgumentOutOfRangeException>(() => effects.FadeIn(0, 0));
    }

    [Fact]
    public void BasePalette_NeverMutated_ByFadesOrShifts()
    {
        var basePalette = MakeBasePalette();
        var effects = new PaletteEffects(basePalette);

        effects.FadeOut(8, 8);
        effects.TriggerDamageFlash(100);
        effects.UpdateShifts(1);
        effects.TriggerBonusFlash();
        effects.UpdateShifts(1);

        Assert.Equal(basePalette, effects.BasePalette.ToArray());
    }

    [Fact]
    public void DamageFlash_ClampsAtNumRedShifts()
    {
        var effects = new PaletteEffects(MakeBasePalette());
        effects.TriggerDamageFlash(1000); // far beyond 6 levels
        effects.UpdateShifts(0);
        Assert.Equal(PaletteEffects.NumRedShifts, effects.RedShift);
        Assert.Equal(0, effects.WhiteShift);
    }

    [Fact]
    public void DamageFlash_DecaysPerTic()
    {
        var effects = new PaletteEffects(MakeBasePalette());
        effects.TriggerDamageFlash(60); // level 7 -> clamped to 6
        effects.UpdateShifts(0);
        Assert.Equal(PaletteEffects.NumRedShifts, effects.RedShift);

        // Decay: damagecount -= tics each update; level is computed from
        // the pre-decay count (matching UpdatePaletteShifts)
        effects.UpdateShifts(30);
        Assert.Equal(30, effects.DamageCount); // 60 - 30
        Assert.Equal(6, effects.RedShift);     // 60/10+1 = 7 -> clamped to 6

        effects.UpdateShifts(30);
        Assert.Equal(0, effects.DamageCount);
        Assert.Equal(4, effects.RedShift); // 30/10+1 computed before decay

        effects.UpdateShifts(1);
        Assert.Equal(0, effects.RedShift);
    }

    [Fact]
    public void BonusFlash_StartsAtMaxWhiteShift_DecaysToZero()
    {
        var effects = new PaletteEffects(MakeBasePalette());
        effects.TriggerBonusFlash();

        effects.UpdateShifts(0);
        Assert.Equal(PaletteEffects.NumWhiteShifts, effects.WhiteShift);
        Assert.Equal(0, effects.RedShift);

        // 18 tics of flash: level is computed from the pre-decay count
        // (matching UpdatePaletteShifts), so one extra update clears it
        for (int i = 0; i < 3; i++)
            effects.UpdateShifts(6);
        Assert.Equal(0, effects.BonusCount);
        Assert.Equal(2, effects.WhiteShift); // 6/6+1 computed before decay

        effects.UpdateShifts(6);
        Assert.Equal(0, effects.WhiteShift);
    }

    [Fact]
    public void BonusFlash_WhiteShift_BlendsTowardGold()
    {
        var basePalette = new byte[768];
        basePalette[0] = 0;   // color 0 R
        basePalette[1] = 31;  // color 0 G
        var effects = new PaletteEffects(basePalette);

        effects.TriggerBonusFlash();
        effects.UpdateShifts(0);

        Assert.Equal(3, effects.WhiteShift);
        // White shift level 3: R = 0 + (64-0)*3/20 = 9; G = 31 + (62-31)*3/20 = 35
        Assert.Equal(0 + (64 - 0) * 3 / 20, effects.ActivePalette[0]);
        Assert.Equal(31 + (62 - 31) * 3 / 20, effects.ActivePalette[1]);
    }

    [Fact]
    public void RedShift_BlendsTowardRed()
    {
        var basePalette = new byte[768];
        basePalette[0] = 10; // color 0 R
        basePalette[1] = 40; // color 0 G
        var effects = new PaletteEffects(basePalette);

        effects.TriggerDamageFlash(10); // level 10/10+1 = 2
        effects.UpdateShifts(0);

        // R: 10 + (64-10)*2/8 = 23; G: 40 + (0-40)*2/8 = 30; B: 0
        Assert.Equal(2, effects.RedShift);
        Assert.Equal(10 + (64 - 10) * 2 / 8, effects.ActivePalette[0]);
        Assert.Equal(40 + (0 - 40) * 2 / 8, effects.ActivePalette[1]);
        Assert.Equal(0, effects.ActivePalette[2]);
    }

    [Fact]
    public void ClearPaletteShifts_ResetsCountersAndShifts()
    {
        var effects = new PaletteEffects(MakeBasePalette());
        effects.TriggerDamageFlash(50);
        effects.TriggerBonusFlash();
        effects.ClearPaletteShifts();
        effects.UpdateShifts(0);

        Assert.Equal(0, effects.DamageCount);
        Assert.Equal(0, effects.BonusCount);
        Assert.Equal(0, effects.RedShift);
        Assert.Equal(0, effects.WhiteShift);
        Assert.Equal(MakeBasePalette(), effects.ActivePalette);
    }

    [Fact]
    public void Constructor_ShortPalette_Throws()
    {
        Assert.Throws<ArgumentException>(() => new PaletteEffects(new byte[767]));
    }
}
