using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using System.Collections.Generic;

public sealed class QuestClientContractTests
{
    [TestCase("{\"code\":\"QUEST_BALANCE_CAP\",\"message\":\"internal\"}", true)]
    [TestCase("{\"code\":\"QUEST_REQUEST_CONFLICT\"}", false)]
    [TestCase("{\"message\":\"QUEST_BALANCE_CAP\"}", false)]
    [TestCase("{\"code\":{}}", false)]
    [TestCase("{\"code\":409}", false)]
    [TestCase("QUEST_BALANCE_CAP", false)]
    [TestCase("{", false)]
    [TestCase(null, false)]
    public void OnlyExplicitQuestCapErrorsGetSpecialHandling(string error, bool expected)
        => Assert.AreEqual(expected, QuestClientContract.IsBalanceCap(error));

    [TestCase(0, "보상을 받았습니다.")]
    [TestCase(1, "이미 받은 보상입니다.")]
    [TestCase(2, "보유 한도 초과 · 재화를 사용한 뒤 다시 받아 주세요.")]
    public void ClaimNoticeSurvivesBoardReloadUntilNextOrdinaryRender(int tab, string notice)
    {
        var root = Object.Instantiate(Resources.Load<GameObject>("Prefabs/Lobby/Quest/QuestScreen"));
        try
        {
            var view = root.GetComponent<QuestUiView>();
            var controller = root.AddComponent<QuestController>();
            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            var cycle = new QuestCycleDto();
            typeof(QuestController).GetField("view", flags).SetValue(controller, view);
            typeof(QuestController).GetField("board", flags).SetValue(controller,
                new QuestBoardResponse { daily = cycle, weekly = cycle });
            var selected = typeof(QuestController).GetField("selectedTab", flags);
            selected.SetValue(controller, System.Enum.ToObject(selected.FieldType, tab));
            typeof(QuestController).GetMethod("RenderWithNotice", flags).Invoke(controller, new object[] { notice });
            Assert.AreEqual(notice, view.statusText.text);
            typeof(QuestController).GetMethod("Render", flags).Invoke(controller, null);
            Assert.IsEmpty(view.statusText.text);
        }
        finally { Object.DestroyImmediate(root); }
    }

