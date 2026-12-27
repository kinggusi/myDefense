using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using MyDefense.Battle.Combat;
using MyDefense.Battle.Presentation;
using NUnit.Framework;
using UnityEngine;

namespace MyDefenseGame.Editor.Tests
{
    public sealed class BattleRosterProjectileTests
    {
        private const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
        private const long Attacker = (1L << 32) | 1L;
        private readonly List<GameObject> _owned = new();
        private HashSet<BattleArtImpact> _existing;
        private BattleUnitArtCatalog _catalog;

        [SetUp]
        public void SetUp()
        {
            _existing = Object.FindObjectsByType<BattleArtImpact>(FindObjectsSortMode.None).ToHashSet();
            _catalog = Resources.Load<BattleUnitArtCatalog>(BattleUnitArtCatalog.ResourcePath);
            Assert.That(_catalog, Is.Not.Null);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var impact in NewImpacts()) Object.DestroyImmediate(impact.gameObject);
            for (int i = _owned.Count - 1; i >= 0; i--)
                if (_owned[i] != null) Object.DestroyImmediate(_owned[i]);
            _owned.Clear();
        }

        private GameObject Create(string name)
        {
            var root = new GameObject(name);
            _owned.Add(root);
            return root;
        }

        private BattleArtImpact[] NewImpacts() =>
            Object.FindObjectsByType<BattleArtImpact>(FindObjectsSortMode.None).Where(x => !_existing.Contains(x)).ToArray();

        [Test]
        public void CompactDollFormationFollowsTheTileButLaunchKeepsTheCapturedSocket()
        {
            var root = Create("FusionKidnapUnit");
            root.AddComponent<UnitData>().specId = 31;
            var art = root.AddComponent<BattleUnitArtView>();
            Assert.True(art.Configure(_catalog, BattleUnitVisual.Puppeteer1, true));
            var tight = typeof(BattleUnitArtView).GetProperty("TightFormation", Private);
            Vector3 foot = art.Foot;
            var open = art.CaptureShot(1, false, 0);
            tight.SetValue(art, true);
            var squeezed = art.CaptureShot(2, false, 0);
            var right = art.CaptureShot(3, false, 2);
            float span = right.ResolveEmissionPoint(Vector3.one).x - squeezed.ResolveEmissionPoint(Vector3.one).x;
            Assert.That(span, Is.InRange(.54f,.61f));
            Assert.That(squeezed.ResolveEmissionPoint(Vector3.one).x, Is.GreaterThan(open.ResolveEmissionPoint(Vector3.one).x));
            Vector3 before = squeezed.ResolveEmissionPoint(Vector3.one);
            tight.SetValue(art, false);
            var settle = typeof(BattleUnitArtView).GetMethod("SettleOnTile", Private);
            var lift = typeof(BattleUnitArtView).GetMethod("LandingLift", Private);
            settle.Invoke(art, new object[]{false});
            float step = (float)lift.Invoke(art, null);
            Assert.That(step, Is.GreaterThan(0f));
            settle.Invoke(art, new object[]{true});
            Assert.That((float)lift.Invoke(art, null), Is.GreaterThan(step));
            Assert.That(art.Foot, Is.EqualTo(foot));
            root.transform.position += Vector3.right;
            Assert.That(squeezed.ResolveEmissionPoint(Vector3.one), Is.EqualTo(before));
            typeof(BattleUnitArtView).GetField("_placedAt", Private).SetValue(art,Time.unscaledTime-1f);
            Assert.That((float)lift.Invoke(art,null), Is.Zero);
        }

        [TestCase(BattleUnitVisual.Diad,"Cleave")]
        [TestCase(BattleUnitVisual.Mecharon,"Shock")]
        [TestCase(BattleUnitVisual.Puppeteer1,"Collapse")]
        [TestCase(BattleUnitVisual.Puppeteer2,"Airburst")]
        public void DedicatedSkillUsesItsOwnImpactWithoutAnExtraProjectile(BattleUnitVisual visual,string motion)
        {
            var at = new Vector3(1,1,-2);
            var shot = new BattleUnitArtShot(_catalog,visual,false,29+(int)visual,Vector3.zero,Vector3.zero,1,1,null,true);
            shot.PlayImpact(at, null);
            var impacts = NewImpacts();
            Assert.That(impacts.Length, Is.EqualTo(visual == BattleUnitVisual.Puppeteer2 ? 2 : 1));
            Assert.That(impacts.Count(i=>i.transform.position==at), Is.EqualTo(1));
            var effect = impacts.Single(i=>typeof(BattleArtImpact).GetField("_motion",Private).GetValue(i).ToString()==motion);
            var origin = effect.transform.position;
            var initial = effect.transform.localScale;
            typeof(BattleArtImpact).GetMethod("Pose",Private).Invoke(effect, new object[]{.5f});
            Assert.That(effect.transform.localScale, Is.Not.EqualTo(initial));
            Assert.That(effect.transform.position, Is.EqualTo(origin));
            Assert.That(effect.GetComponent<Collider>(), Is.Null);
        }

