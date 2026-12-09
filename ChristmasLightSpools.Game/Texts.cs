namespace ChristmasLightSpools.Game
{
    // Every text the player sees, in one place for a later translation.
    public static class Texts
    {
        public static string SetStart(LightColor color) => $"Click to set the start of the light strand ({ColorName(color)}, scroll to change)";
        public static string SetEnd(float length, float slack) =>
            $"Click to set the end ({length:0.0} m, {(StrandRope.IsRigid(slack) ? "rigid" : $"{slack * 100f:0} % slack")}, scroll to change)";
        public const string AimAtSurface = "Aim at a surface to set the end";
        public const string DifferentTarget = "Both ends must be on the same car, or both off cars";
        public const string TooShort = "Too short";
        public static string TooLong(float length, float max) => $"Too long ({length:0.0} m of {max:0} m)";
        public const string Obstructed = "Something is in the way";
        public const string NotAllowedHere = "Gadgets cannot be mounted here";
        public const string NoRoomForClip = "No room for the clip here";
        public const string StrandItemMissing = "Light strand item missing";
        public static string ChangePattern(LightPattern pattern) => $"Click to change the pattern ({PatternName(pattern)})";

        public static string ColorName(LightColor color)
        {
            switch (color)
            {
                case LightColor.ColdWhite: return "cold white";
                case LightColor.WarmWhite: return "warm white";
                case LightColor.Red: return "red";
                case LightColor.Green: return "green";
                case LightColor.Blue: return "blue";
                case LightColor.Yellow: return "yellow";
                case LightColor.Purple: return "purple";
                case LightColor.Multicolor: return "multicolor";
                case LightColor.Orange: return "orange";
                case LightColor.Pink: return "pink";
                case LightColor.LightBlue: return "light blue";
                default: return color.ToString();
            }
        }

        public static string PatternName(LightPattern pattern)
        {
            switch (pattern)
            {
                case LightPattern.Static: return "static";
                case LightPattern.SlowFade: return "slow fade";
                case LightPattern.Blink: return "blink";
                case LightPattern.Alternate: return "alternate";
                case LightPattern.Chase: return "chase";
                case LightPattern.Twinkle: return "twinkle";
                case LightPattern.Wave: return "wave";
                default: return pattern.ToString();
            }
        }
    }
}
