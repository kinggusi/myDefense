using System.Linq;
using MyDefense.Auth;
using MyDefense.Battle.Runtime;
using MyDefense.Lobby;
using MyDefense.Shared.Contracts;
using NUnit.Framework;
using SessionState = UnityEditor.SessionState;
using UnityEngine;
using UnityEngine.UI;
using static MyDefense.Lobby.AlphaLobbyContract;

public sealed class LobbyBattleFlowTests
{
    const string Session = "A0123456789abcdef0123456789abcdef";
    const string Id = "01234567-89ab-cdef-0123-456789abcdef";
    const string Map = "NEPTUNE";

    [Test]
    public void EditorStagingPinsGuestAndFusionForTheSessionOnly()
    {
        const string api = "https://staging.example.test/api";
        const string alternate = "https://other.example.test/api";
        var keys = new[] { RuntimeEnvironmentConfig.EditorApiKey, RuntimeEnvironmentConfig.EditorPhotonKey, DevelopmentLoginPolicy.SelectionKey };
        var saved = keys.Select(key => SessionState.GetString(key, "")).ToArray();
        string env = System.Environment.GetEnvironmentVariable("MYDEFENSE_ENV");
        string legacy = System.Environment.GetEnvironmentVariable("MYDEFENSE_LEGACY_LOBBY");
        try
        {
            EditorServerMenu.SelectLocal();
            SessionState.SetString(DevelopmentLoginPolicy.SelectionKey, "jjangash");
            System.Environment.SetEnvironmentVariable("MYDEFENSE_ENV", "local");
            System.Environment.SetEnvironmentVariable("MYDEFENSE_LEGACY_LOBBY", "1");
            var before = RuntimeEnvironmentConfig.ResolveNetworkUrl("http://localhost:8080/api");
            Assert.False(RuntimeEnvironmentConfig.IsEditorStaging);
            Assert.True(NetworkManager.AllowLegacyLobby);
            Assert.False(AlphaBattleAccess.Allows(api));
            string Settings(string url, string id) => "{\"apiBaseUrl\":\"" + url + "\",\"photonAppId\":\"" + id + "\"}";
            EditorServerMenu.ApplyStaging(Settings(api + "/", Id));
            Assert.Throws<System.ArgumentException>(() => EditorServerMenu.ApplyStaging(Settings("http://example.test/api", Id)));
            Assert.Throws<System.ArgumentException>(() => EditorServerMenu.ApplyStaging(Settings(alternate, "invalid")));
            Assert.Throws<System.ArgumentException>(() => EditorServerMenu.ApplyStaging(Settings(alternate, System.Guid.Empty.ToString())));
            Assert.AreEqual("staging", RuntimeEnvironmentConfig.EnvironmentName);
            Assert.AreEqual(api, RuntimeEnvironmentConfig.ResolveNetworkUrl(alternate));
            Assert.False(NetworkManager.AllowLegacyLobby);
            Assert.False(DevelopmentLoginPolicy.IsRequested);
            Assert.True(AlphaBattleAccess.Allows(api));
            Assert.False(AlphaBattleAccess.Allows(alternate));
            Assert.False(AlphaBattleAccess.Allows(RuntimeEnvironmentConfig.DefaultApiBaseUrl));
            var source = new Fusion.Photon.Realtime.FusionAppSettings { AppIdFusion = "original", FixedRegion = "kr" };
            var copy = AlphaBattleAccess.EditorStagingSettings(source);
            Assert.AreNotSame(source, copy);
            Assert.AreEqual("original", source.AppIdFusion);
            Assert.AreEqual(Id, copy.AppIdFusion);
            Assert.AreEqual(source.FixedRegion, copy.FixedRegion);
            EditorServerMenu.SelectLocal();
            Assert.True(before == RuntimeEnvironmentConfig.ResolveNetworkUrl("http://localhost:8080/api"));
            Assert.True(NetworkManager.AllowLegacyLobby);
            Assert.AreEqual("jjangash", DevelopmentLoginPolicy.SelectedAccount);
            Assert.False(AlphaBattleAccess.Allows(api));
        }
        finally
        {
            for (int i = 0; i < keys.Length; i++) SessionState.SetString(keys[i], saved[i]);
            System.Environment.SetEnvironmentVariable("MYDEFENSE_ENV", env);
            System.Environment.SetEnvironmentVariable("MYDEFENSE_LEGACY_LOBBY", legacy);
        }
    }

