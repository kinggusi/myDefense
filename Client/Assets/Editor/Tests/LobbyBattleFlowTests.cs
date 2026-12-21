using System.Linq;
using MyDefense.Auth;
using MyDefense.Battle.Runtime;
using MyDefense.Lobby;
using MyDefense.Shared.Contracts;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using static MyDefense.Lobby.AlphaLobbyContract;

public sealed class LobbyBattleFlowTests
{
    const string Session = "A0123456789abcdef0123456789abcdef";
    const string Id = "01234567-89ab-cdef-0123-456789abcdef";
    const string Map = "NEPTUNE";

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
