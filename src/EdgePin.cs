using System;

namespace NOTargetArrowFix
{
    // Where an off-screen marker sits on the screen edge and which way its arrow
    // points. Pure math, no Unity -- the test project compiles this file directly.
    //
    // Why the game's own version (HUDFunctions.PinToScreenEdge, 0.34.6) is wrong:
    // it derives the direction from Camera.WorldToScreenPoint. For a point behind
    // the camera Unity returns that point mirrored through the screen centre
    // (negative z, x and y flipped); the game drops z and uses x/y as if the
    // target were ahead. A target 135° to your left-rear therefore gets an arrow
    // on the RIGHT edge, and following it costs a 225° turn instead of 135°.
    //
    // Here the direction comes from the target's position in camera space:
    // ahead it is the perspective projection (identical to the game's), behind it
    // is the same projection without the division by depth -- so the arrow points
    // the way the camera has to turn, and moves continuously across the 90° line.
    public struct PinResult
    {
        public bool Pinned;     // off screen: shown as an edge arrow
        public float X, Y;      // screen pixels, origin bottom-left (like Unity)
        public float AngleRad;  // arrow direction, 0 = right, counter-clockwise
    }

    public static class EdgePin
    {
        // Side memory for the "dead astern" case: -1 left, +1 right, 0 none yet.
        public const int NoSide = 0;

        // local: target in camera space (x right, y up, z forward).
        // scaleX/scaleY: projection factors, pixels per unit of x/z and y/z
        //   (projectionMatrix.m00 * width/2, projectionMatrix.m11 * height/2).
        // width/height: screen size in pixels.
        // astern: half-angle of the cone straight behind in which the direction
        //   is ambiguous; the arrow then sits at the side of the shorter turn.
        // hysteresis: how far past straight behind the target must move before
        //   that side changes, so the arrow doesn't flicker left/right.
        // side: last side for this marker (in/out); NoSide if unknown.
        public static PinResult Pin(double localX, double localY, double localZ,
                                    double scaleX, double scaleY, double width, double height,
                                    double asternDeg, double hysteresisDeg, ref int side)
        {
            double cx = width / 2, cy = height / 2;
            double dist = Math.Sqrt(localX * localX + localY * localY + localZ * localZ);
            if (dist < 1e-9) return new PinResult { X = (float)cx, Y = (float)cy };

            double dx, dy;
            if (localZ > 0)
            {
                dx = scaleX * localX / localZ;
                dy = scaleY * localY / localZ;
                if (Math.Abs(dx) <= cx && Math.Abs(dy) <= cy)
                {
                    UpdateSide(localX / dist, hysteresisDeg, ref side);
                    return new PinResult { X = (float)(cx + dx), Y = (float)(cy + dy), AngleRad = (float)Math.Atan2(dy, dx) };
                }
            }
            else
            {
                dx = scaleX * localX;
                dy = scaleY * localY;
            }

            UpdateSide(localX / dist, hysteresisDeg, ref side);

            // Angle between the target and straight behind the camera.
            double offAstern = Math.Acos(Clamp(-localZ / dist, -1, 1)) * 180 / Math.PI;
            if (localZ < 0 && offAstern < asternDeg)
            {
                // Nearly dead astern: up/down/left/right are all about equally
                // long turns; show the side of the shorter (horizontal) turn.
                if (side == NoSide) side = localX < 0 ? -1 : 1;
                dx = side;
                dy = 0;
            }

            // Scale the direction out to the screen rectangle.
            double tx = Math.Abs(dx) > 1e-12 ? cx / Math.Abs(dx) : double.PositiveInfinity;
            double ty = Math.Abs(dy) > 1e-12 ? cy / Math.Abs(dy) : double.PositiveInfinity;
            double t = Math.Min(tx, ty);
            if (double.IsInfinity(t)) t = 0;
            return new PinResult
            {
                Pinned = true,
                X = (float)(cx + dx * t),
                Y = (float)(cy + dy * t),
                AngleRad = (float)Math.Atan2(dy, dx),
            };
        }

        // Switches side only once the target is clearly on the other one.
        private static void UpdateSide(double normalizedX, double hysteresisDeg, ref int side)
        {
            double band = Math.Sin(hysteresisDeg * Math.PI / 180);
            if (normalizedX > band) side = 1;
            else if (normalizedX < -band) side = -1;
        }

        private static double Clamp(double v, double lo, double hi) => v < lo ? lo : v > hi ? hi : v;
    }
}
