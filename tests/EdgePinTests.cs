using System;
using NOTargetArrowFix;
using Xunit;

public class EdgePinTests
{
    // 1920x1080, 60° vertical FOV: m11 = 1/tan(30°), m00 = m11 / aspect.
    private const double W = 1920, H = 1080;
    private static readonly double M11 = 1 / Math.Tan(Math.PI / 6);
    private static readonly double SX = M11 / (W / H) * W / 2, SY = M11 * H / 2;

    // Camera-space direction for a target at a relative bearing (degrees, +right)
    // and elevation (degrees, +up) from where the camera looks.
    private static (double x, double y, double z) Dir(double bearing, double elevation = 0)
    {
        double b = bearing * Math.PI / 180, e = elevation * Math.PI / 180;
        return (Math.Sin(b) * Math.Cos(e), Math.Sin(e), Math.Cos(b) * Math.Cos(e));
    }

    private static PinResult Pin((double x, double y, double z) d, ref int side) =>
        EdgePin.Pin(d.x, d.y, d.z, SX, SY, W, H, asternDeg: 10, hysteresisDeg: 3, ref side);

    private static PinResult Pin((double x, double y, double z) d)
    {
        int side = EdgePin.NoSide;
        return Pin(d, ref side);
    }

    // What HUDFunctions.PinToScreenEdge (game 0.34.6) does: direction from the
    // screen projection, which Unity mirrors for points behind the camera.
    private static double GameEdgeX((double x, double y, double z) d)
    {
        double dx = SX * d.x / d.z;
        return dx > 0 ? W : 0; // the side it pins to
    }

    [Fact]
    public void ReportedCase_FlyingNorthWest_TargetSouth_ArrowIsOnTheLeft()
    {
        // Heading 315°, target bearing 180°: 135° to the left, behind.
        var d = Dir(180 - 315);
        Assert.Equal(W, GameEdgeX(d));           // the game puts it on the right ...
        var r = Pin(d);
        Assert.True(r.Pinned);
        Assert.Equal(0f, r.X, 1);                // ... the fix on the left edge
        Assert.Equal(Math.PI, Math.Abs(r.AngleRad), 3);
    }

    [Fact]
    public void BehindRight_PointsRight()
    {
        var r = Pin(Dir(120));
        Assert.True(r.Pinned);
        Assert.Equal((float)W, r.X, 1);
    }

    [Fact]
    public void BehindAndBelowLeft_PointsDownLeft()
    {
        var r = Pin(Dir(-150, -30));
        Assert.True(r.Pinned);
        Assert.True(r.AngleRad < -Math.PI / 2 && r.AngleRad > -Math.PI, $"angle {r.AngleRad}");
    }

    [Fact]
    public void OnScreenTarget_IsNotPinnedAndMatchesProjection()
    {
        var d = Dir(10, 5);
        var r = Pin(d);
        Assert.False(r.Pinned);
        Assert.Equal(W / 2 + SX * d.x / d.z, r.X, 2);
        Assert.Equal(H / 2 + SY * d.y / d.z, r.Y, 2);
    }

    [Fact]
    public void AheadButOffScreen_PinsToThatEdge_LikeTheGame()
    {
        var r = Pin(Dir(70));
        Assert.True(r.Pinned);
        Assert.Equal((float)W, r.X, 1);
        Assert.InRange(r.Y, 0, (float)H);
    }

    [Fact]
    public void CrossingNinetyDegrees_DoesNotJump()
    {
        var before = Pin(Dir(89.5, 20));
        var after = Pin(Dir(90.5, 20));
        Assert.True(Math.Abs(before.AngleRad - after.AngleRad) < 0.05, $"{before.AngleRad} vs {after.AngleRad}");
    }

    [Fact]
    public void DeadAstern_UsesTheSideOfTheShorterTurn()
    {
        var left = Pin(Dir(-176));
        Assert.Equal(0f, left.X, 1);
        Assert.Equal(H / 2, left.Y, 1);
        var right = Pin(Dir(176));
        Assert.Equal((float)W, right.X, 1);
    }

    [Fact]
    public void DeadAstern_KeepsItsSideWhileTheTargetWobblesAroundTheCentre()
    {
        int side = EdgePin.NoSide;
        Pin(Dir(-170), ref side);                 // clearly left first
        Assert.Equal(-1, side);
        var wobble = Pin(Dir(179), ref side);     // 1° right of dead astern: within hysteresis
        Assert.Equal(-1, side);
        Assert.Equal(0f, wobble.X, 1);
        Pin(Dir(170), ref side);                  // clearly right now
        Assert.Equal(1, side);
    }

    [Fact]
    public void PinnedPositionAlwaysOnTheScreenEdge()
    {
        for (int b = -180; b <= 180; b += 7)
        for (int e = -80; e <= 80; e += 20)
        {
            var r = Pin(Dir(b, e));
            if (!r.Pinned) continue;
            bool onEdge = Math.Abs(r.X) < 0.5 || Math.Abs(r.X - W) < 0.5 || Math.Abs(r.Y) < 0.5 || Math.Abs(r.Y - H) < 0.5;
            Assert.True(onEdge, $"bearing {b}, elevation {e}: ({r.X}, {r.Y})");
            Assert.InRange(r.X, -0.5, W + 0.5);
            Assert.InRange(r.Y, -0.5, H + 0.5);
        }
    }

    [Fact]
    public void ZeroVectorDoesNotBlowUp()
    {
        var r = Pin((0, 0, 0));
        Assert.False(r.Pinned);
        Assert.False(float.IsNaN(r.X) || float.IsNaN(r.Y));
    }
}