    [TestCase("null")][TestCase("{}")][TestCase("{\"wallet\":null}")][TestCase("{")]
    public void MissingClaimContractIsRejected(string json)
    {
        Assert.IsNull(QuestClientContract.ReadClaim(json));
        Assert.IsNull(QuestClientContract.ReadBoard(json,"user"));
    }
    [TestCase("{\"rewardKey\":\"x\",\"reward\":{},\"wallet\":{}}")]
    [TestCase("{\"rewardKey\":\"x\",\"reward\":{\"gold\":0,\"universalPiece\":0,\"diamond\":0},\"wallet\":{\"gold\":0,\"diamond\":0}}")]
    public void OmittedCurrencyFieldsAreNotInterpretedAsZero(string json)=>Assert.IsNull(QuestClientContract.ReadClaim(json));
    [Test]
    public void ExplicitZeroCurrencyFieldsRemainValid()
    {
        const string zero="{\"gold\":0,\"universalPiece\":0,\"diamond\":0}";
        Assert.NotNull(QuestClientContract.ReadClaim("{\"rewardKey\":\"x\",\"reward\":"+zero+",\"wallet\":"+zero+"}"));
        Assert.IsNull(QuestClientContract.ReadBoard("{\"wallet\":{}}","user"));
    }
    [Test]
    public void LateQuestAccountCallbackReleasesOnlyItsOwnRequest()
    {
        var root=new GameObject("QuestGuard");
        try
        {
            var lobby=root.AddComponent<LobbyManager>();var controller=root.AddComponent<QuestController>();
            var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
            typeof(LobbyManager).GetField("currentUsername",flags).SetValue(lobby,"A");
            typeof(QuestController).GetField("lobby",flags).SetValue(controller,lobby);
            var guard=(System.Func<bool>)typeof(QuestController).GetMethod("RequestGuard",flags).Invoke(controller,null);
            typeof(QuestController).GetField("requesting",flags).SetValue(controller,true);
            typeof(LobbyManager).GetField("currentUsername",flags).SetValue(lobby,"B");
            Assert.IsFalse(guard());Assert.IsFalse((bool)typeof(QuestController).GetField("requesting",flags).GetValue(controller));
            var old=(System.Func<bool>)typeof(QuestController).GetMethod("RequestGuard",flags).Invoke(controller,null);
            var current=(System.Func<bool>)typeof(QuestController).GetMethod("RequestGuard",flags).Invoke(controller,null);
            typeof(QuestController).GetField("requesting",flags).SetValue(controller,true);
            Assert.IsFalse(old());Assert.IsTrue((bool)typeof(QuestController).GetField("requesting",flags).GetValue(controller));Assert.IsTrue(current());
            Object.DestroyImmediate(root);Assert.IsFalse(current());
        }
        finally{if(root!=null)Object.DestroyImmediate(root);}
    }
    [Test]
    public void QuestFailureReleasesLockAndDoesNotExposeServerJson()
    {
        var root=new GameObject("QuestFailure");
        try
        {
            var controller=root.AddComponent<QuestController>();var view=root.AddComponent<QuestUiView>();
            view.statusText=new GameObject("Status",typeof(RectTransform),typeof(Text)).GetComponent<Text>();view.statusText.transform.SetParent(root.transform);
            var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
            typeof(QuestController).GetField("view",flags).SetValue(controller,view);
            typeof(QuestController).GetField("requesting",flags).SetValue(controller,true);
            typeof(QuestController).GetMethod("Fail",flags).Invoke(controller,new object[]{"{server-internal-error}"});
            Assert.IsFalse((bool)typeof(QuestController).GetField("requesting",flags).GetValue(controller));
            StringAssert.DoesNotContain("server-internal",view.statusText.text);
        }
        finally{Object.DestroyImmediate(root);}
    }
    [TestCase("보상을 받았습니다.", false, "보상 수령 완료 · 목록 갱신 실패")]
    [TestCase("이미 받은 보상입니다.", false, "이미 받은 보상 · 목록 갱신 실패")]
    [TestCase("보유 한도 초과 · 재화를 사용한 뒤 다시 받아 주세요.", true, "보유 한도 초과로 미수령 · 목록 갱신 실패")]
    [TestCase(null, true, "수령 여부 미확인 · 다시 열어 확인하세요.")]
    public void FailedBoardReloadKeepsClaimOutcomeAndStaleRewardsLocked(string notice,bool reconcile,string expected)
    {
        var root=Object.Instantiate(Resources.Load<GameObject>("Prefabs/Lobby/Quest/QuestScreen"));
        try
        {
            root.SetActive(true);
            var view=root.GetComponent<QuestUiView>();
            var controller=root.AddComponent<QuestController>();
            var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
            var type=typeof(QuestController);
            type.GetField("view",flags).SetValue(controller,view);
            type.GetField("board",flags).SetValue(controller,new QuestBoardResponse
            {
                daily=new QuestCycleDto{quests=new[]{new QuestItemDto{completed=true,targetAmount=1,title="테스트"}}}
            });
            type.GetField("boardFresh",flags).SetValue(controller,true);
            type.GetField("reconcileClaimWallet",flags).SetValue(controller,reconcile);
            // No lobby in this fixture: exercise the same board failure path without sending HTTP.
            type.GetMethod("RequestBoard",flags).Invoke(controller,new object[]{notice});
            Assert.AreEqual(expected,view.statusText.text);
            type.GetMethod("Render",flags).Invoke(controller,null);
            Assert.AreEqual(expected,view.statusText.text);
            Assert.IsFalse((bool)type.GetField("boardFresh",flags).GetValue(controller));
            var buttons=view.questRoot.GetComponentsInChildren<Button>();
            Assert.IsNotEmpty(buttons);
            foreach(var button in buttons)Assert.IsFalse(button.interactable);
        }
        finally{Object.DestroyImmediate(root);}
    }
    [Test]
    public void InvalidQuestBoardCannotBecomeClaimable()
    {
        Assert.IsFalse(QuestClientContract.ValidBoard(null,"user"));
        Assert.IsFalse(QuestClientContract.ValidBoard(new QuestBoardResponse(),"user"));
        Assert.IsFalse(QuestClientContract.ValidWallet(new QuestWalletDto{gold=-1}));
        Assert.IsTrue(QuestClientContract.ValidClaim(new QuestClaimResponse{rewardKey="daily/one",reward=new QuestRewardDto(),wallet=new QuestWalletDto()}));
    }
    [UnityEngine.TestTools.UnityTest]
    public System.Collections.IEnumerator QuestHeaderDoesNotOverlapRewardsAndCloseReceivesPointer()
    {
        var canvas = new GameObject("QuestInputTest", typeof(Canvas), typeof(GraphicRaycaster));
        var eventObject = new GameObject("QuestEventTest", typeof(EventSystem));
        var cameraObject = new GameObject("QuestRenderTest", typeof(Camera));
        var target = new RenderTexture(1080, 1920, 24);
        try
        {
            var camera = cameraObject.GetComponent<Camera>();
            camera.enabled = false;
            camera.targetTexture = target;
            var testCanvas = canvas.GetComponent<Canvas>();
            testCanvas.renderMode = RenderMode.ScreenSpaceCamera;
            testCanvas.worldCamera = camera;
            testCanvas.planeDistance = 1f;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Prefabs/Lobby/Quest/QuestScreen.prefab");
            var instance = Object.Instantiate(prefab, canvas.transform);
            var view = instance.GetComponent<QuestUiView>();
            var shortcut = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Resources/Prefabs/Lobby/Quest/QuestShortcut.prefab"), canvas.transform).GetComponent<QuestShortcutView>();
            shortcut.gameObject.SetActive(false);
            var controller = canvas.AddComponent<QuestController>();
            const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            typeof(QuestController).GetField("view", flags).SetValue(controller, view);
            typeof(QuestController).GetField("shortcut", flags).SetValue(controller, shortcut);
            typeof(QuestController).GetMethod("WireEvents", flags).Invoke(controller, null);
            // Explicit rendering supplies Graphic depth even when the Game view is not focused.
            yield return null;
            Canvas.ForceUpdateCanvases();
            camera.Render();
            var header = (RectTransform)view.closeButton.transform.parent;
            Assert.That(header.offsetMax.y, Is.EqualTo(0f));
            var milestone = (RectTransform)view.milestoneRoot;
            Assert.That(view.questScrollRect.offsetMax.y, Is.LessThan(milestone.offsetMin.y - 10f));
            Assert.That(view.closeButton.GetComponent<RectTransform>().rect.height, Is.GreaterThanOrEqualTo(86f));
            var corners = new Vector3[4];
            view.closeButton.GetComponent<RectTransform>().GetWorldCorners(corners);
            var pointer = new PointerEventData(eventObject.GetComponent<EventSystem>())
            { position = RectTransformUtility.WorldToScreenPoint(camera, (corners[0] + corners[2]) * .5f) };
            var hits = new List<RaycastResult>();
            canvas.GetComponent<GraphicRaycaster>().Raycast(pointer, hits);
            Assert.That(hits, Is.Not.Empty);
            Assert.That(hits[0].gameObject.GetComponentInParent<Button>(), Is.SameAs(view.closeButton));
            // Request-in-flight cannot disable close; pointer click reaches the real controller handler.
            typeof(QuestController).GetMethod("SetBusy", flags).Invoke(controller, new object[] { true });
            ExecuteEvents.Execute(view.closeButton.gameObject, pointer, ExecuteEvents.pointerClickHandler);
            Assert.That(instance.activeSelf, Is.False);
            instance.SetActive(true);
            ExecuteEvents.Execute(view.closeButton.gameObject, pointer, ExecuteEvents.pointerClickHandler);
            Assert.That(instance.activeSelf, Is.False);
        }
        finally
        {
            Object.DestroyImmediate(canvas);
            Object.DestroyImmediate(eventObject);
            Object.DestroyImmediate(cameraObject);
            target.Release();
            Object.DestroyImmediate(target);
        }
    }

