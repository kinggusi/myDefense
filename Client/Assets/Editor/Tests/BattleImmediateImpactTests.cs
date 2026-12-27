using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using MyDefense.Battle.Combat;
using MyDefense.Battle.Presentation;
using NUnit.Framework;
using UnityEngine;

namespace MyDefenseGame.Editor.Tests
{
    public sealed class BattleImmediateImpactTests
    {
        private const long Attacker = (1L << 32) | 1L;
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private GameObject _owner;
        private GameObject _senderObject;
        private BattleDevelopmentArtOverride _art;
        private BattleProjectileSpawner _sender;
        private BattleUnitArtCatalog _catalog;
        private HashSet<BattleArtImpact> _existing;

        [SetUp]
        public void SetUp()
        {
            _existing = Object.FindObjectsByType<BattleArtImpact>(FindObjectsSortMode.None).ToHashSet();
            _catalog = Resources.Load<BattleUnitArtCatalog>(BattleUnitArtCatalog.ResourcePath);
            _owner = new GameObject("Immediate impact presentation");
            _senderObject = new GameObject("Authority presentation sender");
            _art = _owner.AddComponent<BattleDevelopmentArtOverride>();
            _sender = _senderObject.AddComponent<BattleProjectileSpawner>();
            typeof(BattleDevelopmentArtOverride).GetField("_catalog", Private).SetValue(_art, _catalog);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var impact in NewImpacts()) Object.DestroyImmediate(impact.gameObject);
            Object.DestroyImmediate(_owner);
            Object.DestroyImmediate(_senderObject);
        }

        private BattleArtImpact[] NewImpacts() => Object.FindObjectsByType<BattleArtImpact>(FindObjectsSortMode.None)
            .Where(impact => !_existing.Contains(impact)).ToArray();

        private void Hit(ulong projectile, long attacker, long species, bool special = false)
        {
            typeof(BattleDevelopmentArtOverride).GetMethod("ObserveHit", Private)
                .Invoke(_art, new object[] { _sender, projectile, attacker, species, special, Vector3.one, false });
        }

        [TestCase(6300, 6371, 6452, .17875, true)]
        [TestCase(6300, 6371, 6452, .13755, true)]
        [TestCase(6300, 6371, 6452, .401, false)]
        [TestCase(6300, 6371, 6492, .001, false)]
        [TestCase(6372, 6371, 6452, .01, false)]
        [TestCase(6300, 6460, 6452, .01, false)]
        public void RecentRemovalUsesServerTicksAndLocalRemovalTime(int generation, int hit, int confirmed,
            double secondsSinceRemoval, bool expected)
        {
            Assert.That(BattleProjectileSpawner.IsRecentRemovedHit(generation, hit, confirmed, 1f / 60f, secondsSinceRemoval), Is.EqualTo(expected));
        }

        [TestCase(1, 1, 0f)]     // canonical P1 or a solo boss
        [TestCase(2, 1, 10f)]    // P2 viewing an ordinary P1 lane
        [TestCase(2, 2, 10f)]    // P2 viewing an ordinary P2 lane with its opposite supplied
        [TestCase(2, 3, 0f)]     // shared boss has no local lane remap
        public void ContactUsesTheOriginalLanePositionAndCurrentCamera(int slot, int laneCode, float offset)
        {
            var source = new List<Transform>();
            var opposite = new List<Transform>();
            var corners = new[] { Vector3.zero, Vector3.right * 2, new Vector3(2, 0, 2), Vector3.forward * 2 };
            foreach (var corner in corners)
            {
                var a = new GameObject().transform;
                a.SetParent(_owner.transform); a.position = corner; source.Add(a);
                var b = new GameObject().transform;
                b.SetParent(_owner.transform); b.position = corner + Vector3.right * 10; opposite.Add(b);
            }
            var cameraRotation = Quaternion.Euler(54f, 0, 0);
            var stamp = new BattleImpactStamp { LaneCode = laneCode, BodyHeight = 1f, CanonicalRoot = Vector3.forward };
            Assert.That(stamp.TryProject(slot, source, opposite, cameraRotation, out var socket), Is.True);
            var expected = new Vector3(offset, BattleMonsterArtView.FootHeight, 1) + cameraRotation * (Vector3.up * .52f);
            Assert.That(Vector3.Distance(expected, socket), Is.LessThan(.0001f));
            Assert.That(stamp.TryProject(0, source, opposite, cameraRotation, out _), Is.False);
            if (slot == 2 && laneCode < 3)
                Assert.That(stamp.TryProject(slot, null, null, cameraRotation, out _), Is.False);
        }

