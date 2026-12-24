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