    [Test]
    public void CountClaimable_IncludesQuestAndMilestoneRewards()
    {
        var cycle = new QuestCycleDto
        {
            quests = new[]
            {
                new QuestItemDto { completed = true, claimed = false },
                new QuestItemDto { completed = true, claimed = true },
                new QuestItemDto { completed = false, claimed = false }
            },
            milestones = new[]
            {
                new QuestMilestoneDto { unlocked = true, claimed = false },
                new QuestMilestoneDto { unlocked = false, claimed = false }
            }
        };

        Assert.That(QuestClientContract.CountClaimable(cycle), Is.EqualTo(2));
    }

    [Test]
    public void CountClaimable_IncludesCompletedUnclaimedAchievements()
    {
        var achievements = new[]
        {
            new QuestAchievementDto { completed = true, claimed = false },
            new QuestAchievementDto { completed = true, claimed = true },
            new QuestAchievementDto { completed = false, claimed = false }
        };

        Assert.That(QuestClientContract.CountClaimable(achievements), Is.EqualTo(1));
    }

    [Test]
    public void FormatReward_UsesPlayerFacingCurrencyNames()
    {
        string value = QuestClientContract.FormatReward(new QuestRewardDto
        {
            gold = 1000, universalPiece = 10, diamond = 300
        });

        Assert.That(value, Does.Contain("Gold 1,000"));
        Assert.That(value, Does.Contain("왹져 DNA 10"));
        Assert.That(value, Does.Contain("Gem 300"));
    }

