using System.Collections.Generic;
using UnityEngine;

namespace MyDefense.Battle.Presentation
{
    /// <summary>Cosmetic cues on one approved basic shot. The wake is attached to the same sprite.</summary>
    internal readonly struct BattleRosterProjectileStyle
    {
        // The three six-frame BattleEffectArt sheets are in reading order.
        private enum Frame
        {
            Star, Lance, Moon, Crest, Shatter, Stream,
            Flash, Shell, Missile, Flame, Blast, Fissure,
            Halo, Claw, Sparks, Glint, Bloom, Silk
        }

        private readonly Frame _core, _wake, _contact;
        private readonly float _bend, _spin, _beats;
        internal readonly float Width;
        internal readonly Color Tint;
        internal bool Active => Width > 0f;

        private BattleRosterProjectileStyle(Frame core, Frame wake, Frame contact, int rgb,
            float width, float bend, float spin, float beats)
        {
            _core = core; _wake = wake; _contact = contact;
            Tint = new Color32((byte)(rgb >> 16), (byte)(rgb >> 8 & 255), (byte)(rgb & 255), 255);
            Width = width; _bend = bend; _spin = spin; _beats = beats;
        }

        internal static BattleRosterProjectileStyle For(long species, bool special)
        {
            if (special) return default;
            // Width and bend are in world units. Spin and pulse run over the observed flight.
            return species switch
            {
                8  => new(Frame.Star,   Frame.Silk,   Frame.Bloom,   0xe29bff, .43f,  .13f, 115, 2), // Alchemy
                9  => new(Frame.Lance,  Frame.Star,   Frame.Shatter, 0x83efff, .65f,  .00f,   0, 1), // Crystal
                10 => new(Frame.Claw,   Frame.Stream, Frame.Sparks,  0xc878ff, .59f, -.13f, -34, 2), // Shadow
                11 => new(Frame.Crest,  Frame.Flame,  Frame.Blast,   0xffb543, .66f,  .12f,  42, 3), // Phoenix
                12 => new(Frame.Crest,  Frame.Lance,  Frame.Shatter, 0x65ffef, .54f, -.09f,  34, 1), // Triton
                13 => new(Frame.Moon,   Frame.Claw,   Frame.Bloom,   0xff8dc6, .50f,  .14f, -52, 2), // Orchid
                14 => new(Frame.Star,   Frame.Flash,  Frame.Blast,   0xffed8e, .48f,  .00f, 180, 3), // Solar
                15 => new(Frame.Fissure,Frame.Flame,  Frame.Blast,   0xff573c, .56f, -.08f, -74, 2), // Magmon
                16 => new(Frame.Moon,   Frame.Halo,   Frame.Glint,   0x66ffbb, .41f,  .00f,   0, 3), // Echo
                17 => new(Frame.Halo,   Frame.Star,   Frame.Sparks,  0xffd5ab, .48f,  .09f, 155, 1), // Chroni
                18 => new(Frame.Shell,  Frame.Lance,  Frame.Flash,   0xa7eaff, .48f,  .00f,   0, 1), // UFO
                19 => new(Frame.Moon,   Frame.Glint,  Frame.Star,    0xffdc99, .51f, -.14f,  61, 1), // Luna
                20 => new(Frame.Silk,   Frame.Glint,  Frame.Bloom,   0xff96eb, .60f,  .13f,   0, 2), // Jelly
                21 => new(Frame.Missile,Frame.Silk,   Frame.Sparks,  0xffe878, .50f, -.05f,   0, 3), // Honey
                22 => new(Frame.Halo,   Frame.Glint,  Frame.Halo,    0x7aefff, .42f,  .10f, -25, 1), // Bubbly
                23 => new(Frame.Flash,  Frame.Stream, Frame.Sparks,  0xfff366, .43f,  .00f,   0, 3), // Sparky
                24 => new(Frame.Claw,   Frame.Silk,   Frame.Glint,   0xbcff74, .45f, -.11f, -58, 1), // Leafry
                25 => new(Frame.Star,   Frame.Sparks, Frame.Shatter, 0xc3a3ff, .36f,  .09f, 130, 1), // Rocky
                26 => new(Frame.Flame,  Frame.Glint,  Frame.Blast,   0xffab68, .48f,  .02f,   0, 2), // Flare
                27 => new(Frame.Glint,  Frame.Silk,   Frame.Halo,    0x8bffcd, .45f, -.09f,  45, 2), // Silly
                28 => new(Frame.Stream, Frame.Moon,   Frame.Glint,   0xbce7ff, .52f,  .11f, -18, 1), // Windy
                _ => default
            };
        }

        private static BattleEffectArt Atlas(BattleUnitArtCatalog catalog, Frame frame)
        {
            var atlas = catalog?.Effects((int)frame < 6 ? BattleUnitVisual.Diad :
                (int)frame < 12 ? BattleUnitVisual.Mecharon : BattleUnitVisual.Puppeteer1);
            return atlas?.HasValidBounds == true ? atlas : null;
        }

        internal Sprite CreateSprite(BattleUnitArtCatalog catalog, bool wake)
        {
            Frame frame = wake ? _wake : _core;
            return RosterShotInk.Acquire(Atlas(catalog, frame), (int)frame % 6);
        }

        internal void Flash(BattleUnitArtCatalog catalog, bool atHit, Vector3 point, Vector3 direction)
        {
            Frame frame = atHit ? _contact : _wake;
            BattleArtImpact.PlayTinted(Atlas(catalog, frame), (int)frame % 6, point,
                Width * (atHit ? 1.28f : .78f), atHit ? .18f : .105f, direction, Tint);
        }

        internal void Sample(float progress, out float bend, out float spin, out float width)
        {
            float envelope = 4f * progress * (1f - progress);
            bend = _bend * envelope;
            spin = _spin * (progress - .5f);
            width = Width * (1f + .11f * envelope * Mathf.Sin(progress * _beats * Mathf.PI * 2f));
        }
    }

    // Flights, wakes and short flashes share at most 18 frames per battle catalog.
    // Release the entire set once the last visible roster effect has left the board.
    internal static class RosterShotInk
    {
        private static readonly Dictionary<(BattleEffectArt, int), Sprite> Frames = new();
        private static Material _material;
        private static int _leases;

        internal static Sprite Acquire(BattleEffectArt sheet, int index)
        {
            if (sheet == null) return null;
            if (!Frames.TryGetValue((sheet,index), out var sprite) || sprite == null)
            {
                sprite = sheet.Create(index);
                if (sprite == null) return null;
                Frames[(sheet,index)] = sprite;
            }
            _leases++;
            return sprite;
        }

        internal static void Bind(SpriteRenderer renderer)
        {
            if (_material == null)
            {
                var shader = Resources.Load<Shader>("Battle/Presentation/RosterShot");
                if (shader == null)
                {
                    Debug.LogWarning("Missing roster shot shader. Using sprite tint.");
                    return;
                }
                _material = new Material(shader);
            }
            renderer.sharedMaterial = _material;
        }

        internal static void Release(Sprite sprite)
        {
            if (sprite == null || --_leases > 0) return;
            foreach (Sprite frame in Frames.Values) BattleSpriteGeometry.Release(frame);
            Frames.Clear();
            BattleSpriteGeometry.Release(_material);
            _material = null;
        }
    }
}
