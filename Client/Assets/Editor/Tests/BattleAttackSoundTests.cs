using System;
using System.Collections.Generic;
using MyDefense.Battle.Presentation;
using NUnit.Framework;
using UnityEngine;

namespace MyDefenseGame.Editor.Tests
{
    public sealed class BattleAttackSoundTests
    {
        [Test]
        public void FamiliesKeepARecognisableSoundWhilePromoting()
        {
            var voices = new HashSet<BattleAttackCue.Timbre>();
            for (int family=1; family<=7; family++)
            {
                BattleAttackCue.TryResolve(family,false,0,out var legendary);
                Assert.True(voices.Add(legendary.Voice));
                for(int step = 1; step < 4; step++)
                {
                    BattleAttackCue.TryResolve(family + 7 * step,false,0,out var cue);
                    Assert.That(cue.Voice,Is.EqualTo(legendary.Voice));
                    Assert.Greater(cue.Pitch,legendary.Pitch);
                }
            }
            const string path = "Battle/Presentation/Audio/";
            var music = Resources.Load<AudioClip>(path + "BossLoop");
            Assert.That(music.loadType,Is.EqualTo(AudioClipLoadType.Streaming));
            Assert.That(music.length,Is.InRange(23f,25f));
            foreach(string bed in new[]{"SkyStatic","SkyDrift","SkyRumble"})
                Assert.That(Resources.Load<AudioClip>(path+bed).length,Is.GreaterThan(6f));
        }

        [Test]
        public void EveryCurrentSpeciesHasAnIdentifiableBasicAttack()
        {
            var heard = new HashSet<(BattleAttackCue.Timbre, float)>();
            for (long species = 1; species <= 48; species++)
            {
                Assert.That(BattleAttackCue.TryResolve(species, false, 0, out var cue), Is.True);
                Assert.That(heard.Add((cue.Voice, cue.Pitch)), Is.True, $"Repeated sound on species {species}");
            }
            Assert.That(BattleAttackCue.TryResolve(0, false, 0, out _), Is.False);
        }

        [TestCase(29, BattleAttackCue.Timbre.Diad, BattleAttackCue.Timbre.DiadSever)]
        [TestCase(30, BattleAttackCue.Timbre.Mecharon, BattleAttackCue.Timbre.MecharonSalvo)]
        [TestCase(31, BattleAttackCue.Timbre.PuppeteerTrio, BattleAttackCue.Timbre.PuppeteerBurst)]
        [TestCase(32, BattleAttackCue.Timbre.PuppeteerArc, BattleAttackCue.Timbre.PuppeteerDetonate)]
        public void FeaturedSpeciesUseDistinctBasicAndSkillRecordings(int species,
            BattleAttackCue.Timbre expectedBasic, BattleAttackCue.Timbre expectedSkill)
        {
            Assert.That(BattleAttackCue.TryResolve(species, false, 0, out var basic), Is.True);
            Assert.That(BattleAttackCue.TryResolve(species, true, 0, out var special), Is.True);
            Assert.That(basic.Voice, Is.EqualTo(expectedBasic));
            Assert.That(special.Voice, Is.EqualTo(expectedSkill));
            Assert.That(special.Volume, Is.GreaterThan(basic.Volume));
        }

        [TestCase(29, 2)]
        [TestCase(31, 3)]
        public void CanonicalSwipesAndDollsRepeatTheirAuthoredCycle(int species, int cycle)
        {
            var phases = new HashSet<(BattleAttackCue.Timbre, float)>();
            for (byte phase = 0; phase < 6; phase++)
            {
                Assert.That(BattleAttackCue.TryResolve(species, false, phase, out var cue), Is.True);
                phases.Add((cue.Voice, cue.Pitch));
                BattleAttackCue.TryResolve(species, false, (byte)(phase % cycle), out var expected);
                Assert.That((cue.Voice, cue.Pitch), Is.EqualTo((expected.Voice, expected.Pitch)));
                if (species == 29)
                {
                    Assert.That(cue.Voice, Is.EqualTo(phase % 2 == 0
                        ? BattleAttackCue.Timbre.Diad : BattleAttackCue.Timbre.DiadReverse));
                }
            }
            Assert.That(phases.Count, Is.EqualTo(cycle));
        }

        [Test]
        public void EveryAttackTimbreShipsAsAShortMonoClip()
        {
            foreach (BattleAttackCue.Timbre voice in Enum.GetValues(typeof(BattleAttackCue.Timbre)))
            {
                var clip = Resources.Load<AudioClip>("Battle/Presentation/Audio/" + BattleAttackCue.ResourceName(voice));
                Assert.That(clip, Is.Not.Null, voice.ToString());
                Assert.That(clip.channels, Is.EqualTo(1));
                Assert.That(clip.length, Is.InRange(.1f, .6f));
                Assert.That(clip.loadType, Is.EqualTo(AudioClipLoadType.DecompressOnLoad));
            }
        }