        [Test]
        public void RemovedTargetContactIsVisualOnlyAndLiveContactsStillReachTheBalanceLab()
        {
            int measurements = 0;
            void Count(BattleProjectileSpawner _, ulong id, long attacker, Vector3 point) => measurements++;
            // Plain MonoBehaviours do not subscribe automatically in every EditMode context.
            var observer = typeof(BattleDevelopmentArtOverride);
            observer.GetMethod("OnDisable", Private).Invoke(_art, null);
            observer.GetMethod("OnEnable", Private).Invoke(_art, null);
            BattleProjectileSpawner.PresentationPrimaryHit += Count;
            try
            {
                var dispatch = typeof(BattleProjectileSpawner).GetMethod("DispatchImpact", Private);
                dispatch.Invoke(_sender, new object[] { 7UL, Attacker, 31L, false, Vector3.one, true });
                Assert.That(measurements, Is.Zero);
                Assert.That(_art.ObservedImpacts, Is.EqualTo(1));
                Assert.That(_art.ObservedShots, Is.Zero);
                Assert.That(NewImpacts(), Has.Length.EqualTo(1));
                dispatch.Invoke(_sender, new object[] { 8UL, Attacker, 31L, false, Vector3.one, false });
                Assert.That(measurements, Is.EqualTo(1));
                Assert.That(_art.ObservedImpacts, Is.EqualTo(2));
            }
            finally
            {
                BattleProjectileSpawner.PresentationPrimaryHit -= Count;
                observer.GetMethod("OnDisable", Private).Invoke(_art, null);
            }
        }

        [Test]
        public void PooledOrDisconnectedTargetCannotRetainRemovalEvidenceAfterSessionReset()
        {
            var id = new Fusion.NetworkId { Raw = 9 };
            var args = new object[] { "same-room", id, 5UL, 1.0 };
            var remember = typeof(BattleProjectileSpawner).GetMethod("RecordRemoval", Private);
            var storage = (System.Collections.IDictionary)typeof(BattleProjectileSpawner)
                .GetField("_recentRemovals", Private).GetValue(_sender);
            remember.Invoke(_sender, args);
            Assert.That(storage.Contains(("same-room", id, 5UL)), Is.True);
            Assert.That(storage.Contains(("same-room", id, 6UL)), Is.False);
            Assert.That(storage.Contains(("other-room", id, 5UL)), Is.False);
            typeof(BattleProjectileSpawner).GetMethod("ResetPresentationSession", Private).Invoke(_sender, null);
            Assert.That(storage.Count, Is.Zero);
        }

        [Test]
        public void QueuedHitFromPreviousGenerationCannotReserveAnIdenticalHitInTheCurrentRoom()
        {
            var spawner = typeof(BattleProjectileSpawner);
            var ingress = spawner.GetMethod("QueuePrimaryHit", Private);
            var take = spawner.GetMethod("TryTakeCurrentHit", Private);
            spawner.GetField("_generationTick", Private).SetValue(_sender, 200);
            var target = new Fusion.NetworkId { Raw = 4 };
            void Receive(string room, int tick, long species) => ingress.Invoke(_sender, new object[] {
                17UL, Attacker, target, room, 5UL, species, false, default(BattleImpactStamp), tick
            });
            Receive("room", 199, 29);
            Receive("other-room", 200, 29);
            Receive("room", 200, 32);
            Receive("room", 200, 32);
            var pending = new object[] { "room", null };
            Assert.That((bool)take.Invoke(_sender, pending), Is.True);
            var hit = pending[1];
            Assert.That(hit.GetType().GetField("Species").GetValue(hit), Is.EqualTo(32L));
            Assert.That((bool)take.Invoke(_sender, pending), Is.False);
            var keys = spawner.GetField("_presentedHits", Private).GetValue(_sender);
            Assert.That(keys.GetType().GetProperty("Count").GetValue(keys), Is.EqualTo(1));
        }

        [Test]
        public void RemovedPuppeteerContactDoesNotReanimateTheShooterOrReturnTheDoll()
        {
            var unit = new GameObject("FusionKidnapUnit");
            unit.transform.SetParent(_owner.transform);
            var data = unit.AddComponent<UnitData>();
            data.specId = 32; data.serverId = Attacker;
            var view = (BattleUnitArtView)typeof(BattleDevelopmentArtOverride).GetMethod("EnsureView", Private)
                .Invoke(_art, new object[] { data });
            var shot = view.CaptureShot(3UL);
            Assert.That(shot.Matches(view), Is.True);
            var shotTime = typeof(BattleUnitArtView).GetField("_shotTime", Private);
            var returnTime = typeof(BattleUnitArtView).GetField("_returnStarted", Private);
            object beforeShot = shotTime.GetValue(view), beforeReturn = returnTime.GetValue(view);
            shot.PlayImpact(Vector3.one, view, true);
            Assert.That(shotTime.GetValue(view), Is.EqualTo(beforeShot));
            Assert.That(returnTime.GetValue(view), Is.EqualTo(beforeReturn));
            Assert.That(NewImpacts(), Has.Length.EqualTo(1));
        }

