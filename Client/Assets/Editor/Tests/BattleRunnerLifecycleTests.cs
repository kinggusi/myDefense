using System;
using System.Linq;
using System.Reflection;
using Fusion;
using MyDefense.Battle.Runtime;
using MyDefense.Shared.Contracts;
using NUnit.Framework;
using Assert = NUnit.Framework.Assert;
using Object = UnityEngine.Object;

namespace MyDefense.Battle.Tests
{
    public sealed class BattleRunnerLifecycleTests
    {
        [Test]
        public void WaveAuthorityWeavesTheReleaseEntryOffsetsAndRpcKeys()
        {
            var type = typeof(BattleWaveStateAuthority);
            // Counts alone do not detect a partial class moving ahead of the main file.
            Assert.That(type.GetCustomAttribute<NetworkBehaviourWeavedAttribute>()?.WordCount, Is.EqualTo(1513));
            void CheckOffset(string name, int expected)
            {
                var field = type.GetProperty(name)?.GetCustomAttribute<NetworkedWeavedAttribute>();
                Assert.That(field?.WordOffset, Is.EqualTo(expected), name);
            }
            CheckOffset(nameof(BattleWaveStateAuthority.AuthoritativeMapId), 35);
            CheckOffset(nameof(BattleWaveStateAuthority.Player1Ref), 99);
            CheckOffset(nameof(BattleWaveStateAuthority.Player2Ref), 100);
            CheckOffset(nameof(BattleWaveStateAuthority.Player1UserId), 101);
            CheckOffset(nameof(BattleWaveStateAuthority.Player2UserId), 166);
            CheckOffset(nameof(BattleWaveStateAuthority.Player1NormalResonanceLevel), 1509);
            CheckOffset(nameof(BattleWaveStateAuthority.Player2MythicResonanceLevel), 1512);

            string[] commands =
            {
                "RPC_MythicMergeRejected", "RPC_RequestSale", "RPC_RequestMergeOrSwap", "RPC_RequestUseInjector",
                "RPC_InjectorLocked", "RPC_MutationApplied", "RPC_RequestMythicChoice", "RPC_RequestMythicReroll",
                "RPC_RequestMutation", "RPC_RequestMove", "RPC_BoardChanged", "RPC_BoardSwapped",
                "RPC_RequestKidnap", "RPC_KidnapApplied", "RPC_InjectorApplied", "RPC_PresentationMerge",
                "RPC_PresentationSpawn", "RPC_RequestResonanceUpgrade", "RPC_ResonanceUpgraded"
            };
            for (int i = 0; i < commands.Length; i++)
            {
                var invoker = type.GetMethod(commands[i] + "@Invoker", BindingFlags.Static | BindingFlags.NonPublic);
                var rpc = invoker?.GetCustomAttribute<NetworkRpcWeavedInvokerAttribute>();
                Assert.That(rpc?.Key, Is.EqualTo(i + 1), commands[i]);
            }
        }

        [Test]
        public void DevelopmentFixturesDoNotChangeReleaseWaveStateOrInstanceRpcKeys()
        {
            var type = typeof(BattleWaveStateAuthority);
            const BindingFlags instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            var properties = type.GetProperties(instance).Where(p => p.IsDefined(typeof(NetworkedAttribute), false)).ToArray();
            var commands = type.GetMethods(instance).Where(m => m.IsDefined(typeof(RpcAttribute), false)).ToArray();
            // Baseline of the non-development Android player. Review both builds for protocol changes.
            Assert.That(properties.Length, Is.EqualTo(76));
            Assert.That(commands.Length, Is.EqualTo(19));
            Assert.False(properties.Any(p => p.Name.StartsWith("ForceNextInjector", StringComparison.Ordinal)));
            foreach (var name in new[] { "RPC_RequestTestInjector", "RPC_RequestDevelopmentMythicFixture" })
            {
                Assert.That(type.GetMethod(name, instance), Is.Null);
                var fixture = type.GetMethod(name, BindingFlags.Static | BindingFlags.NonPublic);
                Assert.That(fixture, Is.Not.Null);
                Assert.That(fixture.GetParameters()[0].ParameterType, Is.EqualTo(typeof(NetworkRunner)));
                Assert.That(fixture.GetParameters().Last().ParameterType, Is.EqualTo(typeof(RpcInfo)));
            }
        }