        [Test]
        public void FourSimultaneousSpeciesShareTwoBasicVoicesAcrossVolleys()
        {
            var mix = new BattleAttackVoiceMix();
            var counts = new Dictionary<long, int> { {29, 0}, {30, 0}, {31, 0}, {32, 0} };
            var diad = new HashSet<BattleAttackCue.Timbre>();
            for (int volley = 0; volley < 32; volley++)
            {
                foreach (int species in new[] {29, 31, 30, 32})
                    mix.Offer(Shot(species, (byte)(volley % 6)));
                for (int slot = 0; slot < 2; slot++)
                {
                    Assert.That(mix.TryTake(false, slot == 1, volley, out var shot), Is.True);
                    mix.Played(shot);
                    counts[shot.Species]++;
                    if (shot.Species == 29) diad.Add(shot.Cue.Voice);
                }
                mix.EndFrame(volley);
            }
            int lowest = int.MaxValue, highest = 0;
            foreach (var count in counts.Values)
            {
                lowest = Math.Min(lowest, count);
                highest = Math.Max(highest, count);
            }
            Assert.That(highest - lowest, Is.LessThanOrEqualTo(2));
            Assert.That(diad.Count, Is.EqualTo(2));
        }

        [Test]
        public void CastsArrivingOneFrameLaterGetTurnsWithoutReplayingDiscardedShots()
        {
            var mix = new BattleAttackVoiceMix();
            var heard = new HashSet<long>();
            for (int volley = 0; volley < 8; volley++)
            {
                int remaining = 2;
                foreach (int first in new[] {29, 31})
                {
                    mix.Offer(Shot(first));
                    mix.Offer(Shot(first + 1));
                    while (remaining > 0 && mix.TryTake(false, remaining == 1, volley, out var shot))
                    {
                        mix.Played(shot);
                        heard.Add(shot.Species);
                        remaining--;
                    }
                    mix.EndFrame(volley);
                    Assert.That(mix.TryTake(false, false, volley, out _), Is.False);
                }
            }
            Assert.That(heard, Is.EquivalentTo(new[] {29L, 30L, 31L, 32L}));
            mix.Offer(Shot(32));
            mix.Reset();
            Assert.That(mix.TryTake(false, false, 9, out _), Is.False);
            mix.Offer(Shot(29));
            Assert.That(mix.TryTake(false, true, 9, out _), Is.True);
        }

        private static BattleShotSound Shot(int species, byte phase = 0)
        {
            BattleAttackCue.TryResolve(species, false, phase, out var cue);
            return new BattleShotSound((ulong)species, species, species, false, phase, 1, cue);
        }

        [Test]
        public void DuplicateAndMultiTargetSpawnsPlayOnceWhileOtherCastersAndSkillsCanPlay()
        {
            var gate = new BattleAttackSoundGate();
            gate.Begin(100);
            const float step = 1f / 60f;
            Assert.That(gate.Accept(1, 77, false, 125, 128, step), Is.True);
            Assert.That(gate.Accept(1, 77, false, 125, 129, step), Is.False);
            Assert.That(gate.Accept(2, 77, false, 125, 130, step), Is.False);
            Assert.That(gate.Accept(3, 77, true, 125, 130, step), Is.True);
            Assert.That(gate.Accept(4, 78, false, 125, 130, step), Is.True);
            Assert.That(gate.Accept(5, 77, false, 126, 130, step), Is.True);
        }

        [Test]
        public void RejoinAndLateBatchesSuppressHistoricalShotsAndAllowTheNextRealCast()
        {
            var gate = new BattleAttackSoundGate();
            const float step = 1f / 60f;
            gate.Begin(30);
            Assert.That(gate.Accept(1, 9, false, 32, 33, step), Is.True);
            gate.Begin(320);
            Assert.That(gate.Accept(21, 9, false, 319, 321, step), Is.False);
            Assert.That(gate.Accept(22, 9, false, 320, 350, step), Is.False);
            Assert.That(gate.Accept(23, 9, false, 400, 350, step), Is.False);
            Assert.That(gate.Accept(1, 9, false, 350, 351, step), Is.True);
            gate.Begin(int.MaxValue - 4);
            Assert.That(gate.Accept(5, 9, false, int.MaxValue, int.MinValue + 2, step), Is.True);
        }
    }
}