        [TestCase(29L, false, BattleUnitVisual.Diad, 4, 1)]
        [TestCase(30L, false, BattleUnitVisual.Mecharon, 4, 1)]
        [TestCase(31L, false, BattleUnitVisual.Puppeteer1, 2, 1)]
        [TestCase(32L, true, BattleUnitVisual.Puppeteer2, 4, 2)]
        public void UnobservedFlightShowsItsCanonicalContactAtTheHitPosition(long species, bool special,
            BattleUnitVisual visual, int expectedFrame, int layers)
        {
            Hit(37, Attacker, species, special);
            var effects = NewImpacts();
            Assert.That(_art.ObservedShots, Is.Zero);
            Assert.That(_art.ObservedImpacts, Is.EqualTo(1));
            Assert.That(_art.ImpactOnlyCount, Is.EqualTo(1));
            Assert.That(_art.SkippedUnstampedImpacts, Is.Zero);
            Assert.That(effects.Length, Is.EqualTo(layers));
            var expected = _catalog.Effects(visual).Create(expectedFrame);
            try
            {
                // Every strike is anchored to the supplied socket. Airburst adds an airborne bloom.
                Assert.That(effects.Count(e => Vector3.Distance(e.transform.position, Vector3.one) < .001f), Is.EqualTo(1));
                var point = Vector3.one + Vector3.up * (layers == 2 ? .6f : 0f);
                var body = effects.Single(e => Vector3.Distance(e.transform.position, point) < .001f);
                var actual = body.GetComponent<SpriteRenderer>().sprite;
                Assert.That(actual.texture, Is.SameAs(expected.texture));
                Assert.That(actual.rect, Is.EqualTo(expected.rect));
            }
            finally { Object.DestroyImmediate(expected); }
        }

        [TestCase(0L, 30L)]
        [TestCase(4294967321L, 30L)] // slot 25 is outside the board
        [TestCase(Attacker, 0L)]
        [TestCase(Attacker, 98765L)]
        public void MissingSourceOrUnsupportedSpeciesCannotInventArtwork(long attacker, long species)
        {
            Hit(14, attacker, species);
            Assert.That(_art.SkippedUnstampedImpacts, Is.EqualTo(1));
            Assert.That(_art.ObservedImpacts, Is.Zero);
            Assert.That(NewImpacts(), Is.Empty);
        }

        [TestCase(BattleDevelopmentArtOverride.Selection.Mecharon, 29L, BattleUnitVisual.Mecharon)]
        [TestCase(BattleDevelopmentArtOverride.Selection.Mixed, 8L, BattleUnitVisual.Puppeteer2)]
        public void LocalPreviewUsesTheLaunchSpeciesEvenAfterTheSlotHasChanged(
            BattleDevelopmentArtOverride.Selection selection, long launchSpecies, BattleUnitVisual expectedVisual)
        {
            _art.SetSelection(selection);
            var replacement = new GameObject("FusionKidnapUnit");
            try
            {
                var data = replacement.AddComponent<UnitData>();
                data.serverId = Attacker;
                long replacementSpecies = selection == BattleDevelopmentArtOverride.Selection.Mixed ? 29L : 31L;
                data.specId = replacementSpecies;
                typeof(BattleDevelopmentArtOverride).GetMethod("EnsureView", Private)
                    .Invoke(_art, new object[] { data });
                Hit(42, Attacker, launchSpecies);
                var impact = NewImpacts().Single();
                var expected = _catalog.Effects(expectedVisual).Create(
                    expectedVisual >= BattleUnitVisual.Puppeteer1 ? 2 : 4);
                try
                {
                    var sprite = impact.GetComponent<SpriteRenderer>().sprite;
                    Assert.That(sprite.texture, Is.SameAs(expected.texture));
                    Assert.That(sprite.rect, Is.EqualTo(expected.rect));
                    Assert.That(_art.ObservedShots, Is.Zero);
                    Assert.That(_art.ImpactOnlyCount, Is.EqualTo(1));
                    Assert.That(replacement.GetComponent<UnitData>().specId, Is.EqualTo(replacementSpecies));
                }
                finally { Object.DestroyImmediate(expected); }
            }
            finally { Object.DestroyImmediate(replacement); }
        }

        [Test]
        public void PreviewRequiresARealSpeciesEvenWithAForcedVisual()
        {
            _art.SetSelection(BattleDevelopmentArtOverride.Selection.Mecharon);
            Hit(8, Attacker, 0);
            Assert.That(_art.SkippedUnstampedImpacts, Is.EqualTo(1));
            Assert.That(NewImpacts(), Is.Empty);
        }

        [Test]
        public void DifferentSourceForAnExistingIdIsRejectedAndNewSessionCanReuseTheId()
        {
            Hit(7, Attacker, 30);
            Hit(7, Attacker + 1, 30);
            Hit(7, Attacker, 31);
            Assert.That(_art.ObservedImpacts, Is.EqualTo(1));
            Assert.That(_art.SkippedUnstampedImpacts, Is.EqualTo(2));
            typeof(BattleDevelopmentArtOverride).GetMethod("ResetForSession", Private)
                .Invoke(_art, new object[] { _sender });
            Assert.That(_art.ImpactOnlyCount, Is.Zero);
            Hit(7, Attacker + 1, 31);
            Assert.That(_art.ObservedImpacts, Is.EqualTo(1));
            Assert.That(_art.SkippedUnstampedImpacts, Is.Zero);
        }
    }
}
