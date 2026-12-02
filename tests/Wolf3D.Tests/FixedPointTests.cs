using Wolf3D.Core;

namespace Wolf3D.Tests;

public class FixedPointTests
{
    [Fact]
    public void FixedByFrac_MatchesOriginalFixedPointSemantics()
    {
        // 1.5 * 2.0 in 16.16 fixed-point = 3.0
        int a = (3 << 16) / 2;   // 1.5
        int b = 2 << 16;         // 2.0
        Assert.Equal(3 << 16, FixedPoint.FixedByFrac(a, b));
    }

    [Fact]
    public void FixedByFrac_HandlesNegativeOperands()
    {
        int a = -2 << 16;
        int b = (3 << 16) / 2;
        Assert.Equal(-(3 << 16), FixedPoint.FixedByFrac(a, b));
    }

    [Fact]
    public void Sign_MatchesOriginalMacro()
    {
        Assert.Equal(1, FixedPoint.Sign(42));
        Assert.Equal(-1, FixedPoint.Sign(-7));
        Assert.Equal(-1, FixedPoint.Sign(0)); // original macro: (x)>0?1:-1
    }

    [Fact]
    public void Abs_MatchesOriginalMacro()
    {
        Assert.Equal(7, FixedPoint.Abs(-7));
        Assert.Equal(7, FixedPoint.Abs(7));
    }
}