    [Test] public void AlphaBattleRequiresLocalDevelopmentOrPinnedStagingPlayer()
    {
        const string host = "https://staging.example.test/api";
        const string local = "http://localhost:8080/api";
        Assert.True(AlphaBattleAccess.Evaluate(local, "local", true, null));
        Assert.False(AlphaBattleAccess.Evaluate(local, "dev", false, null));
        Assert.False(AlphaBattleAccess.Evaluate(host, "dev", true, null));
        Assert.False(AlphaBattleAccess.Evaluate(host, "staging", true, null));
        Assert.False(AlphaBattleAccess.Evaluate(host, "production", true, host));
        Assert.True(AlphaBattleAccess.Evaluate(host, "staging", false, host));
        Assert.False(AlphaBattleAccess.Evaluate(local, "staging", true, local));
        Assert.False(AlphaBattleAccess.Evaluate("http://example.test/api", "staging", false, "http://example.test/api"));
        Assert.False(AlphaBattleAccess.Evaluate(host + "/x", "staging", true, host));
        Assert.False(AlphaBattleAccess.Evaluate("https://other.example.test/api", "staging", false, host));
        Assert.False(BattleSessionRosterRegistrar.IsLocalOrDev("staging"));
    }

    [Test] public void PlanetRecordRequiresCorrectUserWaveAndWholeOrderedCatalog()
    {
        var data = new Progress { userId = 6, maxWave = 80, planets = PlanetContentCatalog.CanonicalMapIds
            .Select((map, i) => new Planet { mapId = map, order = i + 1, unlocked = i == 0 }).ToArray() };
        Assert.True(Valid(data, 6));
        Assert.False(Valid(data, 7));
        data.planets[0].bestWave = 81;
        Assert.False(Valid(data, 6));
        data.planets[0].bestWave = 80;
        data.planets[1].mapId = Map;
        Assert.False(Valid(data, 6));
    }

    [TestCase("AUTO", "HOST", "")]
    [TestCase("AUTO", "CLIENT", "")]
    [TestCase("JOIN", "CLIENT", "123456")]
    [TestCase("CREATE", "HOST", "123456")]
    public void MatchRequiresBoundAccountRequestPlanetAndSession(string mode, string role, string code)
    {
        var user = new AuthUser { userId = 41, username = role == "HOST" ? "one" : "two" };
        var request = new Request { requestId = Id, mode = mode, mapId = Map, code = mode == "JOIN" ? code : "" };
        var m = new Match { role = role, code = code, userId = 41, requestId = Id, mapId = Map, status = "MATCHED",
            hostPlayerId = "one", clientPlayerId = "two", battleSessionId = Session };
        Assert.True(Matches(m, request, user));
        m.requestId = "different";
        Assert.False(Matches(m, request, user));
        m.requestId = Id; m.mapId = "URANUS";
        Assert.False(Matches(m, request, user));
        m.mapId = Map; m.battleSessionId = "MyDefense-Dev";
        Assert.False(Matches(m, request, user));
        m.battleSessionId = Session; m.userId++;
        Assert.False(Matches(m, request, user));
        m.userId--; m.clientPlayerId = "";
        Assert.False(Matches(m, request, user));
        m.status = "WAITING";
        Assert.That(Matches(m, request, user), Is.EqualTo(role == "HOST"));
        user.username = "other";
        Assert.False(Matches(m, request, user));
    }

