using System.Linq;
using MyDefense.Auth;
using MyDefense.Tutorial;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public sealed class LobbyMidnightSecondaryUiTests
{
    private GameObject root;
    [SetUp]public void SetUp()
    {
        root=new GameObject("SecondaryUiTest",typeof(RectTransform),typeof(Canvas));
        root.GetComponent<Canvas>().renderMode=RenderMode.WorldSpace;
        ((RectTransform)root.transform).sizeDelta=new Vector2(1080,1920);
    }
    [TearDown]public void TearDown(){Object.DestroyImmediate(root);}
    private T Load<T>(string path)where T:Component
    {
        var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);Assert.NotNull(prefab);
        return Object.Instantiate(prefab,root.transform).GetComponent<T>();
    }
    [TestCase(false)][TestCase(true)]
    public void SharedButtonPreservesStateCallbacksAndFirstText(bool enabled)
    {
        var button=ShopCatalogView.Button(root.transform,"Action","실제 값",0,0,1,1);
        var text=button.GetComponentInChildren<Text>();button.interactable=enabled;
        int calls=0;button.onClick.AddListener(()=>calls++);var colors=button.colors;
        MidnightSecondaryPresentation.Button(button,true);int count=button.transform.childCount;
        MidnightSecondaryPresentation.Button(button,true);
        Assert.AreEqual(count,button.transform.childCount);Assert.AreSame(text,button.GetComponentInChildren<Text>());
        Assert.AreEqual("실제 값",text.text);Assert.AreEqual(enabled,button.interactable);Assert.AreEqual(colors,button.colors);
        button.onClick.Invoke();Assert.AreEqual(1,calls);Assert.IsTrue(((LobbyNeonGraphic)button.targetGraphic).HasMidnightButtonGloss);
    }
    [TestCase(1440)][TestCase(1920)][TestCase(2340)]
    public void DetailKeepsPortraitReferencesAndActualCosts(int height)
    {
        ((RectTransform)root.transform).sizeDelta=new Vector2(1080,height);
        var view=Load<AlienDetailController>("Assets/Prefabs/Alien/AlienDetailScreen.prefab");
        var portrait=view.alienImage;var sprite=portrait.sprite;var upgrade=view.upgradeButton;var back=view.backButton;
        view.goldText.text="Gold 123 / 456";upgrade.interactable=false;
        MidnightSecondaryPresentation.Detail(view);int count=view.GetComponentsInChildren<Transform>(true).Length;
        MidnightSecondaryPresentation.Detail(view);Canvas.ForceUpdateCanvases();
        Assert.AreSame(portrait,view.alienImage);Assert.AreSame(sprite,portrait.sprite);
        Assert.AreSame(upgrade,view.upgradeButton);Assert.AreSame(back,view.backButton);
        Assert.AreEqual("Gold 123 / 456",view.goldText.text);Assert.IsFalse(upgrade.interactable);
        Assert.AreEqual(count,view.GetComponentsInChildren<Transform>(true).Length);
        Assert.AreEqual(1,view.transform.Find("MidnightOpaqueBackdrop").GetComponent<Image>().color.a);
        Assert.Greater(((RectTransform)upgrade.transform).rect.height,75);
        Assert.Less(view.errorText.rectTransform.anchorMax.y,((RectTransform)upgrade.transform).anchorMin.y);
    }
    [TestCase(1440)][TestCase(1920)][TestCase(2340)]
    public void BreedingRetainsStatesTemplatesAndScrollableCandidates(int height)
    {
        ((RectTransform)root.transform).sizeDelta=new Vector2(1080,height);
        var view=Load<MythicBreedingUiView>("Assets/Resources/Prefabs/Lobby/MythicBreeding/MythicBreedingScreen.prefab");
        view.primaryActionButton.interactable=false;view.accelerateButton.gameObject.SetActive(false);
        var template=view.candidateButtonTemplate;var text=template.GetComponentInChildren<Text>(true);
        view.ApplyMidnightPresentation();int count=view.GetComponentsInChildren<Transform>(true).Length;
        view.ApplyMidnightPresentation();Canvas.ForceUpdateCanvases();
        Assert.AreEqual(count,view.GetComponentsInChildren<Transform>(true).Length);
        Assert.AreSame(template,view.candidateButtonTemplate);Assert.AreSame(text,template.GetComponentInChildren<Text>(true));
        Assert.IsFalse(view.primaryActionButton.interactable);Assert.IsFalse(view.accelerateButton.gameObject.activeSelf);
        Assert.IsFalse(template.gameObject.activeSelf);Assert.IsTrue(view.candidateRoot.GetComponentInParent<ScrollRect>().vertical);
        Assert.Greater(((RectTransform)view.candidateRoot.GetComponentInParent<ScrollRect>().transform).rect.height,450);
        Assert.AreEqual(4,view.candidateRoot.GetComponent<GridLayoutGroup>().constraintCount);
        Assert.AreEqual(1,view.combinationPanel.transform.Find("MidnightOpaqueBackdrop").GetComponent<Image>().color.a);
        var tableScroll=(RectTransform)view.combinationText.GetComponentInParent<ScrollRect>(true).transform;
        var tableTitle=(RectTransform)view.combinationPanel.transform.Find("Title");
        Assert.Less(tableScroll.anchorMax.y,tableTitle.anchorMin.y);
        Assert.Less(tableScroll.anchorMax.y,((RectTransform)view.combinationCloseButton.transform).anchorMin.y);
        Assert.Greater(tableScroll.rect.height,900);
        var candidate=Object.Instantiate(template,view.candidateRoot);candidate.gameObject.SetActive(true);candidate.interactable=false;
        view.StyleSelection(candidate,true);Assert.IsFalse(candidate.interactable);
        Assert.AreEqual(MidnightLobbyTheme.Accent,candidate.GetComponentInChildren<Text>().color);
    }
    [TestCase(false)][TestCase(true)]
    public void TutorialStylingKeepsProgressAndControls(bool busy)
    {
        var view=TutorialView.Build(root.transform);view.bodyText.text="실제 안내";
        view.primaryButton.interactable=!busy;view.verifyButton.gameObject.SetActive(false);
        var primary=view.primaryButton;var label=primary.GetComponentInChildren<Text>();int calls=0;primary.onClick.AddListener(()=>calls++);
        view.ApplyMidnightPresentation();int count=view.GetComponentsInChildren<Transform>(true).Length;view.ApplyMidnightPresentation();
        Assert.AreEqual(count,view.GetComponentsInChildren<Transform>(true).Length);
        Assert.AreEqual("실제 안내",view.bodyText.text);Assert.AreSame(label,primary.GetComponentInChildren<Text>());
        Assert.AreEqual(!busy,primary.interactable);Assert.IsFalse(view.verifyButton.gameObject.activeSelf);
        primary.onClick.Invoke();Assert.AreEqual(1,calls);
    }
    [TestCase(false)][TestCase(true)]
    public void AuthStyleKeepsProviderAvailabilityAndCallback(bool busy)
    {
        var view=Load<AuthStartupView>(AuthStartupAssetBuilder.PrefabPath);
        view.SetState("실제 상태",busy,1,true);view.SetProviderAvailability(false,true);
        bool start=view.startButton.interactable;var group=view.GetComponent<CanvasGroup>();bool ignore=group.ignoreParentGroups;
        var text=view.startLabel;int calls=0;view.startButton.onClick.AddListener(()=>calls++);
        MidnightLobbyPresentation.StyleAuth(view);int count=view.GetComponentsInChildren<Transform>(true).Length;MidnightLobbyPresentation.StyleAuth(view);
        Assert.AreEqual(count,view.GetComponentsInChildren<Transform>(true).Length);
        Assert.AreEqual("실제 상태",view.status.text);Assert.AreSame(text,view.startLabel);
        Assert.AreEqual(start,view.startButton.interactable);Assert.IsFalse(view.googleButton.interactable);Assert.IsTrue(view.appleButton.interactable);
        Assert.AreEqual(ignore,group.ignoreParentGroups);view.startButton.onClick.Invoke();Assert.AreEqual(1,calls);
    }
    [TestCase(false)][TestCase(true)]
    public void PreviewUsesProductionViewWithoutAuthenticationController(bool loading)
    {
        var view=AuthStartupAssetBuilder.CreateMidnightPreview(root.transform,loading);Assert.NotNull(view);
        Assert.AreEqual("AuthPreview_NO_HTTP",view.name);
        Assert.IsNull(view.GetComponent<AuthStartupController>());Assert.IsNull(view.GetComponent<AuthAccountPanel>());
        Assert.AreSame(Resources.Load<StartupTheme>("Auth/StartupTheme"),view.theme);
        Assert.IsTrue(view.status.text.Contains("미리보기"));Assert.IsTrue(view.notice.text.Contains("계정 변경 없음"));
        Assert.IsTrue(view.GetComponentsInChildren<Button>(true).All(b=>!b.interactable&&b.onClick.GetPersistentEventCount()==0));
        Assert.IsTrue(((LobbyNeonGraphic)view.startButton.targetGraphic).HasMidnightButtonGloss);
    }
    [TestCase(false)][TestCase(true)]
    public void AuthAndTutorialGraphicPanelsUseSeparateOpaqueBackdrop(bool tutorial)
    {
        Transform panel;
        if(tutorial)
        {
            var view=TutorialView.Build(root.transform);view.ApplyMidnightPresentation();
            panel=view.titleText.transform.parent;
        }
        else
        {
            var view=Load<AuthStartupView>(AuthStartupAssetBuilder.PrefabPath);view.ApplyMidnightPresentation();
            panel=view.startButton.transform.parent;
        }
        Assert.NotNull(panel.GetComponent<LobbyNeonGraphic>());
        Assert.IsNull(panel.GetComponent<Image>(),"Do not add a second Graphic to a neon panel.");
        int count=panel.childCount;MidnightSecondaryPresentation.Panel(panel.gameObject,true);
        Assert.AreEqual(count,panel.childCount);
        var background=panel.Find("MidnightOpaqueBackdrop");Assert.AreEqual(0,background.GetSiblingIndex());
        var frame=panel.Find("LobbyNeonFrame");Assert.Greater(frame.GetSiblingIndex(),background.GetSiblingIndex());
        Assert.AreEqual(1,frame.GetComponent<LobbyNeonGraphic>().color.a);
        var image=background.GetComponent<Image>();Assert.AreEqual(1,image.color.a);Assert.IsTrue(image.raycastTarget);
        Assert.AreEqual(Vector2.zero,((RectTransform)background).anchorMin);
        Assert.AreEqual(Vector2.one,((RectTransform)background).anchorMax);
        Assert.AreEqual(1,background.GetComponents<Graphic>().Length);
    }
    [TestCase(1440)][TestCase(1920)][TestCase(2340)]
    public void AuthMascotSubtitleAndEntryPanelHaveSeparateBounds(int height)
    {
        ((RectTransform)root.transform).sizeDelta=new Vector2(1080,height);
        var view=Load<AuthStartupView>(AuthStartupAssetBuilder.PrefabPath);
        view.ApplyMidnightPresentation();Canvas.ForceUpdateCanvases();
        var mascot=view.mascot.rectTransform;var subtitle=view.subtitle.rectTransform;
        var panel=(RectTransform)view.startButton.transform.parent;
        Assert.Greater(mascot.anchorMin.y,subtitle.anchorMax.y);
        Assert.Greater(subtitle.anchorMin.y,panel.anchorMax.y);
        Assert.Less(mascot.anchorMax.y,view.title.rectTransform.anchorMin.y);
        Assert.Less(mascot.anchorMax.y,view.logo.rectTransform.anchorMin.y);
        var mascotCorners=new Vector3[4];var subtitleCorners=new Vector3[4];var panelCorners=new Vector3[4];
        mascot.GetWorldCorners(mascotCorners);subtitle.GetWorldCorners(subtitleCorners);panel.GetWorldCorners(panelCorners);
        Assert.Greater(mascotCorners[0].y,subtitleCorners[1].y);
        Assert.Greater(subtitleCorners[0].y,panelCorners[1].y);
    }
}
