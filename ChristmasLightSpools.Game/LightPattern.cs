namespace ChristmasLightSpools.Game
{
    // Saved by index: append new patterns at the end so existing saves keep theirs.
    public enum LightPattern
    {
        Static,
        SlowFade,
        Blink,
        Alternate,
        Chase,
        Twinkle,
        Wave,
    }

    public static class LightPatterns
    {
        public static readonly int Count = System.Enum.GetValues(typeof(LightPattern)).Length;

        public static LightPattern FromIndex(int? index)
        {
            return index.HasValue && index.Value >= 0 && index.Value < Count ? (LightPattern)index.Value : LightPattern.Static;
        }

        public static LightPattern Next(LightPattern pattern) => Step(pattern, 1);

        // Moves step patterns forward, or back for a negative step, wrapping around.
        public static LightPattern Step(LightPattern pattern, int step)
        {
            return (LightPattern)(((int)pattern + step % Count + Count) % Count);
        }
    }
}
