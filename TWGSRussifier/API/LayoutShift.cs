namespace TWGSRussifier.API
{
    /// <summary>What a relative layout shift does with a position found in the game.</summary>
    internal enum LayoutShiftDecision
    {
        /// <summary>The position is the game's known one: move it by the shift.</summary>
        Shift,

        /// <summary>The position is already the known one plus the shift (applied earlier): leave it.</summary>
        AlreadyShifted,

        /// <summary>Another position (a game update or another mod moved the object): leave it and report the value.</summary>
        Unknown
    }

    /// <summary>
    /// Pure decision of a relative layout shift (no Unity types, unit-tested): a shift is applied only to the game's known
    /// position, within <see cref="Tolerance"/> units on each axis, like the control mapper's known-value checks
    /// (<see cref="MapperLayout"/>). Applying twice is harmless: the second time finds the shifted position. A shift must
    /// be longer than twice the tolerance on at least one axis, otherwise the two positions cannot be told apart.
    /// </summary>
    internal static class LayoutShift
    {
        /// <summary>Allowed difference per axis, in canvas units.</summary>
        internal const float Tolerance = 0.5f;

        internal static LayoutShiftDecision Decide(float x, float y, float knownX, float knownY, float shiftX, float shiftY)
        {
            if (Near(x, knownX) && Near(y, knownY)) return LayoutShiftDecision.Shift;
            if (Near(x, knownX + shiftX) && Near(y, knownY + shiftY)) return LayoutShiftDecision.AlreadyShifted;
            return LayoutShiftDecision.Unknown;
        }

        private static bool Near(float value, float expected) => value > expected - Tolerance && value < expected + Tolerance;
    }
}