    [Test] public void RecoveryRequiresOwnRegisteredClientSlotAndNeverReopensForfeitedSlot()
    {
        var user = new AuthUser { userId = 41, username = "two" };
        var m = new Match { role = "CLIENT", code = "", userId = 41, requestId = Id, mapId = Map, status = "MATCHED",
            hostPlayerId = "one", clientPlayerId = "two", battleSessionId = Session };
        Assert.AreEqual(Recovery.Cancel, Resolve(m, user));
        m.registered = true;
        Assert.AreEqual(Recovery.Check, Resolve(m, user));
        Assert.AreEqual(Recovery.Result, Resolve(m, user, m, inactive: true));
        m.canReconnect = true;
        Assert.AreEqual(Recovery.Resume, Resolve(m, user));
        Assert.AreEqual(Recovery.Check, Resolve(m, user, new Match { requestId = Id, mapId = Map, battleSessionId = Session + "x" }));
        m.settled = true;
        Assert.AreEqual(Recovery.Result, Resolve(m, user));
        m.clientAbandoned = true;
        Assert.AreEqual(Recovery.Abandoned, Resolve(m, user));
        m.settled = false;
        Assert.AreEqual(Recovery.Abandoned, Resolve(m, user));
        m.role = "HOST";
        Assert.AreEqual(Recovery.Check, Resolve(m, user));
        user.username = "one";
        Assert.AreEqual(Recovery.Host, Resolve(m, user));
        m.canReconnect = false;
        Assert.AreEqual(Recovery.Result, Resolve(m, user, m, inactive: true));
        m.status = "EXPIRED";
        Assert.AreEqual(Recovery.Ended, Resolve(m, user));
    }

    [Test] public void ResumeAndExplicitForfeitAreSeparateActions()
    {
        var root = new GameObject("LobbyTest", typeof(RectTransform), typeof(Canvas));
        try
        {
            var view = new LobbyBattleView(root.GetComponent<Canvas>());
            int resumed = 0, abandoned = 0;
            void Click(string id) => root.GetComponentsInChildren<Button>().Single(b => b.name == id).onClick.Invoke();
            view.Resume("해왕성", () => resumed++, () => abandoned++);
            Click("AlphaAbandon");
            Assert.Zero(abandoned);
            Click("AlphaAbandonBack");
            Click("AlphaResume");
            Assert.AreEqual(1, resumed);
            Assert.Zero(abandoned);
            Click("AlphaAbandon");
            Click("AlphaConfirmAbandon");
            Assert.AreEqual(1, abandoned);
        }
        finally { Object.DestroyImmediate(root); }
    }

    static Receipt Accepted() => new Receipt { battleSessionId = Session, mapId = Map, userId = 41, status = "ACCEPTED",
        result = "VICTORY", finalWave = 80, rewards = new[] { new BattleSettlementReward {
            userId = 41, rewardType = "CHECKPOINT", rewardKey = "MAP:NEPTUNE:CHECKPOINT:10", gold = 100 } } };

    [Test] public void NewPlanetRequiresThisAccountsFinalVictoryAndFreshAdjacentUnlock()
    {
        var r = Accepted();
        var p = new Progress { userId = 41, maxWave = 80, planets = PlanetContentCatalog.CanonicalMapIds
            .Select((map, i) => new Planet { mapId = map, order = i + 1, unlocked = i < 2 }).ToArray() };
        string Unlock() => NewPlanet(r, p, 41, Session, r.mapId);
        Assert.IsNull(Unlock(), "Clearing an already open route must not replay the unlock.");
        r.unlockedMapId = "URANUS";
        Assert.AreEqual("URANUS", Unlock());
        Assert.IsNull(NewPlanet(r, null, 41, Session, Map));
        Assert.IsNull(NewPlanet(r, p, 42, Session, Map));
        Assert.IsNull(NewPlanet(r, p, 41, Session + "x", Map));
        p.userId = 42;
        Assert.IsNull(Unlock());
        p.userId = 41; p.planets[1].unlocked = false;
        Assert.IsNull(Unlock());
        p.planets[1].unlocked = true; r.status = "PENDING";
        Assert.IsNull(Unlock());
        r.status = "ACCEPTED"; r.result = "DEFEAT";
        Assert.IsNull(Unlock());
        r.result = "VICTORY"; r.finalWave = 79;
        Assert.IsNull(Unlock());
        r.finalWave = 80; r.unlockedMapId = "SATURN"; p.planets[2].unlocked = true;
        Assert.IsNull(Unlock());
        r.mapId = "SUN"; r.unlockedMapId = Map; p.planets.Last().unlocked = true;
        Assert.IsNull(Unlock());
    }

