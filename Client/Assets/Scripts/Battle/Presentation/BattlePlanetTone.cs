using UnityEngine;

namespace MyDefense.Battle.Presentation
{
    // Per-session palette and orbit. Zero is neutral for dailies and unknown maps.
    internal readonly struct BattlePlanetTone
    {
        public readonly int Index, Bed;
        public readonly float Pitch;
        public readonly Color Shell, Accent;
        public readonly Vector4 Drift;

        private BattlePlanetTone(int index, int shell, int accent, float wind, float rise, int bed, float pitch)
        {
            Index = index;
            Shell = Colour(shell);
            Accent = Colour(accent);
            Drift = new Vector4(wind, rise, index, .052f);
            Bed = bed;
            Pitch = pitch;
        }

        private static Color Colour(int rgb) =>
            new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);

        internal static BattlePlanetTone Resolve(string map) => map switch
        {
            "NEPTUNE" => new(1, 0x346bc5, 0x79faff, -.16f, .08f, 0, .81f),
            "URANUS"  => new(2, 0x217c83, 0xa1ffb6, .04f, .19f, 0, 1.13f),
            "SATURN"  => new(3, 0x945731, 0xffcf76, .19f, -.04f, 2, 1.26f),
            "JUPITER" => new(4, 0xa74632, 0xffb090, -.23f, -.07f, 2, .78f),
            "MARS"    => new(5, 0xa12641, 0xff8841, .14f, .08f, 1, .76f),
            "EARTH"   => new(6, 0x384961, 0x8ce2ff, -.09f, .02f, 0, .98f),
            "VENUS"   => new(7, 0x965496, 0xffb5d6, .07f, .10f, 1, .62f),
            "MERCURY" => new(8, 0x655589, 0xc5ccff, -.11f, -.10f, 1, 1.02f),
            "SUN"     => new(9, 0xd74614, 0xffed64, .03f, .24f, 2, 1.49f),
            _ => default
        };
    }
}