    [Test]
    public void FormatProgress_ClampsDisplayAtTarget()
    {
        Assert.That(QuestClientContract.FormatProgress(120, 100), Is.EqualTo("100 / 100"));
    }

    [Test]
    public void FormatReset_UsesServerTimeInsteadOfDeviceClock()
    {
        string value = QuestClientContract.FormatReset(
            "2026-09-03T00:00:00+09:00",
            "2026-09-02T22:30:00+09:00");

        Assert.That(value, Is.EqualTo("1시간 30분 후"));
    }

    [Test]
    public void FormatReset_InvalidServerTimeFallsBackToServerLabel()
    {
        Assert.That(QuestClientContract.FormatReset("2026-09-03T00:00:00+09:00", "invalid"),
            Is.EqualTo("서버 기준"));
    }

    [Test]
    public void QuestPrefabs_HaveAllRequiredReferences()
    {
        var screen = AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>(
            "Assets/Resources/Prefabs/Lobby/Quest/QuestScreen.prefab");
        var shortcut = AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>(
            "Assets/Resources/Prefabs/Lobby/Quest/QuestShortcut.prefab");

        Assert.That(screen, Is.Not.Null);
        Assert.That(shortcut, Is.Not.Null);
        QuestUiView view = screen.GetComponent<QuestUiView>();
        QuestShortcutView shortcutView = shortcut.GetComponent<QuestShortcutView>();
        Assert.That(view, Is.Not.Null);
        Assert.That(view.closeButton, Is.Not.Null);
        Assert.That(view.dailyTabButton, Is.Not.Null);
        Assert.That(view.weeklyTabButton, Is.Not.Null);
        Assert.That(view.achievementTabButton, Is.Not.Null);
        Assert.That(view.activitySlider, Is.Not.Null);
        Assert.That(view.milestoneTemplate, Is.Not.Null);
        Assert.That(view.questTemplate, Is.Not.Null);
        Assert.That(view.questScrollRect, Is.Not.Null);
        Assert.That(shortcutView, Is.Not.Null);
        Assert.That(shortcutView.button, Is.Not.Null);
    }
}