        [TestCase(true, 0, 0, 1, true, true, "None")]
        [TestCase(false, 1, 0, 1, true, true, "None")]
        [TestCase(false, 3, 0, 3, true, true, "None")]
        [TestCase(false, 1, 0, -1, true, true, "PlayerRefs")]
        [TestCase(true, 0, 0, 0, true, true, "PlayerRefs")]
        [TestCase(false, 0, 0, 1, true, true, "LocalSlot")]
        [TestCase(true, 1, 0, 1, true, true, "LocalSlot")]
        [TestCase(true, 0, 0, 1, true, false, "Connection")]
        [TestCase(false, 1, 0, 1, false, true, "Connection")]
        public void AlphaReadyRequiresBothReplicatedPlayersAndCorrectLocalSlot(
            bool host, int local, int first, int second, bool firstConnected, bool secondConnected, string wait)
        {
            PlayerRef Player(int index) => index < 0 ? PlayerRef.None : PlayerRef.FromIndex(index);
            PlayerConnectionState State(bool connected) => connected ? PlayerConnectionState.CONNECTED : PlayerConnectionState.DISCONNECTED;
            var check = typeof(BattleRunnerLifecycle).Assembly.GetType("MyDefense.Battle.Runtime.AlphaBattleSession")
                .GetMethod("PendingPlayers", BindingFlags.Static | BindingFlags.NonPublic);
            var actual = check.Invoke(null, new object[]
                { host, Player(local), Player(first), Player(second), State(firstConnected), State(secondConnected) });
            Assert.That(actual.ToString(), Is.EqualTo(wait));
        }

        [Test]
        public void AlphaEntryRequiresServerRoomAndRequestFormatAndCanonicalPlanet()
        {
            var validate = typeof(BattleRunnerLifecycle).Assembly.GetType("MyDefense.Battle.Runtime.AlphaBattleTicket")
                .GetMethod("ValidIds", BindingFlags.Static | BindingFlags.NonPublic);
            bool Allowed(string map, string room, string request) =>
                (bool)validate.Invoke(null, new object[] { map, room, request });
            string room = "A" + Guid.NewGuid().ToString("N"), request = Guid.NewGuid().ToString("D");
            Assert.True(Allowed("NEPTUNE", room, request));
            Assert.False(Allowed("NEPTUNE", room, Guid.Empty.ToString("D")));
            Assert.False(Allowed("NEPTUNE", room, "bad/../request"));
            Assert.False(Allowed("UNKNOWN", room, request));
            Assert.False(Allowed("NEPTUNE", "MyDefense-Dev", request));
            Assert.False(Allowed("NEPTUNE", null, request));
        }