        [Test]
        public void EachBasicAttackHasDistinctPaintAndOneWakeOnAnUnchangedProjectile()
        {
            var unit = Create("FusionKidnapUnit");
            var data = unit.AddComponent<UnitData>();
            data.serverId = Attacker;
            var art = unit.AddComponent<BattleUnitArtView>();
            var root = Create("Original projectile");
            var collider = root.AddComponent<SphereCollider>();
            var legacy = root.AddComponent<SpriteRenderer>();
            var flight = root.AddComponent<BattlePaintedProjectileView>();
            var prepare = flight.GetType().GetMethod("PrepareArtwork", Private);
            var draw = flight.GetType().GetMethod("DrawArtwork", Private);
            var signatures = new HashSet<(Texture2D, Rect, Texture2D, Rect)>();
            var tints = new HashSet<Color32>();
            for (int id = 8; id <= 28; id++)
            {
                data.specId = id;
                Assert.That(art.ConfigureRoster(_catalog, id), Is.True);
                var shot = art.CaptureShot((ulong)id);
                Vector3 origin = shot.SimulationOrigin, target = origin + Vector3.right * 3f;
                root.transform.position = origin;
                prepare.Invoke(flight, new object[] { art, shot, (ulong)id });
                draw.Invoke(flight, new object[] { origin, target, null });
                Assert.That(legacy.enabled, Is.False);
                var core = (SpriteRenderer)flight.GetType().GetField("_paint", Private).GetValue(flight);
                var wake = (SpriteRenderer)flight.GetType().GetField("_wake", Private).GetValue(flight);
                Assert.That(wake.transform.parent, Is.SameAs(core.transform));
                Assert.That(core.GetComponentsInChildren<Collider>(), Is.Empty);
                Assert.That(signatures.Add((core.sprite.texture, core.sprite.rect, wake.sprite.texture, wake.sprite.rect)),
                    Is.True, "Duplicate flight silhouette and wake for " + id);
                Assert.That(tints.Add(core.color), Is.True, "Duplicate tint for " + id);
                float width = core.transform.localScale.x;
                Assert.That(width, Is.InRange(.34f, .70f));
                draw.Invoke(flight, new object[] { Vector3.Lerp(origin, target, .125f), target, null });
                Assert.That(core.transform.localScale.x, Is.GreaterThan(width));
                Assert.That(wake.transform.localScale.x, Is.GreaterThan(0f));
                draw.Invoke(flight, new object[] { target, target, null });
                Assert.That(core.transform.position, Is.EqualTo(target));
                Assert.That(root.transform.position, Is.EqualTo(origin));
                Assert.That(collider.enabled, Is.True);
                Assert.That(collider.radius, Is.EqualTo(.5f));
                flight.ReleaseArtwork();
                Assert.That(legacy.enabled, Is.True);
                Assert.That(core == null && wake == null, Is.True);
            }
            Assert.That(NewImpacts(), Has.Length.EqualTo(21), "Flight only emits one muzzle cue per shot.");
        }

        [Test]
        public void CapturedBasicShotCannotBecomeASecondImpactOnlyShot()
        {
            var controller = Create("Battle art").AddComponent<BattleDevelopmentArtOverride>();
            var presenter = typeof(BattleDevelopmentArtOverride);
            presenter.GetField("_catalog", Private).SetValue(controller, _catalog);
            var shots = (System.Collections.IDictionary)presenter.GetField("_shots", Private).GetValue(controller);
            var entry = shots.GetType().GetGenericArguments()[1];
            object captured = System.Activator.CreateInstance(entry, true);
            entry.GetField("artwork").SetValue(captured, new BattleUnitArtShot(_catalog, default, false, 22,
                Vector3.zero, Vector3.zero, 1, 0, projectileId: 7));
            entry.GetField("attackerId").SetValue(captured, Attacker);
            entry.GetField("roster").SetValue(captured, true);
            shots.Add(7UL, captured);
            var sender = Create("Spawner").AddComponent<BattleProjectileSpawner>();
            var contact = presenter.GetMethod("ObserveHit", Private);
            object[] args = { sender, 7UL, Attacker, 22L, false, Vector3.one, false };
            contact.Invoke(controller, args);
            contact.Invoke(controller, args);
            Assert.That(controller.ObservedImpacts, Is.EqualTo(1));
            Assert.That(controller.ImpactOnlyCount, Is.Zero);
            Assert.That(NewImpacts(), Has.Length.EqualTo(1));
            presenter.GetMethod("ResetForSession", Private).Invoke(controller, new object[] { sender });
            contact.Invoke(controller, args);
            Assert.That(controller.ImpactOnlyCount, Is.EqualTo(1));
            Assert.That(NewImpacts(), Has.Length.EqualTo(2));
        }

        [Test]
        public void AuthorityContactWithoutFlightUsesTheStampedSpeciesAndProjectedPointOnce()
        {
            var controller = Create("Battle art").AddComponent<BattleDevelopmentArtOverride>();
            typeof(BattleDevelopmentArtOverride).GetField("_catalog", Private).SetValue(controller, _catalog);
            var sender = Create("Spawner").AddComponent<BattleProjectileSpawner>();
            var contact = typeof(BattleDevelopmentArtOverride).GetMethod("ObserveHit", Private);
            for (int id = 8; id <= 28; id++)
            {
                Vector3 point = Vector3.right * id;
                object[] stamp = { sender, (ulong)id, Attacker, (long)id, false, point, id % 2 == 0 };
                contact.Invoke(controller, stamp);
                contact.Invoke(controller, stamp);
                Assert.That(NewImpacts().Count(x => x.transform.position == point), Is.EqualTo(1));
            }
            contact.Invoke(controller, new object[] { sender, 99UL, 0L, 23L, false, Vector3.zero, false });
            Assert.That(controller.SkippedUnstampedImpacts, Is.EqualTo(1));
            Assert.That(controller.ImpactOnlyCount, Is.EqualTo(21));
            Assert.That(controller.ObservedShots, Is.Zero);
            Assert.That(NewImpacts(), Has.Length.EqualTo(21));
        }
    }
}
