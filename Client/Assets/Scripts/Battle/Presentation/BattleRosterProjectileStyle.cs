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
                // Each family keeps a core across four ranks. Wake, tint and reach grow per rank.
                22 => new(Frame.Halo,   Frame.Glint,   Frame.Halo,    0x7aefff, .42f, .10f,-25, 1),
                15 => new(Frame.Halo,   Frame.Silk,    Frame.Halo,    0x60e3ff, .47f, .11f,-30, 1),
                8  => new(Frame.Halo,   Frame.Crest,   Frame.Stream,  0x49dfff, .51f, .12f,-42, 2),
                1  => new(Frame.Halo,   Frame.Stream,  Frame.Stream,  0x90faff, .57f, .14f,-50, 2),
                23 => new(Frame.Moon,   Frame.Glint,   Frame.Claw,    0xff91b5, .46f,-.06f, 58, 1),
                16 => new(Frame.Moon,   Frame.Silk,    Frame.Claw,    0xff79ac, .50f,-.07f, 74, 1),
                9  => new(Frame.Moon,   Frame.Lance,   Frame.Claw,    0xff64a3, .55f,-.08f, 82, 2),
                2  => new(Frame.Moon,   Frame.Claw,    Frame.Bloom,   0xffb38a, .60f,-.09f, 94, 2),
                24 => new(Frame.Claw,   Frame.Glint,   Frame.Sparks,  0xb394ff, .45f,-.09f,-25, 1),
                17 => new(Frame.Claw,   Frame.Silk,    Frame.Sparks,  0xba80ff, .52f,-.11f,-30, 1),
                10 => new(Frame.Claw,   Frame.Stream,  Frame.Sparks,  0xc878ff, .59f,-.13f,-34, 2),
                3  => new(Frame.Claw,   Frame.Fissure, Frame.Shatter, 0xde83ff, .65f,-.15f,-38, 2),
                25 => new(Frame.Flash,  Frame.Sparks,  Frame.Glint,   0xfff366, .42f, .00f,  0, 3),
                18 => new(Frame.Flash,  Frame.Stream,  Frame.Sparks,  0xffea45, .45f, .00f,  0, 3),
                11 => new(Frame.Flash,  Frame.Lance,   Frame.Sparks,  0xffdc55, .50f, .00f,  0, 3),
                4  => new(Frame.Flash,  Frame.Fissure, Frame.Flash,   0xffec99, .56f, .00f,  0, 3),
                26 => new(Frame.Shell,  Frame.Glint,   Frame.Blast,   0xff8292, .39f, .10f, 48, 1),
                19 => new(Frame.Shell,  Frame.Sparks,  Frame.Blast,   0xff7388, .44f, .12f, 52, 2),
                12 => new(Frame.Shell,  Frame.Star,    Frame.Blast,   0xff5972, .50f, .14f, 56, 2),
                5  => new(Frame.Shell,  Frame.Flame,   Frame.Blast,   0xff9565, .55f, .15f, 60, 2),
                27 => new(Frame.Lance,  Frame.Glint,   Frame.Shatter, 0xb2f6ff, .48f, .00f,  0, 1),
                20 => new(Frame.Lance,  Frame.Silk,    Frame.Shatter, 0x95ebff, .52f, .00f,  0, 1),
                13 => new(Frame.Lance,  Frame.Star,    Frame.Shatter, 0x83deff, .58f, .00f,  0, 2),
                6  => new(Frame.Lance,  Frame.Shatter, Frame.Shatter, 0xd2fbff, .66f, .00f,  0, 2),
                28 => new(Frame.Stream, Frame.Moon,    Frame.Glint,   0xbce7ff, .47f, .11f,-18, 1),
                21 => new(Frame.Stream, Frame.Glint,   Frame.Glint,   0xa2ffec, .50f, .12f,-25, 1),
                14 => new(Frame.Stream, Frame.Silk,    Frame.Halo,    0x79ffea, .55f, .13f,-32, 2),
                7  => new(Frame.Stream, Frame.Crest,   Frame.Halo,    0xa1fff9, .62f, .14f,-43, 2),
                33 => new(Frame.Star,   Frame.Glint,   Frame.Flash,   0x69f8eb, .47f, .06f, 35, 2),
                34 => new(Frame.Moon,   Frame.Star,    Frame.Star,    0xffdc99, .51f,-.14f, 61, 1),
                35 => new(Frame.Bloom,  Frame.Silk,    Frame.Bloom,   0xacff44, .55f, .11f,-49, 2),
                36 => new(Frame.Crest,  Frame.Lance,   Frame.Shatter, 0x65ffef, .54f,-.09f, 34, 1),
                37 => new(Frame.Fissure,Frame.Stream,  Frame.Blast,   0x86adff, .66f, .00f,  0, 1),
                38 => new(Frame.Fissure,Frame.Sparks,  Frame.Flash,   0xff667f, .58f,-.08f,-74, 2),
                39 => new(Frame.Silk,   Frame.Glint,   Frame.Bloom,   0xff96eb, .60f, .13f,  0, 2),
                40 => new(Frame.Star,   Frame.Halo,    Frame.Fissure, 0xbe95ff, .66f,-.13f,144, 3),
                41 => new(Frame.Crest,  Frame.Flame,   Frame.Blast,   0x87eaff, .66f, .12f, 42, 3),
                42 => new(Frame.Star,   Frame.Flash,   Frame.Blast,   0xffed8e, .56f, .00f,180, 3),
                43 => new(Frame.Halo,   Frame.Moon,    Frame.Bloom,   0xff8dc6, .53f, .14f,-52, 2),
                44 => new(Frame.Missile,Frame.Flame,   Frame.Blast,   0xffc14d, .65f, .00f,  0, 1),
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

        // Keep the hit point fixed. Give the wake its own rhythm instead of another projectile.
        internal Vector3 WakeShape(float progress)
        {
            float curl = Mathf.Sin(progress * Mathf.PI * 2f);
            float arc = 4f * progress * (1f - progress);
            return _core switch
            {
                Frame.Halo => new(.84f, 1f + .56f * arc, 36f * curl),
                Frame.Moon or Frame.Claw => new(.89f, 1.33f, -42f + 84f * progress),
                Frame.Sparks or Frame.Flash => new(1.1f + .3f * curl, .55f, 18f * Mathf.Sign(curl)),
                Frame.Lance or Frame.Missile or Frame.Shell => new(1.44f, .65f, 0f),
                Frame.Stream or Frame.Silk => new(1.12f, .84f, 22f * curl),
                Frame.Fissure or Frame.Blast => new(.72f, 1f + .85f * arc, 0f),
                Frame.Bloom or Frame.Flame => new(.87f, 1.4f - .34f * curl, 30f * curl),
                _ => new(1f, .94f, _spin * arc * .38f)
            };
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
