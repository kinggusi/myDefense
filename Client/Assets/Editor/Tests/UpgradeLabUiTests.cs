using AlienUpgrade.Core;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class UpgradeLabUiTests
{
    private GameObject canvasObject;
    [SetUp]public void SetUp()
    {
        canvasObject=new GameObject("UpgradeLabTests",typeof(RectTransform),typeof(Canvas));
        canvasObject.GetComponent<Canvas>().renderMode=RenderMode.WorldSpace;
        ((RectTransform)canvasObject.transform).sizeDelta=new Vector2(1080,1920);
    }
    [TearDown]public void TearDown()=>Object.DestroyImmediate(canvasObject);
    [TestCase("{")][TestCase("null")][TestCase("{}")]
    public void MalformedStatusReleasesRequestAndAllowsClosing(string json)
    {
        var view=UpgradeLabPreviewMenu.CreatePreview(canvasObject.transform,0);
        var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
        var flow=(AlienUpgradeFlow)typeof(AlienDetailController).GetField("flow",flags).GetValue(view);
        flow.BeginStatusRequest(1);
        typeof(AlienDetailController).GetMethod("HandleStatusResponse",flags).Invoke(view,new object[]{json,1L});
        Assert.IsFalse(flow.IsRequesting);Assert.IsTrue(flow.CanClose);Assert.IsTrue(view.backButton.interactable);
        Assert.IsFalse(string.IsNullOrEmpty(flow.ErrorMessage));
    }
    [Test]
    public void NewUnitStatusFailureCannotReusePreviousUnitsUpgradeEligibility()
    {
        var view=UpgradeLabPreviewMenu.CreatePreview(canvasObject.transform,0);
        var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
        var flow=(AlienUpgradeFlow)typeof(AlienDetailController).GetField("flow",flags).GetValue(view);
        flow.CompleteStatus(UpgradeLabPreviewMenu.FixtureFor(0));Assert.IsTrue(flow.View.CanUpgrade);
        flow.BeginStatusRequest(2);
        typeof(AlienDetailController).GetMethod("HandleStatusResponse",flags).Invoke(view,new object[]{"{}",2L});
        Assert.IsFalse(flow.CanStartUpgrade());Assert.IsFalse(view.upgradeButton.interactable);Assert.IsTrue(flow.CanClose);
    }
    [TestCase("requiredGold")][TestCase("gold")][TestCase("canUpgrade")][TestCase("owned")][TestCase("currentAtk")]
    public void MissingStatusFieldsCannotBecomeFreeUpgrade(string field)
    {
        var view=UpgradeLabPreviewMenu.CreatePreview(canvasObject.transform,0);
        var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
        var flow=(AlienUpgradeFlow)typeof(AlienDetailController).GetField("flow",flags).GetValue(view);
        var dto=UpgradeLabPreviewMenu.FixtureFor(0);var json=Newtonsoft.Json.Linq.JObject.Parse(JsonUtility.ToJson(dto));json.Remove(field);
        flow.BeginStatusRequest(dto.alienId);
        typeof(AlienDetailController).GetMethod("HandleStatusResponse",flags).Invoke(view,new object[]{json.ToString(),dto.alienId});
        Assert.IsFalse(flow.CanStartUpgrade());Assert.IsTrue(flow.CanClose);
    }
    [Test]
    public void LateStatusForReplacedAccountReleasesLockWithoutChangingStats()
    {
        var view=UpgradeLabPreviewMenu.CreatePreview(canvasObject.transform,0);
        var other=new GameObject("DifferentSession").AddComponent<MyDefense.Auth.AuthSession>();
        try
        {
            var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
            var flow=(AlienUpgradeFlow)typeof(AlienDetailController).GetField("flow",flags).GetValue(view);
            double attack=flow.View.Attack;flow.BeginStatusRequest(1);
            bool accepted=(bool)typeof(AlienDetailController).GetMethod("AcceptRequest",flags).Invoke(view,new object[]{0,other,0});
            Assert.IsFalse(accepted);Assert.IsFalse(flow.IsRequesting);Assert.IsTrue(flow.CanClose);Assert.AreEqual(attack,flow.View.Attack);
        }
        finally{Object.DestroyImmediate(other.gameObject);}
    }

    [TestCase(1440,false)][TestCase(1920,false)][TestCase(2340,false)]
    [TestCase(1440,true)][TestCase(1920,true)][TestCase(2340,true)]
    public void ConditionalMaterialCardsAndStatsDoNotOverlapAtMobileRatios(int height,bool growthNeeded)
    {
        ((RectTransform)canvasObject.transform).sizeDelta=new Vector2(1080,height);
        var view=UpgradeLabPreviewMenu.CreatePreview(canvasObject.transform,growthNeeded?7:4);Canvas.ForceUpdateCanvases();
        var root=view.transform;var stats=(RectTransform)root.Find("UpgradeLabStats");var materials=(RectTransform)root.Find("UpgradeLabMaterials");
        Assert.Greater(stats.anchorMin.y,materials.anchorMax.y);
        Assert.Greater(materials.anchorMin.y,((RectTransform)view.upgradeButton.transform).anchorMax.y);
        Assert.Less(view.errorText.rectTransform.anchorMax.y,((RectTransform)view.upgradeButton.transform).anchorMin.y);
        for(int i=0;i<3;i++)
        {
            var card=(RectTransform)materials.Find("MaterialCard"+i);Assert.NotNull(card);
            Assert.Greater(card.rect.width,150);Assert.Greater(card.rect.height,140);
            Assert.AreEqual(i<2||growthNeeded,card.gameObject.activeSelf);
            if(i>0&&card.gameObject.activeSelf)Assert.Less(((RectTransform)materials.Find("MaterialCard"+(i-1))).anchorMax.x,card.anchorMin.x);
        }
        for(int i=0;i<4;i++)Assert.NotNull(stats.Find("StatNext"+i));
        Assert.IsNull(materials.Find("MaterialCard3"));
        var holdings=(RectTransform)root.Find("UpgradeLabHoldings");
        Assert.AreSame(holdings,view.universalPieceText.transform.parent);
        Assert.Less(holdings.anchorMax.y,stats.anchorMin.y);
        Assert.Greater(holdings.anchorMin.y,((RectTransform)root.Find("UpgradeLabMaterialsHeading")).anchorMax.y);
        Assert.Greater(holdings.rect.height,40);
        Assert.IsFalse(materials.Find("MaterialCard0/SubstitutionText").gameObject.activeSelf);
        var unitIcon=holdings.Find("UnitPiecesIcon").GetComponent<Image>();var dnaIcon=holdings.Find("DnaIcon").GetComponent<Image>();
        Assert.AreSame(MidnightShopIconAtlas.Get(MidnightShopIconAtlas.Icon.Shards),unitIcon.sprite);
        Assert.AreSame(MidnightShopIconAtlas.Get(MidnightShopIconAtlas.Icon.Dna),dnaIcon.sprite);
        foreach(var icon in new[]{unitIcon,dnaIcon}){Assert.IsTrue(icon.preserveAspect);Assert.IsFalse(icon.raycastTarget);Assert.IsTrue(icon.enabled);}
        Assert.Less(unitIcon.rectTransform.anchorMax.x,((RectTransform)holdings.Find("UnitPiecesOwned")).anchorMin.x);
        Assert.Less(dnaIcon.rectTransform.anchorMax.x,view.universalPieceText.rectTransform.anchorMin.x);
        Assert.Greater(((RectTransform)view.upgradeButton.transform).rect.height,90);
        Assert.IsFalse(root.Find("UpgradeLabHero").GetComponent<RawImage>().raycastTarget);
    }

    [Test]
    public void ProductionPortraitIsCatalogBoundAndMissingPortraitHasExplicitFallback()
    {
        var ready=UpgradeLabPreviewMenu.CreatePreview(canvasObject.transform,0);
        var catalog=Resources.Load<LobbyUnitPortraitCatalog>(LobbyUnitPortraitCatalog.ResourcePath);Assert.NotNull(catalog);
        Assert.AreSame(catalog.Find(1,"LEGEND"),ready.alienImage.sprite);Assert.IsTrue(ready.alienImage.enabled);
        Assert.IsFalse(ready.transform.Find("UpgradeLabPortraitFallback").gameObject.activeSelf);
        var missing=UpgradeLabPreviewMenu.CreatePreview(canvasObject.transform,3);
        Assert.IsFalse(missing.alienImage.enabled);Assert.IsTrue(missing.transform.Find("UpgradeLabPortraitFallback").gameObject.activeSelf);
        Assert.IsTrue(missing.transform.Find("UpgradeLabPortraitNotice").gameObject.activeSelf);
    }

    [Test]
    public void RepeatedPresentationKeepsReferencesCallbacksAndObjectCount()
    {
        var view=UpgradeLabPreviewMenu.CreatePreview(canvasObject.transform,0);var button=view.upgradeButton;var portrait=view.alienImage;
        var sprite=portrait.sprite;int calls=0;button.onClick.AddListener(()=>calls++);
        view.goldText.text="9,876 / 543";button.interactable=false;
        UpgradeLabPresentation.Apply(view);int count=view.GetComponentsInChildren<Transform>(true).Length;UpgradeLabPresentation.Apply(view);
        Assert.AreEqual(count,view.GetComponentsInChildren<Transform>(true).Length);
        Assert.AreSame(button,view.upgradeButton);Assert.AreSame(portrait,view.alienImage);Assert.AreSame(sprite,portrait.sprite);
        Assert.AreEqual("9,876 / 543",view.goldText.text);Assert.IsFalse(button.interactable);
        button.onClick.Invoke();Assert.AreEqual(1,calls);
    }

    [Test]
    public void SerializedHeroContentDrawsAboveGeneratedPlatesOnFirstAndRepeatedApply()
    {
        var view=UpgradeLabPreviewMenu.CreatePreview(canvasObject.transform,0);
        for(int i=0;i<2;i++)
        {
            UpgradeLabPresentation.Apply(view);
            Assert.Greater(view.backButton.transform.GetSiblingIndex(),view.transform.Find("UpgradeLabHeader").GetSiblingIndex());
            Assert.Greater(view.gradeText.transform.GetSiblingIndex(),view.transform.Find("UpgradeLabGradePlate").GetSiblingIndex());
            Assert.Greater(view.levelText.transform.GetSiblingIndex(),view.transform.Find("UpgradeLabLevelPlate").GetSiblingIndex());
        }
    }

    [Test]
    public void RenderingDifferentAlienCannotReusePreviousPortrait()
    {
        var view=UpgradeLabPreviewMenu.CreatePreview(canvasObject.transform,0);Assert.IsTrue(view.alienImage.enabled);
        var flow=new AlienUpgradeFlow();flow.CompleteStatus(new AlienUpgradeStatusDto{alienId=1,grade="NORMAL",alienName="NORMAL 1",currentLevel=1,maxLevel=50});
        UpgradeLabPresentation.Render(view,flow.View);
        Assert.AreSame(view.placeholderSprite,view.alienImage.sprite);Assert.IsFalse(view.alienImage.enabled);
        Assert.IsTrue(view.transform.Find("UpgradeLabPortraitNotice").gameObject.activeSelf);
    }

    [Test]
    public void CurrentAndNextValuesComeFromDtoWithFourDigitSpeedPrecision()
    {
        var view=UpgradeLabPreviewMenu.CreatePreview(canvasObject.transform,0);var flow=new AlienUpgradeFlow();
        flow.CompleteStatus(new AlienUpgradeStatusDto{alienId=1,grade="LEGEND",alienName="Actual Name",currentLevel=9,maxLevel=50,
            currentAtk=123.45,currentAtkSpeed=1.0050,currentMp=77.89,currentRange=3.125,nextStatsAvailable=true,nextLevel=10,
            nextAtk=140.12,nextAtkSpeed=1.0055,nextMp=79.12,nextRange=3.125,gold=7654,requiredGold=432,universalPiece=3,requiredUniversalPiece=2,currentPieces=1,requiredPieces=3});
        UpgradeLabPresentation.Render(view,flow.View);
        Assert.AreEqual("Actual Name",view.alienNameText.text);Assert.AreEqual("123.45",view.attackText.text);
        Assert.AreEqual("1.005",view.attackSpeedText.text);Assert.AreEqual("1.0055",view.transform.Find("UpgradeLabStats/StatNext1").GetComponent<Text>().text);
        Assert.AreEqual("7,654 / 432",view.goldText.text);Assert.AreEqual("공용 왹져DNA 3개",view.universalPieceText.text);
        Assert.AreEqual("4 / 3",view.piecesText.text);
        Assert.AreEqual(UpgradeLabPresentation.Cyan,view.piecesText.color,"DNA can cover the missing unit pieces.");
        Assert.AreEqual(MidnightLobbyTheme.Ink,view.transform.Find("UpgradeLabStats/StatNext2").GetComponent<Text>().color,"Unchanged range is not highlighted as an increase.");
    }

    [Test]
    public void LegacyResponseClearsPreviewAndMaxDoesNotAdvertiseNextLevel()
    {
        var view=UpgradeLabPreviewMenu.CreatePreview(canvasObject.transform,0);var flow=new AlienUpgradeFlow();
        flow.CompleteStatus(new AlienUpgradeStatusDto{alienId=1,currentLevel=10,maxLevel=50,nextStatsAvailable=false});
        UpgradeLabPresentation.Render(view,flow.View);
        Assert.AreEqual("—",view.transform.Find("UpgradeLabStats/StatNext0").GetComponent<Text>().text);
        Assert.IsFalse(view.transform.Find("UpgradeLabStats/StatArrow0").gameObject.activeSelf);
        Assert.IsFalse(view.levelText.text.Contains("→"));
        var max=UpgradeLabPreviewMenu.CreatePreview(canvasObject.transform,2);
        Assert.IsTrue(max.levelText.text.Contains("MAX"));Assert.IsFalse(max.upgradeButton.interactable);
        Assert.IsTrue(((UpgradeLabGraphic)max.upgradeButton.targetGraphic).Disabled);
    }

    [Test]
    public void PrimaryButtonHasSymmetricHexBevelAndPointerFeedbackWithoutClickSideEffects()
    {
        var view=UpgradeLabPreviewMenu.CreatePreview(canvasObject.transform,0);var graphic=(UpgradeLabGraphic)view.upgradeButton.targetGraphic;
        Canvas.ForceUpdateCanvases();
        Assert.AreEqual(UpgradeLabGraphic.Surface.PrimaryButton,graphic.Kind);
        Vector2[] points=UpgradeLabGraphic.Outline(new Rect(0,0,800,150),true);Assert.AreEqual(6,points.Length);
        Assert.AreEqual(points[0].x,800-points[1].x,.001f);Assert.AreEqual(75,points[2].y);Assert.AreEqual(75,points[5].y);
        var events=new GameObject("TestEventSystem",typeof(EventSystem));events.transform.SetParent(canvasObject.transform);
        var pointer=new PointerEventData(events.GetComponent<EventSystem>());var feedback=view.upgradeButton.GetComponent<UpgradeLabButtonFeedback>();
        feedback.OnPointerDown(pointer);Assert.IsTrue(graphic.Pressed);
        feedback.OnPointerUp(pointer);Assert.IsFalse(graphic.Pressed);
        view.upgradeButton.interactable=false;feedback.Refresh();feedback.OnPointerDown(pointer);
        Assert.IsFalse(graphic.Pressed);Assert.IsTrue(graphic.Disabled);
        view.upgradeButton.interactable=true;feedback.Refresh();
        using(var helper=new VertexHelper())
        {
            typeof(UpgradeLabGraphic).GetMethod("OnPopulateMesh",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance,
                null,new[]{typeof(VertexHelper)},null).Invoke(graphic,new object[]{helper});
            // Hex construction: shadow/rim/recess (3*6), bevel (6*4), face (6),
            // inner rim (6*4) = 72 vertices. Four nonempty clipped glass polygons
            // (cap, broad reflection and two diagonals) need at least 3 each.
            Assert.GreaterOrEqual(helper.currentVertCount,72+4*3);
            UIVertex shadow=UIVertex.simpleVert,rim=UIVertex.simpleVert,recess=UIVertex.simpleVert,
                bevel=UIVertex.simpleVert,face=UIVertex.simpleVert,faceBottom=UIVertex.simpleVert;
            helper.PopulateUIVertex(ref shadow,0);helper.PopulateUIVertex(ref rim,6);
            helper.PopulateUIVertex(ref recess,12);helper.PopulateUIVertex(ref bevel,18);
            helper.PopulateUIVertex(ref face,42);helper.PopulateUIVertex(ref faceBottom,45);
            Assert.Less(shadow.color.a,255,"Drop shadow must be translucent.");
            Assert.Greater(rim.position.y,recess.position.y);
            Assert.Greater(recess.position.y,bevel.position.y);
            Assert.Greater(bevel.position.y,face.position.y,"Face must be inset beneath the bevel.");
            Assert.Greater(face.color.g,faceBottom.color.g,"Normal cyan face has a vertical light gradient.");
            bool translucentReflection=false;
            for(int i=72;i<helper.currentVertCount;i++)
            {var vertex=UIVertex.simpleVert;helper.PopulateUIVertex(ref vertex,i);translucentReflection|=vertex.color.a>0&&vertex.color.a<255;}
            Assert.IsTrue(translucentReflection,"Glass reflections must blend over, not replace, the face.");
        }
    }

    [TestCase(0)][TestCase(1)][TestCase(2)][TestCase(3)]
    [TestCase(4)][TestCase(5)][TestCase(6)][TestCase(7)]
    public void PreviewNeverBindsProductionControllerCommands(int state)
    {
        var view=UpgradeLabPreviewMenu.CreatePreview(canvasObject.transform,state);
        Assert.IsFalse(view.enabled);Assert.IsNull(view.lobbyManager);Assert.IsNull(view.sharedStatusBar);Assert.IsNull(view.bottomNavigation);
        foreach(var button in view.GetComponentsInChildren<Button>(true))Assert.AreEqual(0,button.onClick.GetPersistentEventCount());
        Assert.IsTrue(view.errorText.text.Contains("미리보기"));Assert.IsTrue(view.errorText.text.Contains("재화 소비 없음"));
        view.upgradeButton.onClick.Invoke();Assert.IsTrue(view.errorText.text.Contains("서버 요청 없음"));
    }

    [Test]
    public void DisabledPrimaryLabelIsReadableAndRestoresDarkLabelWhenEnabled()
    {
        var view=UpgradeLabPreviewMenu.CreatePreview(canvasObject.transform,1);
        var button=view.upgradeButton;var label=button.GetComponentInChildren<Text>();
        var feedback=button.GetComponent<UpgradeLabButtonFeedback>();
        Assert.IsFalse(button.interactable);Assert.Greater(label.color.r,.8f);Assert.Greater(label.color.g,.8f);
        string value=label.text;string cost=view.goldText.text;
        button.interactable=true;feedback.Refresh();
        Assert.Less(label.color.r,.1f);Assert.Less(label.color.g,.1f);Assert.AreEqual(value,label.text);
        button.interactable=false;feedback.Refresh();
        Assert.Greater(label.color.r,.8f);Assert.AreEqual(cost,view.goldText.text);
        Assert.IsFalse(button.interactable,"Feedback must not change the action's availability.");
    }

    [TestCase(0)][TestCase(4)][TestCase(5)][TestCase(6)][TestCase(7)][TestCase(2)]
    public void MaterialsShowOnlyRequiredResourcesAndDnaIsASubstitute(int state)
    {
        var view=UpgradeLabPreviewMenu.CreatePreview(canvasObject.transform,state);
        var dto=UpgradeLabPreviewMenu.FixtureFor(state);
        var materials=view.transform.Find("UpgradeLabMaterials");var first=materials.Find("MaterialCard0");
        bool maximum=state==2;
        Assert.IsNull(materials.Find("MaterialCard3"),"There is no separate mandatory DNA card.");
        Assert.AreEqual(!maximum,first.gameObject.activeSelf);
        Assert.AreEqual(!maximum,materials.Find("MaterialCard1").gameObject.activeSelf);
        Assert.AreEqual(dto.requiredGrowthCell>0&&!maximum,materials.Find("MaterialCard2").gameObject.activeSelf);
        Assert.AreEqual(maximum,materials.Find("MaterialEmptyState").gameObject.activeSelf);
        Assert.IsTrue(view.universalPieceText.gameObject.activeSelf);
        Assert.AreEqual($"공용 왹져DNA {dto.universalPiece:N0}개",view.universalPieceText.text);
        Assert.AreEqual($"이 유닛 조각 {dto.currentPieces:N0}개",view.transform.Find("UpgradeLabHoldings/UnitPiecesOwned").GetComponent<Text>().text);
        Assert.AreEqual(dto.canUpgrade,view.upgradeButton.interactable);
        if(maximum){Assert.IsTrue(materials.Find("MaterialEmptyState").GetComponent<Text>().text.Contains("추가 강화 재료 없음"));return;}
        if(state==0)
        {
            Assert.AreEqual("35 / 5",view.piecesText.text);
            Assert.AreEqual("유닛 조각",first.Find("MaterialName").GetComponent<Text>().text);
        }
        else if(state==5)
        {
            Assert.AreEqual("왹져DNA",first.Find("MaterialName").GetComponent<Text>().text);
            Assert.AreSame(MidnightShopIconAtlas.Get(MidnightShopIconAtlas.Icon.Dna),first.Find("ShopAtlasIcon").GetComponent<Image>().sprite);
            Assert.AreEqual("15 / 5",view.piecesText.text);
        }
        else
        {
            Assert.AreEqual($"{(long)dto.currentPieces+dto.universalPiece:N0} / 5",view.piecesText.text);
            Assert.AreSame(MidnightShopIconAtlas.Get(MidnightShopIconAtlas.Icon.Shards),first.Find("ShopAtlasIcon").GetComponent<Image>().sprite);
        }
        Assert.AreEqual(state==6,new Color(1,.55f,.51f)==view.piecesText.color);
    }

    [Test]
    public void MaterialStateTransitionsResetVisibilityIconTextAndPositionsWithoutChangingAvailability()
    {
        var view=UpgradeLabPreviewMenu.CreatePreview(canvasObject.transform,0);int count=view.GetComponentsInChildren<Transform>(true).Length;
        foreach(int state in new[]{4,5,6,7,2,0,5,0})
        {
            var dto=UpgradeLabPreviewMenu.FixtureFor(state);var flow=new AlienUpgradeFlow();flow.CompleteStatus(dto);
            view.upgradeButton.interactable=dto.canUpgrade;UpgradeLabPresentation.Render(view,flow.View);
            var first=view.transform.Find("UpgradeLabMaterials/MaterialCard0");
            Assert.AreEqual(count,view.GetComponentsInChildren<Transform>(true).Length);
            Assert.AreEqual(dto.canUpgrade,view.upgradeButton.interactable);
            Assert.AreEqual(state==7,view.transform.Find("UpgradeLabMaterials/MaterialCard2").gameObject.activeSelf);
            Assert.AreEqual(state==2,view.transform.Find("UpgradeLabMaterials/MaterialEmptyState").gameObject.activeSelf);
            if (!dto.maxLevelReached)
            {
                // Two wide cards place costs beside their icons; three narrow cards stack them below.
                bool stacked = dto.requiredGrowthCell > 0;
                Assert.AreEqual(stacked ? .055f : .15f, view.piecesText.rectTransform.anchorMin.y, .0001f);
                Assert.AreEqual(stacked ? .045f : .15f, view.goldText.rectTransform.anchorMin.y, .0001f);
            }
            if(state==0)
            {
                Assert.IsTrue(view.universalPieceText.gameObject.activeSelf);Assert.AreEqual("공용 왹져DNA 15개",view.universalPieceText.text);
                Assert.IsFalse(first.Find("SubstitutionText").gameObject.activeSelf);Assert.AreEqual("",first.Find("SubstitutionText").GetComponent<Text>().text);
                Assert.AreEqual("35 / 5",view.piecesText.text);
                Assert.AreSame(MidnightShopIconAtlas.Get(MidnightShopIconAtlas.Icon.Shards),first.Find("ShopAtlasIcon").GetComponent<Image>().sprite);
            }
        }
    }

    [Test]
    public void DnaDisplayUsesServerRequiredAmountWithoutRecalculatingShortage()
    {
        var view=UpgradeLabPreviewMenu.CreatePreview(canvasObject.transform,4);var dto=UpgradeLabPreviewMenu.FixtureFor(4);
        // Intentionally distinct wire value proves display does not substitute its own cost formula.
        dto.requiredUniversalPiece=4;dto.universalPiece=3;var flow=new AlienUpgradeFlow();flow.CompleteStatus(dto);
        bool availability=view.upgradeButton.interactable;UpgradeLabPresentation.Render(view,flow.View);
        Assert.AreEqual("",view.transform.Find("UpgradeLabMaterials/MaterialCard0/SubstitutionText").GetComponent<Text>().text);
        Assert.AreEqual("공용 왹져DNA 3개",view.universalPieceText.text);
        Assert.AreEqual("5 / 5",view.piecesText.text);
        Assert.AreEqual(new Color(1,.55f,.51f),view.piecesText.color,"Server DNA requirement, not a locally inferred shortage, controls resource insufficiency color.");
        Assert.AreEqual(4,flow.View.RequiredUniversalPiece);Assert.AreEqual(5,flow.View.RequiredPieces);Assert.AreEqual(2,flow.View.CurrentPieces);
        Assert.AreEqual(availability,view.upgradeButton.interactable);
    }

    [TestCase(1440)][TestCase(1920)][TestCase(2340)]
    public void CombinedCountUsesLongAndHoldingsStaySeparatedForMaximumIntegers(int height)
    {
        ((RectTransform)canvasObject.transform).sizeDelta=new Vector2(1080,height);
        var view=UpgradeLabPreviewMenu.CreatePreview(canvasObject.transform,7);var dto=UpgradeLabPreviewMenu.FixtureFor(7);
        dto.currentPieces=int.MaxValue;dto.universalPiece=int.MaxValue;dto.requiredUniversalPiece=0;
        var flow=new AlienUpgradeFlow();flow.CompleteStatus(dto);UpgradeLabPresentation.Render(view,flow.View);Canvas.ForceUpdateCanvases();
        Assert.AreEqual("4,294,967,294 / 5",view.piecesText.text);
        Assert.AreEqual("공용 왹져DNA 2,147,483,647개",view.universalPieceText.text);
        var unit=view.transform.Find("UpgradeLabHoldings/UnitPiecesOwned").GetComponent<Text>();
        Assert.AreEqual("이 유닛 조각 2,147,483,647개",unit.text);
        Assert.LessOrEqual(unit.rectTransform.anchorMax.x,view.universalPieceText.rectTransform.anchorMin.x);
        Assert.IsFalse(unit.raycastTarget);Assert.IsFalse(view.universalPieceText.raycastTarget);
        Assert.AreEqual(int.MaxValue,flow.View.CurrentPieces);Assert.AreEqual(int.MaxValue,flow.View.UniversalPiece);
    }

    [Test]
    public void CountPrefixAndUsageDescriptionsStayRemovedAcrossApplyAndAllStates()
    {
        var view=UpgradeLabPreviewMenu.CreatePreview(canvasObject.transform,4);
        foreach(int state in new[]{0,4,5,6,7,2,0})
        {
            UpgradeLabPresentation.Apply(view);
            var dto=UpgradeLabPreviewMenu.FixtureFor(state);var flow=new AlienUpgradeFlow();flow.CompleteStatus(dto);UpgradeLabPresentation.Render(view,flow.View);
            var description=view.transform.Find("UpgradeLabMaterials/MaterialCard0/SubstitutionText").GetComponent<Text>();
            Assert.IsFalse(description.gameObject.activeSelf);Assert.AreEqual(string.Empty,description.text);
            foreach(var text in view.GetComponentsInChildren<Text>(true))
            {
                Assert.IsFalse(text.text.Contains("합산"));Assert.IsFalse(text.text.Contains("사용 예정"));
                Assert.IsFalse(text.text.Contains("필요한 수량"));Assert.IsFalse(text.text.Contains("개 대체"));
            }
            Assert.IsTrue(view.transform.Find("UpgradeLabHoldings/UnitPiecesIcon").gameObject.activeInHierarchy);
            Assert.IsTrue(view.transform.Find("UpgradeLabHoldings/DnaIcon").gameObject.activeInHierarchy);
            Assert.AreEqual(dto.requiredUniversalPiece,flow.View.RequiredUniversalPiece);
        }
    }
}
