using System.Collections;
using System.Reflection;
using MyDefense.Battle.Presentation;
using MyDefense.Battle.Balance.Canonical;
using MyDefense.Shared.Contracts;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace MyDefenseGame.Editor.Tests
{
    public sealed class BattleHudPresentationTests
    {
        private Scene _scene;
        private GameObject _host;
        private BattleHudPresentation _hud;
        private EventSystem _previousEvents;
        private EventSystem _testEvents;
        private const BindingFlags Hidden = BindingFlags.Instance|BindingFlags.NonPublic;

        [SetUp] public void SetUp()
        {
            _scene=EditorSceneManager.NewPreviewScene();
            _previousEvents=EventSystem.current;
            GameObject events=Create("TestEvents",typeof(EventSystem));
            _testEvents=events.GetComponent<EventSystem>();
            // PreviewScene behaviours do not receive the runtime enable callbacks.
            // Register through the real EventSystem lifecycle before selecting it.
            if(!Registered(_testEvents))Invoke(_testEvents,"OnEnable");
            EventSystem.current=_testEvents;
            Assert.That(EventSystem.current,Is.SameAs(_testEvents));
            _host=Create("ActualBattleHudHost");
        }
        [TearDown] public void TearDown()
        {
            if(_hud!=null) Invoke(_hud,"OnDestroy");
            if(_testEvents!=null && Registered(_testEvents))Invoke(_testEvents,"OnDisable");
            if(_scene.IsValid())EditorSceneManager.ClosePreviewScene(_scene);
            // The setter rejects null and EventSystems that are no longer registered.
            if(_previousEvents!=null && Registered(_previousEvents))EventSystem.current=_previousEvents;
        }
        private GameObject Create(string name,params System.Type[] types)
        { var go=new GameObject(name,types); SceneManager.MoveGameObjectToScene(go,_scene); return go; }
        private BattleHudPresentation CreateHud()
        { _hud=_host.AddComponent<BattleHudPresentation>(); _hud.Initialize(null); return _hud; }
        private static object Invoke(object target,string method,params object[] args)
            => target.GetType().GetMethod(method,Hidden).Invoke(target,args);
        private static void Set(object target,string field,object value) => target.GetType().GetField(field,Hidden).SetValue(target,value);
        private static bool GetFlag(object target,string field) => (bool)target.GetType().GetField(field,Hidden).GetValue(target);
        private static bool Registered(EventSystem events)
            => ((IList)typeof(EventSystem).GetField("m_EventSystems",BindingFlags.Static|BindingFlags.NonPublic).GetValue(null)).Contains(events);
        private Transform CanvasRoot()
        { foreach(GameObject root in _scene.GetRootGameObjects())if(root.name=="BattleHudCanvas")return root.transform; return null; }

        private static BattleHudPresentation.DisplayState UnitQuote(int revision = 3) => new()
        {
            SessionId = "match", Match = MatchState.RUNNING, SelectionAlienId = 30,
            SelectionDetail = "메카론 · 신화", SelectionDna = "DNA 없음", SalePlayer = 1, SaleSlot = 3,
            SaleGrade = 4, SaleGold = 400, SaleRevision = revision, Gold = 1500,
            Skill = "확산 미사일", SkillDetail = "재사용 7초", SelectionStats = new Vector3(100, 1, 3.5f),
            MutationSlot = 3, MutationAlienId = 30, MutationInitial = true, MutationPrice = 300, CanMutate = true
        };

        [TestCase(320,640)]
        [TestCase(390,844)]
        [TestCase(844,390)]
        public void InspectingASealedUnitCannotSpendAndClosesWhenItsSlotIsCleared(int width, int height)
        {
            var hud = CreateHud();
            hud.ApplyLayoutForScreen(width,height,new Rect(0,0,width,height),null);
            var state = UnitQuote();
            state.SelectionLocked = true;
            state.SelectionDna = "독성 DNA";
            state.MutationAlienId = 29; // The bottom drawer can have another unlocked target.
            hud.Render(state);
            var canvas = CanvasRoot();
            Assert.IsNull(canvas.Find("InspectSelection"));
            var details = canvas.Find("UnitCard/Details");
            Assert.True(details.gameObject.activeInHierarchy);
            Assert.That(details.Find("Effect").GetComponent<Text>().text, Does.Contain("봉인").And.Contain("효과 미적용"));
            Assert.AreEqual("100", details.Find("Value0").GetComponent<Text>().text);
            Assert.AreEqual("메카론", details.Find("UnitName").GetComponent<Text>().text);
            Assert.That(details.Find("Mutation/Lock").gameObject.activeSelf);
            Assert.False(details.Find("Mutation").GetComponent<Button>().interactable);
            Assert.False(canvas.Find("UnitUpgradeDrawer").gameObject.activeSelf);
            foreach (long id in new long[] { 45, 46 })
            {
                state.SelectionAlienId = id;
                state.SelectionDetail = $"미스틱 {id} · 신화";
                hud.Render(state);
                var well = canvas.Find("TacticalFrame/SelectedUnit/PortraitWell");
                Assert.True(well.gameObject.activeSelf);
                Assert.That(well.Find("ReserveNumber").GetComponent<Text>().text, Is.EqualTo(id.ToString()));
                Assert.False(well.Find("Portrait").GetComponent<Image>().enabled);
                Assert.That(details.Find("Effect").GetComponent<Text>().text, Does.Contain("봉인"));
            }
            hud.Render(new BattleHudPresentation.DisplayState());
            Assert.False(canvas.Find("UnitCard").gameObject.activeSelf);
        }

        [TestCase(320,640)]
        [TestCase(390,844)]
        [TestCase(844,390)]
        public void UnitSaleRequiresTheSameQuoteTwiceInTheInspector(int width,int height)
        {
            var hud = CreateHud();
            hud.ApplyLayoutForScreen(width,height,new Rect(0,0,width,height),null);
            hud.Render(UnitQuote());
            var canvas = CanvasRoot();
            var card = canvas.Find("UnitCard");
            var sell = card.Find("SellUnit").GetComponent<Button>();
            var label = sell.GetComponentInChildren<Text>();
            Assert.IsNull(card.Find("Quick"));
            Assert.True(card.Find("Details").gameObject.activeInHierarchy);
            Assert.AreEqual("판매",label.text);
            sell.onClick.Invoke();
            Assert.AreEqual("+400 G",label.text);
            hud.Render(UnitQuote(4));
            Assert.AreEqual("판매",label.text);
            sell.onClick.Invoke();
            hud.Render(UnitQuote(4));
            Assert.AreEqual("+400 G",label.text);
            card.Find("Details/Close").GetComponent<Button>().onClick.Invoke();
            Assert.False(card.gameObject.activeSelf);
            hud.Render(new BattleHudPresentation.DisplayState());
            hud.Render(UnitQuote(4));
            Assert.True(card.Find("Details").gameObject.activeInHierarchy);
            Assert.AreEqual("판매",label.text);
            sell.onClick.Invoke();
            sell.onClick.Invoke();
            Assert.False(card.gameObject.activeSelf);
            var spectator = UnitQuote();
            spectator.IsSpectating = true;
            hud.Render(spectator);
            Assert.False(sell.gameObject.activeInHierarchy);
            Assert.False(spectator.CanSell);
            var pending = UnitQuote();
            pending.ChoiceActive = true;
            Assert.False(pending.CanSell);
            var otherSlot = UnitQuote();
            otherSlot.SaleSlot = 1;
            Assert.False(UnitQuote().SameSale(otherSlot));
            Assert.False(otherSlot.CanMutateUnit);
        }

        [TestCase(320,640)]
        [TestCase(390,844)]
        [TestCase(844,390)]
        [TestCase(1170,2532)]
        public void UnitCardStacksInfoAndKeepsBothActionsOnTheSameRow(int width,int height)
        {
            var hud = CreateHud();
            hud.ApplyLayoutForScreen(width,height,new Rect(0,0,width,height),null);
            var canvas = CanvasRoot();
            var card = (RectTransform)canvas.Find("UnitCard");
            var details = card.Find("Details");
            var sale = (RectTransform)card.Find("SellUnit");
            var mutation = (RectTransform)details.Find("Mutation");
            var area = hud.Layout.World;
            for(int i=0; i<24; ++i)
            {
                var state=UnitQuote();
                state.MutationSlot=state.SaleSlot=i;
                state.SelectionBounds=new Rect(area.x+area.width*(i%6)/6f,
                    area.y+area.height*(i/6)*.10f,area.width/6f,area.height*.10f);
                hud.Render(state);
                Assert.True(details.gameObject.activeInHierarchy);
                Assert.That(card.anchoredPosition.x,Is.GreaterThanOrEqualTo(area.xMin));
                Assert.That(card.anchoredPosition.x+card.rect.width*card.localScale.x,Is.LessThanOrEqualTo(area.xMax+.1f));
                Assert.That(card.anchoredPosition.y,Is.GreaterThanOrEqualTo(area.yMin));
                Assert.That(card.anchoredPosition.y+card.rect.height*card.localScale.y,Is.LessThanOrEqualTo(area.yMax+.1f));
                Assert.AreEqual(sale.anchoredPosition.y,mutation.anchoredPosition.y);
                Assert.Less(sale.anchoredPosition.x+sale.rect.width,mutation.anchoredPosition.x);
                Assert.Greater(((RectTransform)details.Find("Skill")).anchoredPosition.y,((RectTransform)details.Find("Dna")).anchoredPosition.y);
                Assert.Greater(((RectTransform)details.Find("Dna")).anchoredPosition.y,mutation.anchoredPosition.y);
                Assert.True(BattleHudPresentation.BlocksWorldInput(card.anchoredPosition + card.rect.size*card.localScale.x*.5f));
            }
        }

        [Test]
        public void PendingUnitMutationKeepsTheSameQuoteDisabledUntilReplyOrTimeout()
        {
            var hud = CreateHud();
            var sent = UnitQuote();
            hud.Render(sent);
            var card = CanvasRoot().Find("UnitCard");
            var button = card.Find("Details/Mutation").GetComponent<Button>();
            var unchanged = UnitQuote();
            unchanged.HoldPendingMutation(sent);
            hud.Render(unchanged);
            Assert.False(button.interactable);
            Assert.False(unchanged.CanMutateUnit);
            Assert.False(unchanged.MatchesMutation(sent));
            var retry = UnitQuote();
            retry.HoldPendingMutation(null);
            hud.Render(retry);
            Assert.True(button.interactable);
            var next = UnitQuote();
            next.MutationPrice = 600;
            next.MutationInitial = false;
            next.HoldPendingMutation(sent);
            Assert.True(next.CanMutateUnit);
            var other = UnitQuote();
            other.MutationSlot = other.SaleSlot = 9;
            other.HoldPendingMutation(sent);
            Assert.True(other.CanMutateUnit);
        }

        [Test]
        public void UnitMutationSingleTapRejectsHeldStaleTargetsAndUnaffordableRerolls()
        {
            var hud=CreateHud();
            hud.Render(UnitQuote());
            var card=CanvasRoot().Find("UnitCard");
            var action=card.Find("Details/Mutation").GetComponent<Button>();
            int clicks=0;
            action.onClick.AddListener(()=>clicks++);
            var tap=new PointerEventData(_testEvents){pointerId=2};
            action.OnPointerDown(tap);
            hud.Render(UnitQuote(4));
            action.OnPointerUp(tap); action.OnPointerClick(tap);
            Assert.Zero(clicks);
            action.OnPointerDown(tap);action.OnPointerUp(tap);action.OnPointerClick(tap);
            Assert.AreEqual(1,clicks);
            var roll=UnitQuote(5);
            roll.MutationPrice=1200;roll.MutationInitial=false;roll.Gold=600;
            hud.Render(roll);
            Assert.False(action.interactable);
            Assert.AreEqual("재변이",action.transform.Find("Action").GetComponent<Text>().text);
            Assert.AreEqual("1,200",action.transform.Find("Cost").GetComponent<Text>().text);
            roll.Gold=1300;roll.MutationSlot=7;
            hud.Render(roll);
            Assert.False(action.interactable);
            roll.MutationSlot=3;roll.SaleGrade=0;
            hud.Render(roll);
            Assert.False(action.interactable);
            Assert.AreEqual("신화 전용",action.transform.Find("Action").GetComponent<Text>().text);
        }

        [Test]
        public void SelectionOpensDetailsWithoutExtraInputAndSwitchesOnTheFirstRender()
        {
            var hud = CreateHud();
            var card = CanvasRoot().Find("UnitCard");
            var details = card.Find("Details");
            Assert.IsNull(card.Find("Quick"));
            hud.Render(UnitQuote());
            Assert.True(details.gameObject.activeInHierarchy);
            Assert.AreEqual("메카론", details.Find("UnitName").GetComponent<Text>().text);
            Assert.True(card.Find("SellUnit").gameObject.activeInHierarchy);
            Assert.True(details.Find("Mutation").gameObject.activeInHierarchy);
            var other = UnitQuote();
            other.SaleSlot = 4;
            other.SelectionAlienId = 29;
            other.SelectionDetail = "디아드 · 신화";
            hud.Render(other);
            Assert.True(details.gameObject.activeInHierarchy);
            Assert.AreEqual("디아드", details.Find("UnitName").GetComponent<Text>().text);
            hud.Render(other);
            Assert.True(card.gameObject.activeInHierarchy);
            hud.Render(new BattleHudPresentation.DisplayState());
            Assert.False(card.gameObject.activeSelf);
        }

        [Test]
        public void ReserveNumbersDoNotReplaceTheNextMutationPortrait()
        {
            var hud = CreateHud();
            hud.ApplyLayoutForScreen(320,640,new Rect(0,0,320,640),null);
            BattleHudPresentation.DisplayState State(long alien) => new()
            {
                SessionId = "reserved", MutationAlienId = alien, MutationSlot = 4, MutationLocked = true
            };
            hud.Render(State(45));
            Invoke(hud, "ToggleDrawer", true);
            var drawer = CanvasRoot().Find("UnitUpgradeDrawer");
            var well = drawer.Find("ReserveWell");
            var portrait = drawer.Find("UnitPortrait").GetComponent<Image>();
            foreach (long id in new long[]{45,46,29,45,32})
            {
                hud.Render(State(id));
                bool reserve = id == 45 || id == 46;
                Assert.AreEqual(reserve,well.gameObject.activeInHierarchy);
                Assert.AreEqual(reserve ? id.ToString() : "",well.Find("ReserveNumber").GetComponent<Text>().text);
                Assert.AreEqual(!reserve,portrait.enabled);
                Assert.False(drawer.Find("MutationAction").GetComponent<Button>().interactable);
            }
        }

        [Test]
        public void ChangingMutationTargetOrUpgradePriceInvalidatesTheDisplayedPurchase()
        {
            BattleHudPresentation.DisplayState State() => new()
            {
                SessionId = "test", MutationAlienId = 29, MutationType = "NONE", CanMutate = true,
                MutationSlot = 3, MutationPrice = 300, CanNormalResonance = true, NormalPrice = 400,
                CanMythicResonance = true, MythicPrice = 800
            };
            var shown = State();
            var current = State();
            Assert.True(current.MatchesMutation(shown));
            current.MutationSlot++;
            Assert.False(current.MatchesMutation(shown));
            current = State(); current.MutationPrice++;
            Assert.False(current.MatchesMutation(shown));
            current = State(); current.MutationLocked = true;
            Assert.False(current.MatchesMutation(shown));
            current = State(); current.NormalLevel++;
            Assert.False(current.MatchesUpgrade(shown,CanonicalResonanceTrack.NORMAL));
            Assert.True(current.MatchesUpgrade(shown,CanonicalResonanceTrack.MYTHIC));
            current.MythicPrice++;
            Assert.False(current.MatchesUpgrade(shown,CanonicalResonanceTrack.MYTHIC));
            current = State(); current.SessionId = "another";
            Assert.False(current.MatchesUpgrade(shown,CanonicalResonanceTrack.NORMAL));
            Assert.False(current.MatchesMutation(shown));
        }

        [TestCase("MutationAction")]
        [TestCase("NormalResonance")]
        [TestCase("MythicResonance")]
        public void ASecondTouchCannotRetargetAHeldDrawerPurchase(string key)
        {
            BattleHudPresentation.DisplayState Offer(int revision) => new()
            {
                SessionId = "active", MutationAlienId = 29, MutationSlot = 3 + revision,
                CanMutate = true, MutationPrice = 300, CanNormalResonance = true,
                NormalPrice = 400 + revision, CanMythicResonance = true, MythicLevel = revision
            };
            var hud = CreateHud();
            hud.Render(Offer(0));
            Invoke(hud, "ToggleDrawer", key == "MutationAction");
            var button = CanvasRoot().Find("UnitUpgradeDrawer/" + key).GetComponent<Button>();
            int clicks = 0;
            button.onClick.AddListener(() => clicks++);
            var touch = new PointerEventData(_testEvents) { pointerId = 3 };
            void Release()
            {
                button.OnPointerUp(touch);
                button.OnPointerClick(touch);
            }
            button.OnPointerDown(touch);
            hud.Render(Offer(1));
            hud.Render(Offer(0)); // Switching back must not revive a cancelled press.
            Release();
            Assert.That(clicks, Is.Zero);
            button.OnPointerDown(touch);
            hud.Render(Offer(0));
            Release();
            Assert.That(clicks, Is.EqualTo(1));
        }

        [TestCase(MatchState.CLEARED)]
        [TestCase(MatchState.FAILED)]
        public void WaveAndBossSignalsUseTheSelectionStripAndOnlyResultsUseTheField(MatchState result)
        {
            var hud = CreateHud();
            hud.ApplyLayoutForScreen(390,844,new Rect(0,28,390,790),null);
            var state = new BattleHudPresentation.DisplayState { SessionId="planet", Wave=1, Match=MatchState.RUNNING };
            var signal = (RectTransform)CanvasRoot().Find("WaveSignal");
            void AssertStrip()
            {
                Assert.True(signal.gameObject.activeSelf);
                Assert.AreEqual(hud.Layout.Selection.center, signal.anchoredPosition);
                Assert.LessOrEqual(signal.rect.width, hud.Layout.Selection.width);
                Assert.LessOrEqual(signal.rect.height, hud.Layout.Selection.height);
                Assert.False(signal.GetComponent<CanvasGroup>().blocksRaycasts);
                foreach (var graphic in signal.GetComponentsInChildren<Graphic>())
                    Assert.False(graphic.raycastTarget);
            }
            hud.Render(state);
            AssertStrip();
            state.Wave = 79;
            hud.Render(state);
            AssertStrip();
            state.Wave = 80;
            state.BossActive = true;
            hud.Render(state);
            Assert.That(signal.Find("Message").GetComponent<Text>().text, Does.Contain("보스"));
            AssertStrip();
            hud.ApplyLayoutForScreen(844,390,new Rect(32,12,790,374),null);
            AssertStrip();
            state.Match = result;
            hud.Render(state);
            Assert.True(signal.gameObject.activeSelf);
            Assert.AreEqual(hud.Layout.World.center, signal.anchoredPosition);
            hud.ApplyLayoutForScreen(320,640,new Rect(0,0,320,640),null);
            Assert.AreEqual(hud.Layout.World.center, signal.anchoredPosition);
        }

        [TestCase(320,640)]
        [TestCase(390,844)]
        [TestCase(844,390)]
        public void SharedBossGaugeNeedsLiveHpAndLeavesRoomForTheTimer(int width, int height)
        {
            var hud = CreateHud();
            hud.ApplyLayoutForScreen(width,height,new Rect(0,0,width,height),null);
            var state = new BattleHudPresentation.DisplayState
                { SessionId="boss", Wave=80, Match=MatchState.RUNNING, BossActive=true, Status="BOSS 100% · 30초" };
            var header = CanvasRoot().Find("MissionHeader");
            var meter = header.Find("BossHealth").GetComponent<BattleHudMeter>();
            var time = (RectTransform)header.Find("BattleStatus");
            hud.Render(state);
            Assert.False(meter.gameObject.activeSelf);
            state.BossHpPercent = 100;
            hud.Render(state);
            Assert.True(meter.gameObject.activeSelf);
            Assert.False(meter.raycastTarget);
            Assert.AreEqual(1f,meter.Fraction);
            Assert.LessOrEqual(meter.rectTransform.anchoredPosition.y + meter.rectTransform.rect.height,
                time.anchoredPosition.y + .01f);
            state.BossHpPercent = 17;
            hud.Render(state);
            Assert.That(meter.Fraction,Is.EqualTo(.17f).Within(.001f));
            state.BossActive = false;
            hud.Render(state);
            Assert.False(meter.gameObject.activeSelf);
            Invoke(hud,"ToggleDrawer",false);
            state.BossActive = true;
            state.Match = MatchState.CLEARED;
            hud.Render(state);
            Assert.False(meter.gameObject.activeSelf);
            Assert.False(CanvasRoot().Find("UnitUpgradeDrawer").gameObject.activeSelf);
            Assert.True(CanvasRoot().Find("WaveSignal").gameObject.activeSelf);
            state.SelectionAlienId = 30;
            state.SelectionDetail = "메카론";
            hud.Render(state);
            Assert.False(CanvasRoot().Find("UnitCard").gameObject.activeSelf);
            Invoke(hud,"ToggleDrawer",true);
            Assert.False(CanvasRoot().Find("UnitCard").gameObject.activeSelf);
            Assert.False(CanvasRoot().Find("UnitUpgradeDrawer").gameObject.activeSelf);
        }

        [TestCase("selection")]
        [TestCase("notice")]
        [TestCase("drawer")]
        [TestCase("augment")]
        public void BusySelectionStripDismissesAndNeverReplaysBossSignal(string owner)
        {
            var hud = CreateHud();
            var state = new BattleHudPresentation.DisplayState { SessionId="planet", Wave=79, Match=MatchState.RUNNING };
            var signal = CanvasRoot().Find("WaveSignal").gameObject;
            hud.Render(state);
            state.Wave = 80;
            state.BossActive = true;
            hud.Render(state);
            Assert.True(signal.activeSelf);
            if (owner == "drawer") Invoke(hud, "ToggleDrawer", true);
            else
            {
                if (owner == "selection") state.SelectionDetail = "디아드";
                if (owner == "notice") state.SelectionAction = "요청 처리 중";
                if (owner == "augment") state.ChoiceActive = true;
                hud.Render(state);
            }
            Assert.False(signal.activeSelf);
            if (owner == "drawer") Invoke(hud, "ToggleDrawer", true);
            state.SelectionDetail = state.SelectionAction = "";
            state.ChoiceActive = false;
            hud.Render(state);
            Assert.False(signal.activeSelf);
        }

        [Test]
        public void WaveSignalsAreNonBlockingAndSkipRecoveredWaves()
        {
            var hud = CreateHud();
            var state = new BattleHudPresentation.DisplayState { SessionId="first", Wave=1, Match=MatchState.RUNNING };
            hud.Render(state);
            var signal = CanvasRoot().Find("WaveSignal");
            var label = signal.Find("Message").GetComponent<Text>();
            Assert.True(signal.gameObject.activeSelf);
            Assert.False(signal.GetComponent<CanvasGroup>().blocksRaycasts);
            Assert.That(label.text, Does.Contain("전투 시작"));
            state.SessionId="rejoin"; state.Wave=19;
            hud.Render(state);
            Assert.False(signal.gameObject.activeSelf);
            state.BossActive=true; state.Wave=20; hud.Render(state);
            Assert.That(label.text,Does.Contain("보스"));
            state.Match=MatchState.CLEARED; hud.Render(state);
            Assert.That(label.text,Does.Contain("클리어"));
        }

        [TestCase(320,640)]
        [TestCase(360,740)]
        [TestCase(390,844)]
        [TestCase(844,390)]
        public void SelectionShowsDnaWithoutTakingPointerInputAndClearsOnDeselect(int width, int height)
        {
            var hud = CreateHud();
            hud.ApplyLayoutForScreen(width, height, new Rect(0, 0, width, height), null);
            var state = new BattleHudPresentation.DisplayState
            {
                SelectionAlienId = 1, SelectionDetail = "버블리 · 레전더리", SelectionDna = "비만 DNA",
                SelectionSpec = new CanonicalMutationSpec("OBESE",true,true,true,1,1,1,.83f,1.12f,1),
                SelectionAction = BattleBoardInteractionPresentation.MergeHint(3, 1, 2)
            };
            hud.Render(state);
            var card = CanvasRoot().Find("TacticalFrame/SelectedUnit");
            Assert.That(card.gameObject.activeSelf, Is.True);
            Assert.That(card.Find("SelectedDna").GetComponent<Text>().text, Is.EqualTo(state.SelectionDna));
            Assert.That(card.Find("SelectionAction").GetComponent<Text>().text, Is.EqualTo(state.SelectionAction));
            foreach (var graphic in card.GetComponentsInChildren<Graphic>(true))
                Assert.That(graphic.raycastTarget, Is.False);
            var dna = (RectTransform)card.Find("SelectedDna");
            var hint = (RectTransform)card.Find("SelectionAction");
            var effect = (RectTransform)card.Find("SelectedEffects");
            var detail = (RectTransform)card.Find("SelectedUnitDetail");
            Assert.That(effect.GetComponent<Text>().text, Does.Contain("+12%").And.Contain("-17%"));
            Assert.That(card.GetComponent<RawImage>().texture.name, Is.EqualTo("HudDnaPanel"));
            Assert.That(dna.anchoredPosition.x + dna.rect.width, Is.LessThanOrEqualTo(effect.anchoredPosition.x));
            Assert.That(effect.anchoredPosition.y + effect.rect.height, Is.LessThan(hint.anchoredPosition.y));
            Assert.That(detail.anchoredPosition.x + detail.rect.width, Is.LessThan(hint.anchoredPosition.x));
            Assert.That(hud.Layout.Selection.Overlaps(hud.Layout.World), Is.False);
            Assert.That(hud.Layout.Selection.Overlaps(hud.Layout.Footer), Is.False);
            var arrow = card.Find("MergeIcon").GetComponent<RawImage>();
            Assert.That(arrow.enabled, Is.False);
            state.SelectionAction = BattleBoardInteractionPresentation.MergeHint(3, 12, 6);
            hud.Render(state);
            Assert.That(arrow.enabled, Is.True);
            Assert.That(arrow.texture.name, Is.EqualTo("HudMerge"));
            Assert.That(arrow.rectTransform.anchoredPosition.x, Is.GreaterThan(detail.anchoredPosition.x + detail.rect.width));
            var portrait = card.Find("PortraitWell/Portrait").GetComponent<Image>();
            var original = portrait.sprite;
            Assert.NotNull(original);
            Assert.True(portrait.preserveAspect);
            hud.Render(state);
            Assert.AreSame(original, portrait.sprite);
            state.SelectionAlienId = 31;
            hud.Render(state);
            Assert.That(portrait.sprite.texture.name, Is.EqualTo("AugmentPortraits"));
            Rect formation = portrait.sprite.rect;
            state.SelectionAlienId = 32;
            hud.Render(state);
            Assert.AreNotEqual(formation, portrait.sprite.rect);
            var reserve = card.Find("PortraitWell/ReserveNumber").GetComponent<Text>();
            foreach (long id in new long[]{45, 46})
            {
                state.SelectionAlienId = id;
                hud.Render(state);
                Assert.That(reserve.text, Is.EqualTo(id.ToString()));
                Assert.True(reserve.transform.parent.gameObject.activeSelf);
                Assert.False(portrait.enabled);
                Assert.False(reserve.raycastTarget);
            }
            state.SelectionAlienId = 30;
            hud.Render(state);
            Assert.True(portrait.enabled);
            Assert.That(reserve.text, Is.Empty);
            state.SelectionAlienId = 0;
            hud.Render(state);
            Assert.IsNull(portrait.sprite);
            Assert.False(portrait.transform.parent.gameObject.activeSelf);
            var notice = new BattleHudPresentation.DisplayState { SelectionAction = "신화 정보 수신 중" };
            hud.Render(notice);
            Assert.That(arrow.enabled, Is.False);
            Assert.That(hint.anchoredPosition.x, Is.EqualTo(detail.anchoredPosition.x));
            Assert.That(hint.GetComponent<Text>().alignment, Is.EqualTo(TextAnchor.MiddleCenter));
            hud.Render(state);
            Assert.That(detail.anchoredPosition.x + detail.rect.width, Is.LessThan(hint.anchoredPosition.x));
            state.ChoiceActive = true;
            hud.Render(state);
            Assert.That(card.gameObject.activeSelf, Is.False);
            hud.Render(new BattleHudPresentation.DisplayState());
            Assert.That(card.gameObject.activeSelf, Is.False);
            Assert.That(card.Find("SelectedDna").GetComponent<Text>().text, Is.Empty);
            Assert.That(effect.GetComponent<Text>().text, Is.Empty);
        }

        [TestCase(390,844,0,45.76f)]
        [TestCase(390,844,47,53f)]
        [TestCase(320,640,0,22.84f)]
        [TestCase(844,390,0,4.875f)]
        public void ConsoleUsesSparePortraitHeightWithoutAddingTheSafeInsetTwice(int width,int height,int bottom,float expected)
        {
            var layout=BattleHudLayout.Calculate(width,height,new Rect(0,bottom,width,height-bottom));
            Assert.That(layout.Footer.yMin,Is.EqualTo(expected).Within(.02f));
            Assert.That(layout.World.yMin,Is.GreaterThan(layout.Footer.yMax));
            Assert.That(layout.BlocksWorld(new Vector2(width/2f,layout.Footer.yMin-1),false,false),Is.True);
        }

        [TestCase(800,960,0,28,800,900)]
        [TestCase(960,540,28,10,904,510)]
        [TestCase(1080,1920,0,60,1080,1800)]
        [TestCase(390,844,0,47,390,763)]
        [TestCase(320,640,0,20,320,600)]
        [TestCase(844,390,44,15,756,365)]
        public void SupportedSafeAreasKeepWorldPanelsAndThreeChoicesInsideVisibleScreen(int w,int h,int x,int y,int sw,int sh)
        {
            var safe=new Rect(x,y,sw,sh); BattleHudLayout layout=BattleHudLayout.Calculate(w,h,safe);
            Assert.That(safe.Contains(layout.Header.min),Is.True); Assert.That(safe.Contains(layout.Header.max-Vector2.one*.01f),Is.True);
            Assert.That(safe.Contains(layout.Footer.min),Is.True); Assert.That(layout.Header.Overlaps(layout.Footer),Is.False);
            Assert.That(layout.World.Overlaps(layout.Header),Is.False); Assert.That(layout.World.Overlaps(layout.Footer),Is.False);
            Assert.That(layout.World.height,Is.GreaterThan(h*.4f));
            Assert.That(safe.Contains(layout.Modal.min),Is.True); Assert.That(safe.Contains(layout.Modal.max-Vector2.one*.01f),Is.True);
            var hud=CreateHud(); hud.ApplyLayoutForScreen(w,h,safe,null);
            hud.Render(new BattleHudPresentation.DisplayState { ChoiceActive=true,CanChoose=true });
            RectTransform modal=CanvasRoot().Find("MythicChoiceModal") as RectTransform;
            Transform header=CanvasRoot().Find("MissionHeader");
            RectTransform status=header.Find("BattleStatus") as RectTransform;
            RectTransform card=header.Find("LocalPlayer") as RectTransform;
            RectTransform wave=header.Find("Wave") as RectTransform;
            Assert.That(status.anchoredPosition.x,Is.GreaterThan(card.anchoredPosition.x+card.sizeDelta.x));
            Assert.That(wave.anchoredPosition.y,Is.GreaterThan(status.anchoredPosition.y+status.sizeDelta.y));
            RectTransform previous=null;
            for(int i=0;i<3;i++)
            {
                var choice=modal.Find("Choice"+i) as RectTransform;
                Rect rect=new(choice.anchoredPosition,choice.sizeDelta);
                Assert.That(rect.xMin,Is.GreaterThanOrEqualTo(0)); Assert.That(rect.xMax,Is.LessThanOrEqualTo(modal.sizeDelta.x));
                Assert.That(rect.yMin,Is.GreaterThanOrEqualTo(0)); Assert.That(rect.yMax,Is.LessThanOrEqualTo(modal.sizeDelta.y));
                if(previous!=null)Assert.That(rect.xMin,Is.GreaterThan(previous.anchoredPosition.x+previous.sizeDelta.x));
                previous=choice;
            }
        }

        private static BattleHudPresentation.DisplayState Reveal(long first, long second, long third)
        {
            var state = new BattleHudPresentation.DisplayState
            {
                ChoiceActive = true, CanChoose = true, ChoiceSlot = 8,
                ChoiceSeconds = 7, ChoiceDuration = 10, Gold = 100
            };
            state.ChoiceIds[0] = first;
            state.ChoiceIds[1] = second;
            state.ChoiceIds[2] = third;
            state.SetReroll(true, 1, 1, 100);
            return state;
        }

        [TestCase(320,640)]
        [TestCase(390,844)]
        [TestCase(844,390)]
        public void AllLockedChoicesOnlyHighlightAnAvailableFreeReroll(int width, int height)
        {
            var hud = CreateHud();
            hud.ApplyLayoutForScreen(width,height,new Rect(0,0,width,height),null);
            var state = Reveal(31,32,36);
            var hint = CanvasRoot().Find("MythicChoiceModal/Hint").GetComponent<Text>();
            state.ChoiceMutationLocked[0] = state.ChoiceMutationLocked[1] = true;
            hud.Render(state);
            Assert.AreEqual(state.ChoiceHint,hint.text);
            state.ChoiceMutationLocked[2] = true;
            hud.Render(state);
            Assert.That(hint.text, Does.Contain("무료 리롤").And.Contain("1번"));
            using var layout = new TextGenerator();
            layout.Populate(hint.text,hint.GetGenerationSettings(hint.rectTransform.rect.size));
            Assert.AreEqual(1,layout.lineCount);
            Assert.GreaterOrEqual(layout.characterCountVisible,hint.text.Length);
            state.SetReroll(true,0,1,100);
            hud.Render(state);
            Assert.AreEqual(state.ChoiceHint,hint.text);
            state.SetReroll(false,1,1,100);
            Assert.AreEqual(state.ChoiceHint,state.ActiveChoiceHint);
            state.SetReroll(true,1,1,100);
            state.ChoiceSeconds = 0;
            Assert.AreEqual(state.ChoiceHint,state.ActiveChoiceHint);
            state.ChoiceSeconds = 4;
            state.CanChoose = false;
            state.ChoiceHint = "선택 요청을 처리하고 있어요";
            Assert.AreEqual(state.ChoiceHint,state.ActiveChoiceHint);
        }

        [TestCase(320,640)]
        [TestCase(390,844)]
        [TestCase(844,390)]
        public void AugmentShowsMutationLocksAndDiscardsHeldTapsAndPortraitsOnReroll(int width,int height)
        {
            var hud = CreateHud();
            hud.ApplyLayoutForScreen(width,height,new Rect(0,0,width,height),null);
            var first = Reveal(38,31,32);
            first.ChoiceMutationLocked[0] = true;
            hud.Render(first);
            var modal = CanvasRoot().Find("MythicChoiceModal");
            Text Read(string path) => modal.Find(path).GetComponent<Text>();
            var portrait = (RectTransform)modal.Find("Choice0/Portrait");
            var cardRect = (RectTransform)portrait.parent;
            Assert.That(portrait.rect.width, Is.EqualTo(portrait.rect.height).Within(.01f));
            Assert.That(portrait.anchoredPosition.x + portrait.rect.width / 2,
                Is.EqualTo(cardRect.rect.width / 2).Within(.01f));
            var track = modal.Find("CountdownTrack").GetComponent<BattleHudMeter>();
            using (var vertices = new VertexHelper())
            {
                typeof(BattleHudMeter).GetMethod("OnPopulateMesh", Hidden, null,
                    new[]{ typeof(VertexHelper) }, null).Invoke(track, new object[]{vertices});
                Assert.Greater(vertices.currentVertCount, 0);
                var vertex = UIVertex.simpleVert;
                for (int i = 0; i < vertices.currentVertCount; i++)
                {
                    vertices.PopulateUIVertex(ref vertex, i);
                    Assert.That(vertex.position.x, Is.InRange(track.rectTransform.rect.xMin, track.rectTransform.rect.xMax));
                }
            }
            Assert.That(Read("Title").text, Is.EqualTo("미스틱 증강"));
            Assert.That(Read("Hint").text, Does.Contain("1번"));
            Assert.That(Read("Countdown").text, Is.EqualTo("7초"));
            Assert.That(modal.Find("CountdownTrack").GetComponent<BattleHudMeter>().Fraction, Is.EqualTo(.7f));
            Assert.That(Read("Choice0/Name").text, Is.EqualTo("마그몬"));
            Assert.That(Read("Choice0/Order").text, Does.Contain("변이 미해금"));
            Assert.True(modal.Find("Choice0").GetComponent<Button>().interactable);
            Assert.That(Read("Choice1/Concept").text, Is.EqualTo("군단 조종"));
            Assert.That(Read("Choice2/Concept").text, Is.EqualTo("귀환 조종"));
            var face = modal.Find("Choice0/Portrait").GetComponent<Image>();
            Sprite original = face.sprite;
            Assert.That(original != null && face.enabled && !face.raycastTarget, Is.True);
            hud.Render(first);
            Assert.That(face.sprite, Is.SameAs(original));
            var card = modal.Find("Choice0").GetComponent<BattleAugmentPlate>();
            var touch = new PointerEventData(_testEvents) { pointerId=5 };
            card.OnPointerDown(touch);
            var next = Reveal(39,40,46);
            next.ChoiceMutationLocked[2] = true;
            next.SetReroll(true,0,1,100);
            hud.Render(next);
            card.OnPointerUp(touch);
            Assert.That(card.AcceptRelease, Is.False);
            Assert.That(original == null, Is.True, "The current reveal owns the sprite, not its atlas");
            Assert.That(Read("Choice0/Name").text, Is.EqualTo("오키드"));
            Assert.That(Read("Choice0/Order").text, Does.Contain("변이 가능"));
            Assert.That(Read("Choice2/Order").text, Does.Contain("변이 미해금"));
            Assert.That(Read("Choice2/Name").text, Is.EqualTo("미스틱 46"));
            Assert.That(Read("Choice2/Emblem").text, Is.EqualTo("46"));
            Assert.True(modal.Find("Choice2/ReserveWell").gameObject.activeSelf);
            Assert.False(modal.Find("Choice0/ReserveWell").gameObject.activeSelf);
            Assert.That(Read("Choice2/Concept").text, Is.EqualTo("단일 타격"));
            Assert.That(Read("Reroll/Label").text, Does.Contain("100 G"));
            Assert.That(Read("Gold").text, Does.Contain("100 G"));
            card.OnPointerDown(touch);
            card.OnPointerUp(touch);
            Assert.That(card.AcceptRelease, Is.True);
            Assert.That(modal.Find("Choice2").GetComponent<Button>().interactable, Is.True);
            next.ChoiceSeconds = 0;
            hud.Render(next);
            Assert.That(modal.Find("Choice0").GetComponent<Button>().interactable, Is.False);
            Assert.That(modal.Find("Reroll").GetComponent<Button>().interactable, Is.False);
            hud.Render(new BattleHudPresentation.DisplayState());
            Assert.That(modal.gameObject.activeSelf, Is.False);
            Assert.That(face.sprite == null, Is.True);
            Assert.That(CanvasRoot().Find("ChoiceInputBlocker").gameObject.activeSelf, Is.False);
        }

        [TestCase(320,640)]
        [TestCase(390,844)]
        [TestCase(844,390)]
        public void AugmentKeysKeepKidnapColorsAndShowAnIndependentRerollPrice(int width, int height)
        {
            var hud = CreateHud();
            hud.ApplyLayoutForScreen(width,height,new Rect(0,0,width,height),null);
            var modal = CanvasRoot().Find("MythicChoiceModal");
            var controls = CanvasRoot().Find("BattleControls");
            var ready = controls.Find("KidnapReady").GetComponent<RawImage>().texture;
            var idle = controls.Find("KidnapIdle").GetComponent<RawImage>().texture;
            Assert.That(ready, Is.Not.Null.And.Not.SameAs(idle));
            Assert.That(idle, Is.Not.Null);

            void Check(string path, bool available)
            {
                var plate = modal.Find(path).GetComponent<BattleAugmentPlate>();
                Assert.That(plate.GetComponent<Button>().interactable, Is.EqualTo(available));
                if (plate.IsReroll)
                {
                    var command = plate.transform.Find("Command").GetComponent<Text>();
                    var cost = plate.transform.Find("Label").GetComponent<Text>();
                    Assert.AreEqual("후보 리롤",command.text);
                    Assert.False(command.raycastTarget || cost.raycastTarget);
                    Assert.Less(command.rectTransform.anchoredPosition.x+command.rectTransform.rect.width,
                        cost.rectTransform.anchoredPosition.x);
                    Assert.AreEqual(available,command.color == Color.white);
                    Assert.That(cost.text, Does.Not.Contain("후보 리롤"));
                    using var layout = new TextGenerator();
                    layout.Populate(cost.text, cost.GetGenerationSettings(cost.rectTransform.rect.size));
                    Assert.AreEqual(1,layout.lineCount,cost.text);
                    Assert.GreaterOrEqual(layout.characterCountVisible,cost.text.Length,cost.text);
                }
                else
                {
                    Assert.That(plate.texture, Is.SameAs(available ? ready : idle));
                    var label = plate.transform.Find("Action").GetComponent<Text>();
                    Assert.That((Color32)label.color, Is.EqualTo(available
                        ? new Color32(4,24,44,255) : new Color32(241,255,255,255)));
                }
                using var vh = new VertexHelper();
                typeof(BattleAugmentPlate).GetMethod("OnPopulateMesh", Hidden, null,
                    new[]{typeof(VertexHelper)}, null).Invoke(plate,new object[]{vh});
                Assert.Greater(vh.currentIndexCount,0);
                var vertex = UIVertex.simpleVert;
                float min = 1, max = 0;
                for (int i=0; i<vh.currentVertCount; i++)
                {
                    vh.PopulateUIVertex(ref vertex,i);
                    Rect bounds = plate.rectTransform.rect;
                    Assert.That(vertex.position.x, Is.InRange(bounds.xMin-1,bounds.xMax+1));
                    Assert.That(vertex.position.y, Is.InRange(bounds.yMin-1,bounds.yMax+1));
                    if (plate.IsReroll) continue;
                    Assert.That(vertex.uv0.x, Is.InRange(.23f,.77f));
                    Assert.That(vertex.uv0.y, Is.InRange(.29f,.72f));
                    min = Mathf.Min(min,vertex.uv0.y);
                    max = Mathf.Max(max,vertex.uv0.y);
                }
                if (!plate.IsReroll) Assert.Greater(max-min, .39f, "Both luminous edges should be visible");
            }

            var state = Reveal(38,39,29);
            state.ChoiceMutationLocked[1] = true;
            hud.Render(state);
            Check("Choice1", true);
            var order = modal.Find("Choice1/Order").GetComponent<Text>();
            Assert.That(order.text, Does.Contain("변이 미해금"));
            foreach (char c in "변이미해금") Assert.True(order.font.HasCharacter(c), c.ToString());
            state.ChoiceMutationLocked[1] = false;
            hud.Render(state);
            Assert.That(order.text, Does.Contain("변이 가능"));
            var detail = modal.Find("Reroll/Label").GetComponent<Text>();
            Assert.That(detail.text,Does.Contain("무료"));
            for (int i=0;i<3;i++) Check("Choice"+i,true);
            Check("Reroll",true);

            // A finger held on the free action must not buy the newly displayed paid reroll.
            var reroll = modal.Find("Reroll").GetComponent<BattleAugmentPlate>();
            var touch = new PointerEventData(_testEvents) { pointerId = 7 };
            reroll.OnPointerDown(touch);
            state.SetReroll(true,0,1,100);
            hud.Render(state);
            Check("Reroll",true);
            Assert.That(detail.text,Does.Contain("100 G"));
            reroll.OnPointerUp(touch);
            Assert.False(reroll.AcceptRelease);
            reroll.OnPointerDown(touch);
            reroll.OnPointerUp(touch);
            Assert.True(reroll.AcceptRelease);

            state.Gold = 99;
            state.SetReroll(true,0,1,100);
            hud.Render(state);
            Check("Reroll",false);
            Check("Choice1",true);
            Assert.That(detail.text,Does.Contain("부족"));
            state.SetReroll(true,0,0,100);
            hud.Render(state);
            Assert.That(detail.text,Does.Contain("소진"));
            state.SetReroll(false,1,1,100);
            hud.Render(state);
            Assert.That(detail.text,Does.Contain("후보 부족"));
            Check("Reroll",false);
            Check("Choice0",true);
            state.ChoiceSeconds = 0;
            hud.Render(state);
            Check("Choice0",false);
            Check("Reroll",false);
        }

        [Test]
        [SetCulture("fr-FR")]
        public void AugmentUsesBattleDisplayForEveryRevealAndRerollState()
        {
            var hud = CreateHud();
            hud.ApplyLayoutForScreen(320, 640, new Rect(0, 0, 320, 640), null);
            var modal = CanvasRoot().Find("MythicChoiceModal");
            var face = Resources.Load<Font>("Battle/Presentation/WakjeoDisplay");
            Assert.That(face, Is.Not.Null);
            Assert.False(modal.Find("Bay0").GetComponent<BattleHudGraphic>().raycastTarget);
            for (int i = 0; i < 6; ++i)
            {
                int id = 29 + i * 3;
                var state = Reveal(id, id + 1, id + 2);
                if (i == 1) state.ChoiceHint = "선택 요청을 처리하고 있어요";
                if (i == 2) state.ChoiceHint = "후보를 불러오고 있어요";
                state.ChoiceSeconds = 10 - i;
                state.Gold = i == 3 ? 0 : 12890;
                state.SetReroll(i != 1, i == 0 ? 1 : 0, i == 4 ? 0 : 1, 1000);
                hud.Render(state);
                if (i == 2)
                {
                    Assert.That(state.Reroll, Does.Contain("1,000 G"));
                    Assert.That(modal.Find("Gold").GetComponent<Text>().text, Does.Contain("12,890 G"));
                }
                var labels = modal.GetComponentsInChildren<Text>(true);
                Assert.That(labels.Length, Is.GreaterThanOrEqualTo(20));
                foreach (var text in labels)
                {
                    Assert.That(text.font, Is.SameAs(face), text.name);
                    Assert.That(text.fontStyle, Is.EqualTo(FontStyle.Normal), text.name);
                    foreach (char glyph in text.text)
                        Assert.True(face.HasCharacter(glyph), $"{text.name} / {glyph}");
                }
            }
        }

        [Test]
        public void RejectedPaidRerollUnlocksCardsWhenTheReplicatedGoldFallsShort()
        {
            var submitted = Reveal(31, 33, 39);
            submitted.SetReroll(true, 0, 1, 100);
            var current = Reveal(31, 33, 39);
            current.Gold = 100;
            Assert.True(current.AwaitingChoice(submitted, true));
            current.Gold = 99;
            Assert.False(current.AwaitingChoice(submitted, true));
            Assert.True(current.AwaitingChoice(submitted, false));
            submitted.SetReroll(true, 1, 1, 100);
            Assert.True(current.AwaitingChoice(submitted, true));
        }

        [Test]
        public void AugmentDisablesPartialOrDuplicateRevealsAndDistinguishesTheTargetSlot()
        {
            var hud = CreateHud();
            var one = Reveal(29,30,31);
            var other = Reveal(29,30,31);
            Assert.That(one.SameChoice(other), Is.True);
            other.ChoiceSlot++;
            Assert.That(one.SameChoice(other), Is.False);
            foreach (var incomplete in new[]{Reveal(29,30,0), Reveal(29,30,29)})
            {
                Assert.That(incomplete.HasThreeChoices, Is.False);
                hud.Render(incomplete);
                var modal = CanvasRoot().Find("MythicChoiceModal");
                foreach (Button button in modal.GetComponentsInChildren<Button>(true))
                    Assert.That(button.interactable, Is.False);
            }
        }

        [TestCase(false,1,1,300,false,"후보 부족")]
        [TestCase(true,1,1,0,true,"무료 1회")]
        [TestCase(true,0,1,99,false,"부족")]
        [TestCase(true,0,1,100,true,"100 G")]
        [TestCase(true,0,0,100,false,"소진")]
        public void AugmentRerollUsesCurrentPriceAndRemainingAttempts(bool pool,int free,int paid,int gold,bool enabled,string label)
        {
            var state = Reveal(29,30,31);
            state.Gold = gold;
            state.SetReroll(pool,free,paid,100);
            Assert.That(state.CanReroll, Is.EqualTo(enabled));
            Assert.That(state.Reroll, Does.Contain(label));
            state.CanChoose = false;
            state.SetReroll(pool,free,paid,100);
            Assert.That(state.CanReroll, Is.False);
        }

        [Test]
        public void RealPresentationRepeatedInitializeHideShowAndDisposeRestoresOnlyItsLegacyControlsAndCamera()
        {
            GameObject legacy=Create("UI_Coop_HUD",typeof(RectTransform));
            GameObject buttonObject=Create("Btn_Summon",typeof(RectTransform),typeof(Image),typeof(Button)); buttonObject.transform.SetParent(legacy.transform,false);
            Image image=buttonObject.GetComponent<Image>(); Button button=buttonObject.GetComponent<Button>();
            var disabled=Create("DisabledOriginal",typeof(RectTransform),typeof(Image)); disabled.transform.SetParent(legacy.transform,false); disabled.GetComponent<Image>().enabled=false;
            var unrelated=Create("Unrelated",typeof(RectTransform),typeof(Image));
            var camera=Create("Main Camera",typeof(Camera)).GetComponent<Camera>(); camera.tag="MainCamera"; camera.orthographic=true; camera.orthographicSize=8;
            camera.rect=new Rect(.03f,.02f,.94f,.96f); Rect originalRect=camera.rect; Vector3 position=new(2,13,-5); camera.transform.position=position;
            Quaternion rotation=Quaternion.Euler(60,0,0); camera.transform.rotation=rotation;
            var hud=CreateHud(); hud.Initialize(null); hud.Initialize(null);
            Assert.That(image.enabled,Is.False); Assert.That(button.enabled,Is.False); Assert.That(unrelated.GetComponent<Image>().enabled,Is.True);
            int canvases=0; foreach(GameObject root in _scene.GetRootGameObjects())if(root.name=="BattleHudCanvas")canvases++;
            Assert.That(canvases,Is.EqualTo(1));
            hud.ApplyLayoutForScreen(800,960,new Rect(0,28,800,900),camera);
            Assert.That(camera.rect,Is.EqualTo(new Rect(0,0,1,1)));
            Assert.That(camera.transform.position,Is.EqualTo(position)); Assert.That(camera.transform.rotation,Is.EqualTo(rotation));
            hud.Hide(); hud.Hide();
            Assert.That(image.enabled,Is.True); Assert.That(button.enabled,Is.True); Assert.That(disabled.GetComponent<Image>().enabled,Is.False);
            Assert.That(camera.rect,Is.EqualTo(originalRect)); Assert.That(camera.orthographicSize,Is.EqualTo(8));
            hud.Show(); Assert.That(button.enabled,Is.False);
            Transform ownedCanvas=CanvasRoot(); Invoke(hud,"OnDestroy");
            Assert.That(ownedCanvas==null,Is.True); Assert.That(button.enabled,Is.True); Assert.That(BattleHudPresentation.HasActiveHud,Is.False);
        }

        [Test]
        public void ModalAndHudPointerEventsCannotStartDragAndUiReleaseCancelsExistingDrag()
        {
            var hud=CreateHud(); hud.ApplyLayoutForScreen(800,960,new Rect(0,0,800,960),null);
            GameObject parent=Create("OriginalSlot"); GameObject floating=Create("MovingGrid");
            GameObject unit=Create("RealDragUnit"); unit.transform.SetParent(parent.transform,false);
            var drag=unit.AddComponent<FusionKidnapUnitDrag>();
            var pointer=new PointerEventData(EventSystem.current) { position=hud.Layout.Footer.center };
            drag.OnPointerDown(pointer); Assert.That(GetFlag(drag,"_pointerPressed"),Is.False);
            hud.Render(new BattleHudPresentation.DisplayState { ChoiceActive=true });
            pointer.position=hud.Layout.World.center; drag.OnPointerDown(pointer); Assert.That(GetFlag(drag,"_pointerPressed"),Is.False);
            hud.Render(new BattleHudPresentation.DisplayState());
            Set(drag,"_dragging",true); Set(drag,"_pointerPressed",true); Set(drag,"_originalParent",parent.transform);
            Set(drag,"_originalLocalPosition",new Vector3(.1f,.2f,.3f)); Set(drag,"_originalLocalScale",Vector3.one);
            unit.transform.SetParent(floating.transform,false); unit.transform.localPosition=Vector3.one*10;
            pointer.position=hud.Layout.Footer.center; drag.OnPointerUp(pointer);
            Assert.That(drag.IsDragging,Is.False); Assert.That(unit.transform.parent,Is.EqualTo(parent.transform));
            Assert.That(unit.transform.localPosition,Is.EqualTo(new Vector3(.1f,.2f,.3f)));
            Assert.That(GetFlag(drag,"_pointerPressed"),Is.False);
        }

        [Test]
        public void EndAndSpectatorPresentationDisablesActionsButBetweenWavesRunningRemainsAvailable()
        {
            Assert.That(BattleHudPresentation.AllowsCommands(true,MatchState.RUNNING,PlayerBattleState.ACTIVE),Is.True);
            foreach(MatchState end in new[]{MatchState.CLEARED,MatchState.FAILED})
                Assert.That(BattleHudPresentation.AllowsCommands(true,end,PlayerBattleState.ACTIVE),Is.False);
            foreach(PlayerBattleState observer in new[]{PlayerBattleState.ELIMINATED,PlayerBattleState.SPECTATING})
                Assert.That(BattleHudPresentation.AllowsCommands(true,MatchState.RUNNING,observer),Is.False);
            Assert.That(BattleHudPresentation.AllowsCommands(false,MatchState.RUNNING,PlayerBattleState.ACTIVE),Is.False);
            var hud=CreateHud(); hud.Render(new BattleHudPresentation.DisplayState());
            Transform canvas=CanvasRoot();
            Assert.That(canvas.Find("BattleControls/Kidnap").GetComponent<Button>().interactable,Is.False);
            Assert.That(canvas.Find("UnitUpgradeDrawer/MutationAction").GetComponent<Button>().interactable,Is.False);
            Assert.That(canvas.Find("UnitUpgradeDrawer/NormalResonance").GetComponent<Button>().interactable,Is.False);
        }

        [Test]
        public void ExistingKidnapAdapterEnableCyclesKeepExactlyOneListenerAndDisableRemovesIt()
        {
            GameObject legacy=Create("UI_Coop_HUD",typeof(RectTransform));
            var buttonObject=Create("Btn_Summon",typeof(RectTransform),typeof(Image),typeof(Button)); buttonObject.transform.SetParent(legacy.transform,false);
            Button button=buttonObject.GetComponent<Button>();
            var controller=_host.AddComponent<FusionBattleUiController>(); Set(controller,"_kidnapButton",button);
            Invoke(controller,"Awake"); _hud=_host.GetComponent<BattleHudPresentation>();
            for(int i=0;i<3;i++) { Invoke(controller,"OnEnable"); Invoke(controller,"OnEnable"); Assert.That(RuntimeCalls(button.onClick),Is.EqualTo(1)); Invoke(controller,"OnDisable"); Assert.That(RuntimeCalls(button.onClick),Is.Zero); }
        }

        [Test]
        public void RuntimeKoreanLabelsUseAFontWithRequiredGlyphsAndNoMockIdentities()
        {
            CreateHud(); Text label=CanvasRoot().Find("BattleControls/Kidnap/Label").GetComponent<Text>();
            Assert.That(label.font,Is.Not.Null);
            foreach(char ch in "왹져납치생체변이강화웨이브해왕성0123456789,")
                Assert.That(label.font.HasCharacter(ch),Is.True,"Missing glyph: "+ch);
            foreach(char ch in "공명관전")
                Assert.That(CanvasRoot().Find("MissionHeader/BattleStatus").GetComponent<Text>().font.HasCharacter(ch), Is.True);
            Assert.That(CanvasRoot().Find("MissionHeader/LocalPlayer/Identity").GetComponent<Text>().text,Does.Contain("참가자 확인 중"));
        }

        [TestCase(320,640)]
        [TestCase(390,844)]
        [TestCase(844,390)]
        public void PilotProfilesFollowAccountsAndLeaveRoomForTheTwoTextRows(int width, int height)
        {
            var hud = CreateHud();
            hud.ApplyLayoutForScreen(width, height, new Rect(0,0,width,height), null);
            var view = new BattleHudPresentation.DisplayState { Wave = 9 };
            var a = BattleHudPresentation.PlayerDisplay.FromReplicatedCount("dev-host", 13, PlayerBattleState.ACTIVE, 80, 90);
            var b = BattleHudPresentation.PlayerDisplay.FromReplicatedCount("dev-client", 42, PlayerBattleState.ACTIVE, 80, 90);
            BattleHudPresentation.AssignPlayerDisplays(view, 1, false, 100, a, b);
            hud.Render(view);
            var header = CanvasRoot().Find("MissionHeader");
            var left = header.Find("LocalProfile").GetComponent<RawImage>();
            var right = header.Find("OtherProfile").GetComponent<RawImage>();
            Assert.IsTrue(left.enabled && right.enabled);
            Assert.That(left.texture.name, Is.EqualTo("PilotProfiles"));
            Assert.That(right.texture, Is.SameAs(left.texture));
            Rect host = left.uvRect, client = right.uvRect;
            Assert.IsFalse(host.Overlaps(client));
            var wave = header.Find("Wave").GetComponent<Text>();
            Assert.AreEqual("WAVE 09",wave.text);
            foreach (char c in "WAVE0123456789") Assert.True(wave.font.HasCharacter(c), c.ToString());
            foreach (string row in new[] {"Identity","Count","MonsterMeter"})
            {
                float l = RelativeBox(header, (RectTransform)header.Find("LocalPlayer/"+row)).xMin;
                float r = RelativeBox(header, (RectTransform)header.Find("OtherPlayer/"+row)).xMax;
                Assert.Greater(l - RelativeBox(header, left.rectTransform).xMax, 5f);
                Assert.Greater(RelativeBox(header, right.rectTransform).xMin - r, 5f);
            }
            BattleHudPresentation.AssignPlayerDisplays(view, 2, false, 100, a, b);
            hud.Render(view);
            Assert.AreEqual(host, right.uvRect);
            Assert.AreEqual(client, left.uvRect);
            BattleHudPresentation.AssignPlayerDisplays(view, 1, true, 100, a, b);
            hud.Render(view);
            Assert.IsFalse(right.enabled);
            hud.Render(null);
            Assert.IsFalse(left.enabled || right.enabled);
        }

        [Test]
        public void BridgeMetersFollowPlayerSlotLimitAndSoloState()
        {
            var hud = CreateHud();
            var display = new BattleHudPresentation.DisplayState { Map = "NEPTUNE", Wave = 79 };
            var a = BattleHudPresentation.PlayerDisplay.FromReplicatedCount("a", 37, PlayerBattleState.ACTIVE, 40, 45);
            var b = BattleHudPresentation.PlayerDisplay.FromReplicatedCount("b", 46, PlayerBattleState.ACTIVE, 40, 45);
            BattleHudPresentation.AssignPlayerDisplays(display, 2, false, 50, a, b);
            hud.Render(display);
            var header = CanvasRoot().Find("MissionHeader");
            var left = header.Find("LocalPlayer/MonsterMeter").GetComponent<BattleHudMeter>();
            var right = header.Find("OtherPlayer/MonsterMeter").GetComponent<BattleHudMeter>();
            Assert.That(left.Fraction, Is.EqualTo(.92f).Within(.001f));
            Assert.That(right.Fraction, Is.EqualTo(.74f).Within(.001f));
            Assert.That(left.color, Is.EqualTo(b.CountColor));
            Assert.That(header.Find("MissionChip").GetComponent<RawImage>().texture.name, Is.EqualTo("HudCommandBridge"));
            Assert.That(header.Find("Wave").GetComponent<Text>().text, Is.EqualTo("WAVE 79"));
            foreach (var graphic in header.GetComponentsInChildren<Graphic>()) Assert.That(graphic.raycastTarget, Is.False);
            display.Map = "DAILY_MUTATION_LAB";
            BattleHudPresentation.AssignPlayerDisplays(display, 1, true, 50, a, b);
            hud.Render(display);
            Assert.That(right.Fraction, Is.Zero);
            var map = header.Find("Planet").GetComponent<Text>();
            foreach (char ch in "변이연구소") Assert.That(map.font.HasCharacter(ch), Is.True);
            left.SetCount(110, 100, Color.white);
            Assert.That(left.Fraction, Is.EqualTo(1f));
            left.SetCount(5, 0, Color.white);
            Assert.That(left.Fraction, Is.Zero);
        }

        [Test]
        public void SpectatorAndExternalArtCameraPoseRemainOwnedByTheirExistingControllers()
        {
            var camera=Create("Main Camera",typeof(Camera)).GetComponent<Camera>();camera.tag="MainCamera";camera.orthographic=true;camera.orthographicSize=8;
            var spectator=Create("Spectator").AddComponent<BattleSpectatorCameraController>();
            var hud=CreateHud();
            Set(spectator,"_isSpectating",true);
            camera.orthographicSize=5;camera.transform.SetPositionAndRotation(new Vector3(0,12,-10),Quaternion.Euler(48,0,0));
            Vector3 position=camera.transform.position;Quaternion rotation=camera.transform.rotation;
            hud.ApplyLayoutForScreen(960,540,new Rect(0,0,960,540),camera);
            Assert.That(camera.orthographicSize,Is.EqualTo(5));Assert.That(camera.transform.position,Is.EqualTo(position));Assert.That(camera.transform.rotation,Is.EqualTo(rotation));
            Set(spectator,"_isSpectating",false);
            hud.ApplyLayoutForScreen(800,960,new Rect(0,0,800,960),camera);
            Assert.That(camera.transform.position,Is.EqualTo(position));Assert.That(camera.transform.rotation,Is.EqualTo(rotation));
        }

        [Test]
        public void SpectatorCanWatchTheFieldEvenWithAnOpenDrawerAndPendingChoice()
        {
            var hud = CreateHud();
            Invoke(hud, "ToggleDrawer", true);
            var state = new BattleHudPresentation.DisplayState { ChoiceActive = true };
            var observing = typeof(BattleHudPresentation.DisplayState).GetField("IsSpectating");
            Assert.That(observing, Is.Not.Null);
            observing.SetValue(state, true);
            hud.Render(state);
            Assert.That(hud.IsModalOpen, Is.False);
            Assert.That(GetFlag(hud, "_drawerOpen"), Is.False);
            foreach (string name in new[] { "_mutationTab", "_resonanceTab", "_kidnap" })
            {
                var button = (Button)typeof(BattleHudPresentation).GetField(name, Hidden).GetValue(hud);
                Assert.That(button.interactable, Is.False, name);
            }
        }

        [Test]
        public void DestroyedPreviousCameraDoesNotPreventCapturingAndRestoringReplacementCamera()
        {
            var oldCamera=Create("Old Main Camera",typeof(Camera)).GetComponent<Camera>();
            oldCamera.tag="MainCamera";oldCamera.orthographic=true;oldCamera.orthographicSize=8;
            var hud=CreateHud();
            hud.ApplyLayoutForScreen(800,960,new Rect(0,0,800,960),oldCamera);
            Object.DestroyImmediate(oldCamera.gameObject);
            var next=Create("Replacement Main Camera",typeof(Camera)).GetComponent<Camera>();
            next.tag="MainCamera";next.orthographic=true;next.orthographicSize=6;
            Rect original=new Rect(.05f,.04f,.90f,.92f);next.rect=original;
            Vector3 position=new Vector3(1,12,-4);next.transform.position=position;
            Assert.DoesNotThrow(()=>hud.ApplyLayoutForScreen(800,960,new Rect(0,0,800,960),next));
            Assert.That(next.rect,Is.EqualTo(new Rect(0,0,1,1)));
            Assert.That(next.transform.position,Is.EqualTo(position));
            hud.Hide();Assert.That(next.rect,Is.EqualTo(original));Assert.That(next.orthographicSize,Is.EqualTo(6));
        }

        [Test]
        public void DebugMarkerSuppressionIsSceneScopedAndRestoresOriginalRendererState()
        {
            var hud=CreateHud();
            Renderer marker=Create("MutationLabel",typeof(MeshRenderer)).GetComponent<Renderer>();
            BattleHudPresentation.SuppressWorldMarker(marker);Assert.That(marker.enabled,Is.False);
            Scene other=EditorSceneManager.NewPreviewScene();
            try
            {
                GameObject foreign=new("ForeignMarker",typeof(MeshRenderer));SceneManager.MoveGameObjectToScene(foreign,other);
                Renderer untouched=foreign.GetComponent<Renderer>();BattleHudPresentation.SuppressWorldMarker(untouched);Assert.That(untouched.enabled,Is.True);
                hud.Hide();Assert.That(marker.enabled,Is.True);Assert.That(untouched.enabled,Is.True);
            }
            finally {EditorSceneManager.ClosePreviewScene(other);}
        }

        [TestCase(1)]
        [TestCase(2)]
        public void ReplicatedPlayerWarningsAndIdentitiesFollowLocalAndOtherSlotOnBothPeers(int localSlot)
        {
            var hud=CreateHud();
            var player1=BattleHudPresentation.PlayerDisplay.FromReplicatedCount("real-roster-one",81,PlayerBattleState.ACTIVE,80,90);
            var player2=BattleHudPresentation.PlayerDisplay.FromReplicatedCount("real-roster-two",93,PlayerBattleState.ACTIVE,80,90);
            var display=new BattleHudPresentation.DisplayState();
            BattleHudPresentation.AssignPlayerDisplays(display,localSlot,false,100,player1,player2);hud.Render(display);
            Text local=CanvasRoot().Find("MissionHeader/LocalPlayer/Count").GetComponent<Text>();
            Text other=CanvasRoot().Find("MissionHeader/OtherPlayer/Count").GetComponent<Text>();
            Assert.That(local.text,Is.EqualTo((localSlot==1?player1:player2).CountText(100)));
            Assert.That(other.text,Is.EqualTo((localSlot==1?player2:player1).CountText(100)));
            Assert.That(local.color,Is.EqualTo(localSlot==1?new Color(1f,.84f,.31f):new Color(1f,.54f,.24f)));
            Assert.That(other.color,Is.EqualTo(localSlot==1?new Color(1f,.54f,.24f):new Color(1f,.84f,.31f)));
            Assert.That(CanvasRoot().Find("MissionHeader/LocalPlayer/Identity").GetComponent<Text>().text,Does.Contain(localSlot==1?player1.Identity:player2.Identity));
        }

        [Test]
        public void EliminatedAndSpectatingTakePriorityOverCurrentDangerAndWarningUsingCanonicalThresholds()
        {
            var hud=CreateHud();var display=new BattleHudPresentation.DisplayState();
            Text count=CanvasRoot().Find("MissionHeader/LocalPlayer/Count").GetComponent<Text>();
            foreach(PlayerBattleState state in new[]{PlayerBattleState.ELIMINATED,PlayerBattleState.SPECTATING})
            {
                BattleHudPresentation.AssignPlayerDisplays(display,1,false,250,
                    BattleHudPresentation.PlayerDisplay.FromReplicatedCount("actual-user",17,state,10,15),default);
                hud.Render(display);Assert.That(count.color,Is.EqualTo(new Color(1f,.30f,.35f)));
                Assert.That(count.text,Does.StartWith(state==PlayerBattleState.SPECTATING?"관전":"탈락"));
                Assert.That(count.text,Does.EndWith("17 / 250"));
            }
            BattleHudPresentation.AssignPlayerDisplays(display,1,false,500,
                BattleHudPresentation.PlayerDisplay.FromReplicatedCount("actual-user",249,PlayerBattleState.ACTIVE,300,400),default);
            hud.Render(display);Assert.That(count.color,Is.EqualTo(BattleHudGraphic.Cyan));
            Assert.That(count.text,Does.StartWith("몬스터"),"Use supplied canonical thresholds instead of a fixed count or limit percentage.");
        }

        [Test]
        public void DailyInactiveOtherFieldIsMutedEvenIfUnusedPlayerFlagsContainDanger()
        {
            var hud=CreateHud();var display=new BattleHudPresentation.DisplayState();
            BattleHudPresentation.AssignPlayerDisplays(display,1,true,100,
                new BattleHudPresentation.PlayerDisplay("solo-roster-user",9,PlayerBattleState.ACTIVE,false,false),
                new BattleHudPresentation.PlayerDisplay("",99,PlayerBattleState.ELIMINATED,true,true));
            hud.Render(display);
            Text other=CanvasRoot().Find("MissionHeader/OtherPlayer/Count").GetComponent<Text>();
            Assert.That(other.text,Is.EqualTo("—"));Assert.That(other.color,Is.EqualTo(new Color(.42f,.52f,.59f)));
            Text identity=CanvasRoot().Find("MissionHeader/OtherPlayer/Identity").GetComponent<Text>();
            Assert.That(identity.text,Does.Contain("솔로 콘텐츠 · 비활성"));Assert.That(identity.color,Is.EqualTo(other.color));
        }

        [Test]
        public void CurrentReplicatedCountRecoveryClearsDangerEvenAfterTheSessionHasPreviouslyReachedIt()
        {
            var hud=CreateHud();var display=new BattleHudPresentation.DisplayState();
            Text count=CanvasRoot().Find("MissionHeader/LocalPlayer/Count").GetComponent<Text>();
            foreach(int current in new[]{93,85,79})
            {
                BattleHudPresentation.AssignPlayerDisplays(display,2,false,100,default,
                    BattleHudPresentation.PlayerDisplay.FromReplicatedCount("actual-p2",current,PlayerBattleState.ACTIVE,80,90));
                hud.Render(display);
                Color expected=current==93?new Color(1f,.54f,.24f):current==85?new Color(1f,.84f,.31f):BattleHudGraphic.Cyan;
                Assert.That(count.color,Is.EqualTo(expected));
            }
            Assert.That(count.text,Does.StartWith("몬스터  ").And.Contain("<b>79</b>"));
            Assert.That(System.Text.RegularExpressions.Regex.Replace(count.text,"<[^>]+>",""),Is.EqualTo("몬스터  79 / 100"));
        }

        [Test]
        public void ActualProductTabAndDevelopmentTogglePathsAreMutuallyExclusiveAndClearStaleInput()
        {
            var hud=CreateHud();
            Transform canvas=CanvasRoot();
            Button mutation=canvas.Find("BattleControls/MutationTab").GetComponent<Button>();
            Button resonance=canvas.Find("BattleControls/ResonanceTab").GetComponent<Button>();
            GameObject drawer=canvas.Find("UnitUpgradeDrawer").gameObject;
            mutation.onClick.Invoke();Assert.That(drawer.activeSelf,Is.True);
            Assert.That(mutation.GetComponentInChildren<Text>().color,Is.EqualTo(BattleHudGraphic.Cyan));
            Assert.That(BattleHudPresentation.ToggleDevelopmentDrawer(0),Is.True);
            Assert.That(drawer.activeSelf,Is.False);Assert.That(mutation.GetComponentInChildren<Text>().color,Is.EqualTo(Color.white));
            Vector2 worldPoint=new(hud.Layout.World.x+hud.Layout.World.width*.18f,hud.Layout.World.center.y);
            Vector2 guiPoint=new(worldPoint.x,Screen.height-worldPoint.y);
            BattleHudPresentation.RegisterDevelopmentInput(new Rect(guiPoint-Vector2.one*10,Vector2.one*20));
            Assert.That(BattleHudPresentation.BlocksWorldInput(worldPoint),Is.True);
            resonance.onClick.Invoke();Assert.That(BattleHudPresentation.IsDevelopmentDrawerOpen(0),Is.False);
            Assert.That(drawer.activeSelf,Is.True);Assert.That(resonance.GetComponentInChildren<Text>().color,Is.EqualTo(BattleHudGraphic.Cyan));
            Assert.That(BattleHudPresentation.BlocksWorldInput(worldPoint),Is.False,"Closed developer rect must not remain as an invisible blocker.");
            Assert.That(BattleHudPresentation.ToggleDevelopmentDrawer(1),Is.True);Assert.That(drawer.activeSelf,Is.False);
            mutation.onClick.Invoke();Assert.That(BattleHudPresentation.IsDevelopmentDrawerOpen(1),Is.False);Assert.That(drawer.activeSelf,Is.True);
            mutation.onClick.Invoke();Assert.That(drawer.activeSelf,Is.False);Assert.That(mutation.GetComponentInChildren<Text>().color,Is.EqualTo(Color.white));
            Text unavailable=canvas.Find("UnitUpgradeDrawer/MutationAction/Label").GetComponent<Text>();
            Assert.That(unavailable.color,Is.EqualTo(new Color(.43f,.55f,.62f)),"Unavailable action must not use the active white caption.");
        }

        private static int RuntimeCalls(UnityEventBase calls)
        { return ((ICollection)typeof(UnityEventBase).GetMethod("PrepareInvoke",Hidden).Invoke(calls,null)).Count; }

        [TestCase(800,960,0,28,800,900)]
        [TestCase(960,540,28,10,904,510)]
        [TestCase(1080,1920,0,60,1080,1800)]
        [TestCase(390,844,0,47,390,763)]
        [TestCase(320,640,0,20,320,600)]
        [TestCase(844,390,44,15,756,365)]
        public void AuthoredHudSkinBuildsOnItsOwnGraphicAndKeepsRealIdentityCountAndIconTextSeparated(int width,int height,int x,int y,int safeWidth,int safeHeight)
        {
            var style=Resources.Load<BattleHudStyleCatalog>(BattleHudStyleCatalog.ResourcePath);
            Assert.That(style!=null&&style.Available,Is.True,"Generate the authored HUD catalog before this asset-available regression.");
            var hud=CreateHud();hud.ApplyLayoutForScreen(width,height,new Rect(x,y,safeWidth,safeHeight),null);
            var display=new BattleHudPresentation.DisplayState{Map="NEPTUNE",Gold=123456,CanKidnap=true,KidnapCost=1280,LocalIdentity="actual-roster-player-one",OtherIdentity="actual-roster-player-two",Status="BOSS · 18s"};
            BattleHudPresentation.AssignPlayerDisplays(display,1,false,100,
                new BattleHudPresentation.PlayerDisplay(display.LocalIdentity,11,PlayerBattleState.ACTIVE,false,false),
                new BattleHudPresentation.PlayerDisplay(display.OtherIdentity,100,PlayerBattleState.ACTIVE,false,true));
            hud.Render(display);Transform canvas=CanvasRoot(),header=canvas.Find("MissionHeader");
            RectTransform card=(RectTransform)header.Find("LocalPlayer"),status=(RectTransform)header.Find("BattleStatus"),wave=(RectTransform)header.Find("Wave");
            Assert.That(status.anchoredPosition.x,Is.GreaterThan(card.anchoredPosition.x+card.sizeDelta.x));
            Assert.That(wave.anchoredPosition.y,Is.GreaterThan(status.anchoredPosition.y+status.sizeDelta.y));
            Text statusText=status.GetComponent<Text>();
            foreach(string caption in new[]{"협동 전투 진행 중","BOSS · 남은 시간 18초"})
            {
                display.Status=caption;hud.Render(display);Assert.That(statusText.text,Is.EqualTo(caption));
                statusText.font.RequestCharactersInTexture(caption,statusText.fontSize,statusText.fontStyle);
                using var textMesh=new VertexHelper();
                typeof(Text).GetMethod("OnPopulateMesh",Hidden,null,new[]{typeof(VertexHelper)},null).Invoke(statusText,new object[]{textMesh});
                Assert.That(statusText.cachedTextGenerator.verts.Count,Is.GreaterThan(4),caption+" must generate actual glyph vertices at this resolution.");
                Assert.That(textMesh.currentVertCount,Is.GreaterThan(0),caption+" must produce a visible status/Boss timer mesh.");
            }
            foreach(string player in new[]{"LocalPlayer","OtherPlayer"})
            {
                Text identity=header.Find(player+"/Identity").GetComponent<Text>(),count=header.Find(player+"/Count").GetComponent<Text>();
                Assert.That(identity.text,Is.EqualTo(player=="LocalPlayer"?display.LocalIdentity:display.OtherIdentity));
                Assert.That(identity.alignment,Is.EqualTo(TextAnchor.MiddleCenter));Assert.That(count.alignment,Is.EqualTo(TextAnchor.MiddleCenter));
                Assert.That(identity.font,Is.SameAs(style.Korean));Assert.That(identity.fontStyle,Is.EqualTo(FontStyle.Normal));
                Assert.That(identity.rectTransform.anchoredPosition.y,Is.GreaterThan(count.rectTransform.anchoredPosition.y+count.rectTransform.sizeDelta.y));
                Assert.That(identity.text,Does.Not.Contain("내 필드"));Assert.That(identity.text,Does.Not.Contain("동료 필드"));
                count.font.RequestCharactersInTexture(count.text,count.fontSize,count.fontStyle);
                using var countMesh=new VertexHelper();
                typeof(Text).GetMethod("OnPopulateMesh",Hidden,null,new[]{typeof(VertexHelper)},null).Invoke(count,new object[]{countMesh});
                Assert.That(countMesh.currentVertCount,Is.GreaterThan(0),player+" count must be visible");
                Assert.That(count.supportRichText, Is.True);
                string visibleCount = System.Text.RegularExpressions.Regex.Replace(count.text,"<[^>]+>","");
                Assert.That(count.cachedTextGenerator.characterCountVisible,Is.GreaterThanOrEqualTo(visibleCount.Length),player+" count truncated");
                Assert.That(count.cachedTextGenerator.lineCount,Is.EqualTo(1));
            }
            Button button=canvas.Find("BattleControls/Kidnap").GetComponent<Button>();RectTransform rect=(RectTransform)button.transform;
            Transform controls=canvas.Find("BattleControls");
            Assert.That(header.GetComponent<Graphic>(),Is.Null);
            Assert.That(controls.GetComponent<Graphic>(),Is.Null);
            Assert.That(header.Find("Planet").GetComponent<Text>().text,Is.EqualTo("해왕성"));
            foreach (string part in new[]{"KidnapIdle", "KidnapReady", "GoldCoin", "Kidnap/PriceCoin"})
            {
                RawImage art=controls.Find(part).GetComponent<RawImage>();
                Assert.That(art.texture,Is.Not.Null,part);
                Assert.That(art.texture.name,Is.EqualTo(part.EndsWith("Coin")?"KidnapCoin":part));
                Assert.That(art.raycastTarget,Is.False,part+" must not intercept taps");
            }
            Text label=button.transform.Find("Label").GetComponent<Text>(),price=button.transform.Find("Price").GetComponent<Text>();
            Assert.That(label.text,Is.EqualTo("왹져 납치"));
            Assert.That(label.font,Is.SameAs(Resources.Load<Font>("Battle/Presentation/WakjeoDisplay")));
            Assert.That(header.Find("Wave").GetComponent<Text>().font,Is.SameAs(label.font));
            Assert.That(price.text,Is.EqualTo((1280).ToString("N0")+" G"));
            Assert.That(price.font,Is.SameAs(style.Numbers));
            var left=(RectTransform)controls.Find("MutationTab");
            var right=(RectTransform)controls.Find("ResonanceTab");
            var purse=(RectTransform)controls.Find("BattleGold");
            var wallet=(RectTransform)controls.Find("WalletChip");
            Assert.That(purse.GetComponent<Text>().text,Is.EqualTo(display.Gold.ToString("N0",System.Globalization.CultureInfo.InvariantCulture)));
            Assert.That(left.Find("Label").GetComponent<Text>().text,Is.EqualTo("생체변이"));
            foreach (var text in new[]{purse.GetComponent<Text>(),left.Find("Label").GetComponent<Text>(),right.Find("Label").GetComponent<Text>()})
                Assert.That(text.font, Is.SameAs(label.font));
            Assert.That(right.Find("Label").GetComponent<Text>().text,Is.EqualTo("강화"));
            foreach(Text run in new[]{label,price,purse.GetComponent<Text>(),left.Find("Label").GetComponent<Text>(),right.Find("Label").GetComponent<Text>()})
            {
                Assert.That(run.raycastTarget,Is.False);
                using var glyphs=new VertexHelper();
                typeof(Text).GetMethod("OnPopulateMesh",Hidden,null,new[]{typeof(VertexHelper)},null).Invoke(run,new object[]{glyphs});
                Assert.That(glyphs.currentVertCount,Is.GreaterThan(0),run.name+" did not draw at "+width+"×"+height);
                Assert.That(run.cachedTextGenerator.lineCount,Is.EqualTo(1),run.name+" must fit on one line");
            }
            foreach(var action in new[]{left,rect,right})
            {
                Assert.That(action.rect.height,Is.GreaterThanOrEqualTo(44));
                Assert.That(action.GetComponent<Graphic>().raycastTarget,Is.True);
                Assert.That(action.GetComponents<Graphic>(),Has.Length.EqualTo(1));
            }
            Rect artBox=RelativeBox(controls,controls.Find("KidnapIdle") as RectTransform);
            foreach (var (xRatio,yRatio,expected) in new[]{
                (.26f,.12f,rect),(.26f,.86f,left),(.74f,.12f,rect),(.74f,.86f,right),(.5f,.5f,rect)})
            {
                // Tap the same x at two heights on each sloping seam. Exactly one of
                // the three controls may accept a click after uGUI's rectangular pass.
                Vector2 point=RectTransformUtility.WorldToScreenPoint(null,controls.TransformPoint(
                    Rect.NormalizedToPoint(artBox,new Vector2(xRatio,yRatio))));
                foreach (var action in new[]{left,rect,right})
                {
                    var hit=action.GetComponent<BattleConsoleHitArea>();
                    bool inside=RectTransformUtility.RectangleContainsScreenPoint(action,point,null,hit.raycastPadding)
                        && hit.IsRaycastLocationValid(point,null);
                    Assert.That(inside,Is.EqualTo(action==expected),action.name+" at "+point);
                }
            }
            Rect titleBox=RelativeBox(rect,label.rectTransform),costBox=RelativeBox(rect,price.rectTransform);
            Assert.That(costBox.yMax,Is.LessThanOrEqualTo(titleBox.yMin+.1f));
            Assert.That(costBox.yMin,Is.GreaterThan(rect.rect.yMin));
            Assert.That(titleBox.yMax,Is.LessThan(rect.rect.yMax));
            Rect chip=RelativeBox(controls,wallet),center=RelativeBox(controls,rect);
            Assert.That(chip.yMin,Is.GreaterThanOrEqualTo(center.yMax-.1f));
            Assert.That(chip.center.x,Is.EqualTo(center.center.x).Within(.1f));
            Assert.That(RelativeBox(controls,purse).xMin,Is.GreaterThanOrEqualTo(RelativeBox(controls,(RectTransform)controls.Find("GoldCoin")).xMax-.1f));
        }

        private static Rect RelativeBox(Transform parent,RectTransform child)
        {
            var corners=new Vector3[4];
            child.GetWorldCorners(corners);
            Vector2 min=parent.InverseTransformPoint(corners[0]), max=parent.InverseTransformPoint(corners[2]);
            return Rect.MinMaxRect(min.x,min.y,max.x,max.y);
        }

        [TestCase(49,50)]
        [TestCase(279,280)]
        [TestCase(12499,12500)]
        public void KidnapUsesCurrentCostAndRespectsCooldownWithoutFlashingTheLowGoldSkin(int gold,int cost)
        {
            var hud=CreateHud();
            var state=new BattleHudPresentation.DisplayState {Gold=gold,KidnapCost=cost};
            var controls=CanvasRoot().Find("BattleControls");
            var action=controls.Find("Kidnap").GetComponent<Button>();
            var price=action.transform.Find("Price").GetComponent<Text>();
            var ready=controls.Find("KidnapReady").GetComponent<RawImage>();
            state.SetKidnapAvailability(true,true,true,false);
            hud.Render(state);
            Assert.That(action.interactable,Is.False);
            Assert.That(state.KidnapGoldShort,Is.True);
            Assert.That(price.text,Is.EqualTo(cost.ToString("N0")+" G"));
            Assert.That(price.color.r,Is.GreaterThan(price.color.g));
            Assert.That(ready.color.a,Is.Zero);
            state.Gold=cost;
            state.SetKidnapAvailability(true,true,true,false);
            hud.Render(state);
            Assert.That(action.interactable,Is.True);
            Assert.That(ready.color.a,Is.EqualTo(1));
            Assert.That((Color32)price.color, Is.EqualTo(new Color32(255,221,133,255)), "Gold text on the dark teal Kidnap face");
            state.SetKidnapAvailability(true,true,true,true);
            hud.Render(state);
            Assert.That(action.interactable,Is.False);
            Assert.That(ready.color.a,Is.EqualTo(1),"Only the click gate changes during cooldown.");
            state.KidnapCost=cost+10;
            state.SetKidnapAvailability(true,true,true,true);
            hud.Render(state);
            Assert.That(action.interactable,Is.False);
            Assert.That(ready.color.a,Is.Zero,"A real cost increase must remain visible during cooldown.");
        }

        [TestCase(12499,12500)]
        [TestCase(12500,12500)]
        [TestCase(12501,12500)]
        public void FullBoardKeepsKidnapCoinAndCurrentPriceButOnlyMissingGoldTurnsCoral(int gold,int cost)
        {
            var hud=CreateHud();
            var state=new BattleHudPresentation.DisplayState { Gold=gold,KidnapCost=cost };
            var controls=CanvasRoot().Find("BattleControls");
            var action=controls.Find("Kidnap").GetComponent<Button>();
            var label=action.transform.Find("Label").GetComponent<Text>();
            var price=action.transform.Find("Price").GetComponent<Text>();
            var coin=action.transform.Find("PriceCoin").GetComponent<RawImage>();
            var ready=controls.Find("KidnapReady").GetComponent<RawImage>();
            state.SetKidnapAvailability(true,false,true,false);
            hud.Render(state);
            Assert.That(state.KidnapBoardFull,Is.True);
            Assert.That(state.KidnapGoldShort,Is.EqualTo(gold<cost));
            Assert.That(action.interactable,Is.False);
            Assert.That(ready.color.a,Is.Zero);
            Assert.That(label.text,Is.EqualTo("왹져 납치"));
            foreach(char ch in "왹져납치") Assert.That(label.font.HasCharacter(ch),Is.True,"Missing Korean glyph: "+ch);
            Assert.That(price.text,Is.EqualTo(cost.ToString("N0")+" G"));
            Assert.That(coin.enabled,Is.True);
            Assert.That(coin.texture.name,Is.EqualTo("KidnapCoin"));
            Assert.That((Color32)price.color,Is.EqualTo(gold<cost ? new Color32(255,172,167,255) : new Color32(255,227,158,255)));
            state.SetKidnapAvailability(true,true,true,false);
            hud.Render(state);
            Assert.That(state.KidnapBoardFull,Is.False);
            Assert.That(action.interactable,Is.EqualTo(gold>=cost));
            Assert.That(ready.color.a,Is.EqualTo(gold>=cost ? 1f : 0f));
            Assert.That(price.text,Is.EqualTo(cost.ToString("N0")+" G"));
            Assert.That(coin.enabled,Is.True);
        }

        [Test]
        public void NeutrallyBlockedStatesNeverClaimAGoldShortage()
        {
            var hud=CreateHud();
            var state=new BattleHudPresentation.DisplayState { Gold=10,KidnapCost=50 };
            var action=CanvasRoot().Find("BattleControls/Kidnap").GetComponent<Button>();
            var price=action.transform.Find("Price").GetComponent<Text>();
            var coin=action.transform.Find("PriceCoin").GetComponent<RawImage>();
            foreach(string reason in new[]{"spectating","choice","stopped","no cost"})
            {
                state.IsSpectating=reason=="spectating";
                state.ChoiceActive=reason=="choice";
                state.SetKidnapAvailability(reason!="stopped",true,reason!="no cost",false);
                hud.Render(state);
                Assert.That(action.interactable,Is.False,reason);
                Assert.That(state.KidnapGoldShort||state.KidnapBoardFull,Is.False,reason);
                Assert.That((Color32)price.color,Is.EqualTo(new Color32(255,227,158,255)),reason);
            }
            state.Gold=100;
            state.SetKidnapAvailability(true,true,true,false);
            hud.Render(state);
            Assert.That(action.interactable,Is.True);
            Assert.That(price.text,Is.EqualTo("50 G"));
            Assert.That(coin.enabled,Is.True);
        }

        [Test]
        public void DisplayReadCacheAvoidsRepeatedReadsAndInvalidatesForChangedImmutableBalanceContext()
        {
            var first=new MyDefense.Battle.Runtime.BattleSessionContext("same-session","balance-v1","hash-v1","content-v1","battle-hash-v1",0);
            var next=new MyDefense.Battle.Runtime.BattleSessionContext("same-session","balance-v2","hash-v2","content-v2","battle-hash-v2",1);
            var cache=new BattlePresentationValueCache<int,int>();int reads=0;
            for(int frame=0;frame<120;frame++)Assert.That(cache.Get(first,1,()=>++reads),Is.EqualTo(1));
            Assert.That(cache.ReadCount,Is.EqualTo(1));Assert.That(cache.Get(first,2,()=>++reads),Is.EqualTo(2));
            Assert.That(cache.Get(next,2,()=>++reads),Is.EqualTo(3));cache.Clear();Assert.That(cache.Get(next,2,()=>++reads),Is.EqualTo(4));
            foreach(string property in new[]{"CanonicalBalanceVersion","CanonicalContentHash","BattleContentVersion","BattleContentHash"})
                Assert.That(typeof(MyDefense.Battle.Runtime.BattleSessionContext).GetProperty(property).GetSetMethod(true),Is.Null,property+" is immutable within a cached session.");
        }
    }
}