        [Test]
        public void AlphaGuestClientJoiningFirstUsesSlotTwoAndRejectsUnmatchedIdentity()
        {
            var roster = new BattlePlayerRoster();
            string client = "guest-" + Guid.NewGuid().ToString("N");
            typeof(BattlePlayerRoster).GetMethod("ReserveAlphaSlots", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(roster, new object[] { "host", client });
            Assert.False(roster.CanAddUser("other"));
            Assert.True(roster.TryAdd(PlayerRef.FromIndex(1), client, out var second));
            Assert.That(second.PlayerSlot, Is.EqualTo(2));
            Assert.True(roster.TryAdd(PlayerRef.FromIndex(0), "host", out var first));
            Assert.That(first.PlayerSlot, Is.EqualTo(1));
            Assert.True(roster.Disconnect(second.PlayerRef));
            Assert.False(roster.CanAddUser("other"));
            Assert.True(roster.TryAdd(PlayerRef.FromIndex(3), client, out var reconnected));
            Assert.That(reconnected.PlayerSlot, Is.EqualTo(2));
            typeof(BattlePlayerRoster).GetMethod("BlockAlphaClient", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(roster, null);
            Assert.True(roster.Disconnect(reconnected.PlayerRef));
            Assert.False(roster.CanAddUser(client));
            Assert.False(roster.TryAdd(PlayerRef.FromIndex(4), client, out _));
            Assert.False(roster.CanAddUser("other"));
            roster.Clear();
            Assert.True(roster.CanAddUser("other"));
            Assert.True(roster.CanAddUser(client));
        }

        [TestCase(true, true, false, false, true)]
        [TestCase(false, true, false, false, false)]
        [TestCase(true, false, false, false, false)]
        [TestCase(true, true, true, false, false)]
        [TestCase(true, true, false, true, false)]
        public void AlphaResumeRequiresActiveRegisteredClient(bool registered, bool eligible, bool settled, bool abandoned, bool allowed)
        {
            var check = typeof(BattleRunnerLifecycle).Assembly.GetType("MyDefense.Battle.Runtime.AlphaBattleSession")
                .GetMethod("CanResume", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(check.Invoke(null, new object[] { registered, eligible, settled, abandoned }), Is.EqualTo(allowed));
        }

        [TestCase(true, false, 1L, true)]
        [TestCase(true, true, 1L, false)]
        [TestCase(false, false, 1L, false)]
        [TestCase(true, false, 0L, false)]
        public void AlphaIdleTimeoutOnlyCountsDeployedAliens(bool occupied, bool injector, long id, bool counts)
        {
            var check = typeof(BattleWaveStateAuthority).GetMethod("IsCombatUnit", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(check.Invoke(null, new object[] { occupied, injector, id }), Is.EqualTo(counts));
        }

        [TestCase(120f, 0)]
        [TestCase(30.1f, 0)]
        [TestCase(30f, 30)]
        [TestCase(.1f, 1)]
        [TestCase(0f, 0)]
        public void AlphaIdleWarningOnlyInFinalThirtySeconds(float remaining, int seconds)
        {
            var check = typeof(BattleWaveStateAuthority).GetMethod("NoUnitWarningSeconds", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(check.Invoke(null, new object[] { remaining }), Is.EqualTo(seconds));
        }

        [TestCase("same", "WAITING", 1, true)]
        [TestCase("same", "REGISTERED", 2, true)]
        [TestCase("same", "REGISTERED", 1, false)]
        [TestCase("other", "REGISTERED", 2, false)]
        [TestCase("same", "CANCELLED", 2, false)]
        public void AlphaReadyRequiresExactSessionAndPlayerCount(string room, string status, int players, bool valid)
        {
            var response = new BattleSessionRosterRegisterResponse { battleSessionId = room, status = status, playerCount = players };
            var check = typeof(BattleRunnerLifecycle).Assembly.GetType("MyDefense.Battle.Runtime.AlphaBattleSession")
                .GetMethod("ValidReady", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(check.Invoke(null, new object[] { response, "same" }), Is.EqualTo(valid));
        }

        [TestCase(PageSizes._32Kb, 256, PageSizes._32Kb, 1024)]
        [TestCase(PageSizes._256Kb, 16, PageSizes._256Kb, 128)]
        [TestCase(PageSizes._1Kb, 4096, PageSizes._8Kb, 4096)]
        public void DenseWaveHeapOnlyChangesTheRunnerCopy(PageSizes size, int count, PageSizes expectedSize, int expectedCount)
        {
            var global = NetworkProjectConfigAsset.Global;
            var source = Object.Instantiate(global);
            NetworkProjectConfigAsset copy = null;
            try
            {
                source.Config.Heap.PageShift = size;
                source.Config.Heap.PageCount = count;
                source.Config.Heap.GlobalsSize = 2048;
                var extra = new NetworkPrefabSourceStatic { AssetGuid = NetworkObjectGuid.Parse(Guid.NewGuid().ToString("N")) };
                var extraId = source.Config.PrefabTable.AddSource(extra);
                copy = BattleRunnerLifecycle.CreateCooperativeConfigOverride(source);
                Assert.That(copy, Is.Not.Null);
                Assert.That(copy.Config.Heap, Is.Not.SameAs(source.Config.Heap));
                Assert.That(source.Config.Heap.PageShift, Is.EqualTo(size));
                Assert.That(source.Config.Heap.PageCount, Is.EqualTo(count));
                Assert.That(copy.Config.Heap.PageShift, Is.EqualTo(expectedSize));
                Assert.That(copy.Config.Heap.PageCount, Is.EqualTo(expectedCount));
                Assert.That(copy.Config.Heap.GlobalsSize, Is.EqualTo(2048));
                Assert.That(copy.Config.PrefabTable.GetId(extra.AssetGuid), Is.EqualTo(extraId));
                foreach (var (id, prefab) in global.Config.PrefabTable.GetEntries())
                    Assert.That(copy.Config.PrefabTable.GetId(prefab.AssetGuid), Is.EqualTo(id));
                foreach (var meta in global.BehaviourMeta)
                    Assert.That(copy.Config.GetExecutionOrder(meta.Type), Is.EqualTo(meta.ExecutionOrder));
                Assert.That(copy.Config.AssembliesToWeave, Is.EqualTo(source.Config.AssembliesToWeave));
                Assert.That(NetworkProjectConfigAsset.Global, Is.SameAs(global));
            }
            finally
            {
                Object.DestroyImmediate(copy);
                Object.DestroyImmediate(source);
            }
            Assert.That(NetworkProjectConfigAsset.Global, Is.SameAs(global));
            Assert.That(global.Config.PrefabTable.GetEntries().Any(), Is.True);
        }

        [TestCase(1024)]
        [TestCase(2048)]
        public void ExistingEnoughCapacityUsesOriginalFusionSettings(int pages)
        {
            var source = Object.Instantiate(NetworkProjectConfigAsset.Global);
            try
            {
                source.Config.Heap.PageShift = PageSizes._32Kb;
                source.Config.Heap.PageCount = pages;
                Assert.That(BattleRunnerLifecycle.CreateCooperativeConfigOverride(source), Is.Null);
                Assert.That(source.Config.Heap.PageCount, Is.EqualTo(pages));
            }
            finally { Object.DestroyImmediate(source); }
        }

        [Test]
        public void LifecycleStartsStopped()
        {
            var gameObject = new UnityEngine.GameObject("runner-test");
            try
            {
                var lifecycle = gameObject.AddComponent<BattleRunnerLifecycle>();
                Assert.That(lifecycle.State, Is.EqualTo(BattleRunnerLifecycleState.STOPPED));
                Assert.That(lifecycle.Runner, Is.Null);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(gameObject);
            }
        }

        [Test]
        public void EmptySerializedMapUsesCanonicalFirstPlanet()
        {
            var gameObject = new UnityEngine.GameObject("runner-map-test");
            try
            {
                var lifecycle = gameObject.AddComponent<BattleRunnerLifecycle>();
                Assert.That(lifecycle.MapId, Is.EqualTo(BattleRunnerLifecycle.DefaultMapId));
                Assert.That(lifecycle.MapId, Is.EqualTo("NEPTUNE"));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(gameObject);
            }
        }

        [Test]
        public void EmptySessionNameIsRejectedBeforeRunnerCreation()
        {
            var gameObject = new UnityEngine.GameObject("runner-test");
            try
            {
                var lifecycle = gameObject.AddComponent<BattleRunnerLifecycle>();
                Assert.ThrowsAsync<ArgumentException>(() => lifecycle.StartHostAsync(" "));
                Assert.That(lifecycle.State, Is.EqualTo(BattleRunnerLifecycleState.STOPPED));
                Assert.That(lifecycle.Runner, Is.Null);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(gameObject);
            }
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        [TestCase("MyDefense-Dev", BattleP1ValidationParseState.NotValidation)]
        [TestCase("P1VAL-SUN-W080-0123456789ab", BattleP1ValidationParseState.Valid)]
        [TestCase("P1VAL-NEPTUNE-W001-ABCDEF0123456789", BattleP1ValidationParseState.Valid)]
        [TestCase("p1val-SUN-W080-0123456789ab", BattleP1ValidationParseState.Malformed)]
        [TestCase("P1VAL-PLUTO-W080-0123456789ab", BattleP1ValidationParseState.Malformed)]
        [TestCase("P1VAL-SUN-W000-0123456789ab", BattleP1ValidationParseState.Malformed)]
        [TestCase("P1VAL-SUN-W081-0123456789ab", BattleP1ValidationParseState.Malformed)]
        [TestCase("P1VAL-SUN-W80-0123456789ab", BattleP1ValidationParseState.Malformed)]
        [TestCase("P1VAL-SUN-W+01-0123456789ab", BattleP1ValidationParseState.Malformed)]
        [TestCase(" P1VAL-SUN-W001-0123456789ab", BattleP1ValidationParseState.Malformed)]
        [TestCase("P1VAL-SUN-W080-0123456789a", BattleP1ValidationParseState.Malformed)]
        [TestCase("P1VAL-SUN-W080-0123456789ag", BattleP1ValidationParseState.Malformed)]
        public void P1ValidationProfile_UsesThreeStateFailClosedParser(
            string sessionName,
            BattleP1ValidationParseState expected)
        {
            BattleP1ValidationParseState actual = BattleP1ValidationSessionProfile.Parse(
                sessionName,
                out BattleP1ValidationSessionProfile profile,
                out string reason);

            Assert.That(actual, Is.EqualTo(expected));
            Assert.That(profile, expected == BattleP1ValidationParseState.Valid ? Is.Not.Null : Is.Null);
            Assert.That(reason, expected == BattleP1ValidationParseState.Malformed ? Is.Not.Empty : Is.Empty);
        }

        [Test]
        public void P1ValidationProfile_AcceptsExactlyTheNineCanonicalPlanetIds()
        {
            string[] mapIds =
            {
                "NEPTUNE", "URANUS", "SATURN", "JUPITER", "MARS",
                "EARTH", "VENUS", "MERCURY", "SUN"
            };

            foreach (string mapId in mapIds)
            {
                string sessionName = $"P1VAL-{mapId}-W010-0123456789ab";
                Assert.That(BattleP1ValidationSessionProfile.Parse(
                    sessionName,
                    out BattleP1ValidationSessionProfile profile,
                    out string reason), Is.EqualTo(BattleP1ValidationParseState.Valid), reason);
                Assert.That(profile.MapId, Is.EqualTo(mapId));
                Assert.That(profile.InitialWave, Is.EqualTo(10));
            }
        }

        [Test]
        public void P1ValidationProfile_BindsOnceBeforeRunnerAndOverridesMapImmutably()
        {
            var gameObject = new UnityEngine.GameObject("runner-p1-validation-test");
            try
            {
                var lifecycle = gameObject.AddComponent<BattleRunnerLifecycle>();
                const string sessionName = "P1VAL-SUN-W080-0123456789ab";

                Assert.That(lifecycle.TryPrepareP1ValidationSession(sessionName, true, out string reason), Is.True, reason);
                Assert.That(lifecycle.P1ValidationProfile, Is.Not.Null);
                Assert.That(lifecycle.P1ValidationProfile.InitialWave, Is.EqualTo(80));
                Assert.That(lifecycle.MapId, Is.EqualTo("SUN"));
                Assert.That(lifecycle.TryPrepareP1ValidationSession(sessionName, true, out reason), Is.False);
                Assert.That(reason, Does.Contain("exactly once"));
                Assert.Throws<InvalidOperationException>(() => lifecycle.CreateSessionContext(
                    "balance", "content", "battle", "battle-hash", 0, "EARTH"));
                Assert.That(lifecycle.State, Is.EqualTo(BattleRunnerLifecycleState.STOPPED));
                Assert.That(lifecycle.Runner, Is.Null);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(gameObject);
            }
        }

        [Test]
        public void MalformedOrAutoRoleP1ValidationSession_IsRejectedBeforeRunnerCreation()
        {
            var malformedObject = new UnityEngine.GameObject("runner-p1-malformed-test");
            var autoObject = new UnityEngine.GameObject("runner-p1-auto-test");
            try
            {
                var malformed = malformedObject.AddComponent<BattleRunnerLifecycle>();
                Assert.ThrowsAsync<InvalidOperationException>(() =>
                    malformed.StartHostAsync("P1VAL-SUN-W080-not-hex"));
                Assert.That(malformed.State, Is.EqualTo(BattleRunnerLifecycleState.STOPPED));
                Assert.That(malformed.Runner, Is.Null);

                var auto = autoObject.AddComponent<BattleRunnerLifecycle>();
                Assert.ThrowsAsync<InvalidOperationException>(() =>
                    auto.StartHostOrClientAsync("P1VAL-SUN-W080-0123456789ab", "p1"));
                Assert.That(auto.State, Is.EqualTo(BattleRunnerLifecycleState.STOPPED));
                Assert.That(auto.Runner, Is.Null);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(malformedObject);
                UnityEngine.Object.DestroyImmediate(autoObject);
            }
        }
#endif
    }
}