    [Test] public void ResultGroupsRealGrantsHidesZeroAmountsAndOnlyRevealsOnExplicitTap()
    {
        var root = new GameObject("LobbyTest", typeof(RectTransform), typeof(Canvas));
        try
        {
            var view = new LobbyBattleView(root.GetComponent<Canvas>());
            var r = Accepted();
            r.unlockedMapId = "URANUS";
            r.rewards[0].universalPiece = 3;
            r.rewards = new[] { r.rewards[0],
                new BattleSettlementReward { userId = 41, rewardKey = "SETTLEMENT:" + Session, rewardType = "SETTLEMENT", gold = 25 },
                new BattleSettlementReward { userId = 41, rewardKey = "MAP:NEPTUNE:FIRST_CLEAR", rewardType = "MAP_FIRST_CLEAR", diamond = 50 } };
            int shown = 0;
            Transform Item(string id) => root.transform.Find("AlphaBattleResultAccepted/SafeArea/Panel/" + id);
            view.Result(r, false, r.unlockedMapId, () => shown++);
            Assert.AreEqual("+125", Item("Amount0").GetComponent<Text>().text);
            Assert.AreEqual("+3", Item("Amount1").GetComponent<Text>().text);
            Assert.AreEqual("+50", Item("Amount2").GetComponent<Text>().text);
            Assert.AreEqual("왹져DNA", Item("Currency1").GetComponent<Text>().text);
            StringAssert.Contains("최초 클리어", Item("RewardSources").GetComponent<Text>().text);
            Assert.IsNotNull(Item("RefreshWarning"));
            Assert.Zero(shown);
            Item("AlphaShowUnlocked").GetComponent<Button>().onClick.Invoke();
            Assert.AreEqual(1, shown);
            Assert.Zero(root.transform.childCount);
            view.Result(Accepted(), true);
            Assert.IsNull(Item("Amount1"));
            Assert.IsNull(Item("Amount2"));
            Assert.IsNull(Item("AlphaShowUnlocked"));
            Assert.IsNull(Item("RefreshWarning"));
            r.rewards = System.Array.Empty<BattleSettlementReward>();
            view.Result(r, true);
            Assert.IsNotNull(Item("NoRewards"));
            Assert.IsNull(Item("Amount0"));
        }
        finally { Object.DestroyImmediate(root); }
    }

    [Test] public void ReceiptNeverDisplaysUnapprovedForeignNegativeOrDuplicateRewards()
    {
        var r = Accepted();
        Assert.True(Approved(r, 41, Session, Map));
        Assert.False(Approved(r, 42, Session, Map));
        Assert.False(Approved(r, 41, Session + "1", Map));
        Assert.False(Approved(r, 41, Session, "EARTH"));
        r.status = "PENDING";
        Assert.False(Approved(r, 41, Session, Map));
        r.status = "REFUNDED";
        Assert.False(Approved(r, 41, Session, Map));
        r.status = "ACCEPTED"; r.rewards[0].userId++;
        Assert.False(Approved(r, 41, Session, Map));
        r.rewards[0].userId--; r.rewards[0].gold = -1;
        Assert.False(Approved(r, 41, Session, Map));
        r.rewards[0].gold = 100; r.rewards = new[] { r.rewards[0], r.rewards[0] };
        Assert.False(Approved(r, 41, Session, Map));
    }

    [Test] public void InviteRequiresSixDigitsAndResultReplacesWaitingDialog()
    {
        var root = new GameObject("LobbyTest", typeof(RectTransform), typeof(Canvas));
        try
        {
            var view = new LobbyBattleView(root.GetComponent<Canvas>());
            string sent = null;
            view.Invite("해왕성", (mode, code) => sent = mode + code);
            var field = root.GetComponentInChildren<InputField>();
            var join = root.GetComponentsInChildren<Button>().Single(b => b.name == "AlphaJoin");
            field.text = "12345"; Assert.False(join.interactable);
            field.text = "123456"; Assert.True(join.interactable);
            join.onClick.Invoke(); Assert.That(sent, Is.EqualTo("JOIN123456"));
            Assert.False(ValidCode("１２３４５６"));
            view.Waiting("해왕성", () => { });
            view.Result(Accepted(), true);
            Assert.IsNull(root.transform.Find("AlphaBattleModal"));
            Assert.AreEqual("+100", root.transform.Find("AlphaBattleResultAccepted/SafeArea/Panel/Amount0").GetComponent<Text>().text);
            root.GetComponentInChildren<Button>().onClick.Invoke();
            Assert.AreEqual(0, root.transform.childCount);
        }
        finally { Object.DestroyImmediate(root); }
    }
}
