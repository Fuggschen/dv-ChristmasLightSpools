namespace ChristmasLightSpools.Game
{
    // Saved by index: append new styles at the end so existing saves keep theirs.
    public enum StrandStyle
    {
        // Glowing rope light tube.
        Tube,
        // Twisted two-wire cord with mini bulbs.
        Bulbs,
    }

    // Saved by index: append new sizes at the end so existing saves keep theirs.
    public enum StrandSize
    {
        Thin,
        Thick,
    }

    public static class StrandSizes
    {
        // Thick strands have this many times the wire, tube and bulb size of thin ones.
        public const float ThickScale = 4f;

        public static StrandSize FromIndex(int? index)
        {
            return index == (int)StrandSize.Thick ? StrandSize.Thick : StrandSize.Thin;
        }

        public static float Scale(StrandSize size) => size == StrandSize.Thick ? ThickScale : 1f;
    }

    public static class StrandStyles
    {
        public static StrandStyle FromIndex(int? index)
        {
            return index == (int)StrandStyle.Bulbs ? StrandStyle.Bulbs : StrandStyle.Tube;
        }
    }
}
