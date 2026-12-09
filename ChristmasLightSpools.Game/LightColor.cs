using UnityEngine;

namespace ChristmasLightSpools.Game
{
    // Saved by index: append new colors at the end so existing saves keep theirs.
    public enum LightColor
    {
        ColdWhite,
        WarmWhite,
        Red,
        Green,
        Blue,
        Yellow,
        Purple,
        Multicolor,
        Orange,
        Pink,
        LightBlue,
    }

    public static class LightColors
    {
        public static readonly int Count = System.Enum.GetValues(typeof(LightColor)).Length;

        // Scroll order, by hue; the enum order is the save order.
        private static readonly LightColor[] CycleOrder =
        {
            LightColor.ColdWhite, LightColor.WarmWhite, LightColor.Red, LightColor.Orange, LightColor.Yellow,
            LightColor.Green, LightColor.LightBlue, LightColor.Blue, LightColor.Purple, LightColor.Pink,
            LightColor.Multicolor,
        };

        // Multicolor cycles through these, one per segment.
        private static readonly Color[] MulticolorPalette =
        {
            Of(LightColor.Red), Of(LightColor.Green), Of(LightColor.Yellow), Of(LightColor.Blue), Of(LightColor.Purple),
        };

        public static LightColor FromIndex(int? index)
        {
            return index.HasValue && index.Value >= 0 && index.Value < Count ? (LightColor)index.Value : LightColor.WarmWhite;
        }

        public static LightColor Step(LightColor color, int direction)
        {
            int index = System.Array.IndexOf(CycleOrder, color);
            return CycleOrder[(index + direction + CycleOrder.Length) % CycleOrder.Length];
        }

        public static Color SegmentColor(LightColor color, int segment)
        {
            return color == LightColor.Multicolor ? MulticolorPalette[segment % MulticolorPalette.Length] : Of(color);
        }

        // Tint of the tube itself; multicolor tubes are clear.
        public static Color TubeTint(LightColor color)
        {
            return color == LightColor.Multicolor ? Color.white : Color.Lerp(Color.white, Of(color), 0.5f);
        }

        public static int MulticolorCount => MulticolorPalette.Length;

        // Color of the cable on the held spool. Multicolor is white here; its stripes come from a texture.
        public static Color CableTint(LightColor color)
        {
            return color == LightColor.Multicolor ? Color.white : Of(color);
        }

        private static Color Of(LightColor color)
        {
            switch (color)
            {
                case LightColor.ColdWhite: return new Color(0.85f, 0.92f, 1f);
                case LightColor.WarmWhite: return new Color(1f, 0.78f, 0.45f);
                case LightColor.Red: return new Color(1f, 0.08f, 0.05f);
                case LightColor.Green: return new Color(0.1f, 1f, 0.15f);
                case LightColor.Blue: return new Color(0.1f, 0.25f, 1f);
                case LightColor.Yellow: return new Color(1f, 0.75f, 0.05f);
                case LightColor.Purple: return new Color(0.7f, 0.15f, 1f);
                case LightColor.Orange: return new Color(1f, 0.35f, 0.02f);
                case LightColor.Pink: return new Color(1f, 0.3f, 0.6f);
                case LightColor.LightBlue: return new Color(0.35f, 0.75f, 1f);
                default: return Color.white;
            }
        }
    }
}
