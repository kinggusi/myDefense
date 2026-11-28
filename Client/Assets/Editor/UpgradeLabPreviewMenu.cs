#if UNITY_EDITOR
using AlienUpgrade.Core;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Production UI with isolated fixture data. Does not call controller Open/Upgrade or any HTTP.</summary>
public static class UpgradeLabPreviewMenu
{
    public const string PrefabPath="Assets/Prefabs/Alien/AlienDetailScreen.prefab";
    private static GameObject preview;
    [MenuItem("Tools/MyDefense/Upgrade Lab/Preview Ready (NO HTTP)")]private static void Ready()=>Show(0);
    [MenuItem("Tools/MyDefense/Upgrade Lab/Preview Insufficient (NO HTTP)")]private static void Insufficient()=>Show(1);
    [MenuItem("Tools/MyDefense/Upgrade Lab/Preview Max Level (NO HTTP)")]private static void Max()=>Show(2);
    [MenuItem("Tools/MyDefense/Upgrade Lab/Preview No Portrait (NO HTTP)")]private static void NoPortrait()=>Show(3);
    [MenuItem("Tools/MyDefense/Upgrade Lab/Preview Partial DNA (NO HTTP)")]private static void PartialDna()=>Show(4);
    [MenuItem("Tools/MyDefense/Upgrade Lab/Preview Full DNA (NO HTTP)")]private static void FullDna()=>Show(5);
    [MenuItem("Tools/MyDefense/Upgrade Lab/Preview DNA Shortage (NO HTTP)")]private static void DnaShortage()=>Show(6);
    [MenuItem("Tools/MyDefense/Upgrade Lab/Preview Growth Cells (NO HTTP)")]private static void GrowthCells()=>Show(7);
    [MenuItem("Tools/MyDefense/Upgrade Lab/Close Preview")]private static void Close(){if(preview!=null)Object.Destroy(preview);preview=null;}
    [MenuItem("Tools/MyDefense/Upgrade Lab/Preview Ready (NO HTTP)",true)]
    [MenuItem("Tools/MyDefense/Upgrade Lab/Preview Insufficient (NO HTTP)",true)]
    [MenuItem("Tools/MyDefense/Upgrade Lab/Preview Max Level (NO HTTP)",true)]
    [MenuItem("Tools/MyDefense/Upgrade Lab/Preview No Portrait (NO HTTP)",true)]
    [MenuItem("Tools/MyDefense/Upgrade Lab/Preview Partial DNA (NO HTTP)",true)]
    [MenuItem("Tools/MyDefense/Upgrade Lab/Preview Full DNA (NO HTTP)",true)]
    [MenuItem("Tools/MyDefense/Upgrade Lab/Preview DNA Shortage (NO HTTP)",true)]
    [MenuItem("Tools/MyDefense/Upgrade Lab/Preview Growth Cells (NO HTTP)",true)]
    private static bool CanPreview()=>EditorApplication.isPlaying;
    private static void Show(int state)
    {
        Close();preview=new GameObject("UpgradeLabPreview_NO_HTTP",typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
        var canvas=preview.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=30000;
        var scaler=preview.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution=new Vector2(1080,1920);scaler.matchWidthOrHeight=.5f;
        CreatePreview(preview.transform,state);
    }
    public static AlienDetailController CreatePreview(Transform parent,int state)
    {
        var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if(prefab==null){Debug.LogWarning("Upgrade preview prefab missing. No requests were made.");return null;}
        var holder=new GameObject("IsolatedUpgradeView",typeof(RectTransform));holder.transform.SetParent(parent,false);holder.SetActive(false);
        LobbyFinalPresentation.Place((RectTransform)holder.transform,0,0,1,1);
        var instance=Object.Instantiate(prefab,holder.transform,false);var view=instance.GetComponent<AlienDetailController>();
        view.enabled=false;view.lobbyManager=null;view.bottomNavigation=null;view.sharedStatusBar=null;
        foreach(var button in instance.GetComponentsInChildren<Button>(true))button.onClick=new Button.ButtonClickedEvent();
        instance.SetActive(true);holder.SetActive(true);UpgradeLabPresentation.Apply(view);
        // The preview canvas has no profile; fill its own space without moving the real HUD.
        ((RectTransform)view.transform).offsetMax=new Vector2(0,-35);
        var dto=FixtureFor(state);
        var flow=new AlienUpgradeFlow();flow.CompleteStatus(dto);UpgradeLabPresentation.Render(view,flow.View);
        view.upgradeButton.interactable=dto.canUpgrade;
        view.upgradeButton.onClick.AddListener(()=>{view.errorText.gameObject.SetActive(true);view.errorText.text="UI 미리보기 · 재화 소비 및 서버 요청 없음";});
        view.upgradeButton.GetComponent<UpgradeLabButtonFeedback>().Refresh();
        view.backButton.onClick.AddListener(()=>Object.Destroy(holder));
        if(view.loadingObject!=null)view.loadingObject.SetActive(false);
        view.errorText.gameObject.SetActive(true);view.errorText.text=state==1||state==6?"UI 미리보기 · 예시 수량 · 재료 부족 · 재화 소비 없음":state==2?"UI 미리보기 · 최대 레벨 · 재화 소비 없음":"UI 미리보기 · 예시 수량 · 재화 소비 없음";
        return view;
    }

    /// <summary>Explicit visual fixture, never a source of production costs or balance.</summary>
    public static AlienUpgradeStatusDto FixtureFor(int state)
    {
        var dto=new AlienUpgradeStatusDto{alienId=1,alienName="LEGEND 1",grade="LEGEND",owned=true,currentLevel=10,maxLevel=50,
            canUpgrade=true,currentPieces=20,gold=12500,growthCell=30,universalPiece=15,requiredPieces=5,requiredGold=500,requiredGrowthCell=0,
            currentAtk=120,currentMp=100,currentAtkSpeed=1.0050,currentRange=3,nextStatsAvailable=true,nextLevel=11,nextAtk=132,nextMp=105,nextAtkSpeed=1.0055,nextRange=3};
        if(state==1){dto.currentPieces=0;dto.universalPiece=0;dto.gold=20;dto.requiredUniversalPiece=5;dto.canUpgrade=false;dto.cannotUpgradeReason="INSUFFICIENT_GOLD";}
        if(state==2){dto.currentLevel=50;dto.maxLevelReached=true;dto.canUpgrade=false;dto.nextStatsAvailable=false;dto.requiredPieces=dto.requiredGold=dto.requiredGrowthCell=0;dto.cannotUpgradeReason="MAX_LEVEL";}
        if(state==3){dto.alienName="NORMAL 1";dto.grade="NORMAL";}
        if(state==4){dto.currentPieces=2;dto.requiredUniversalPiece=3;}
        if(state==5){dto.currentPieces=0;dto.requiredUniversalPiece=5;}
        if(state==6){dto.currentPieces=2;dto.universalPiece=1;dto.requiredUniversalPiece=3;dto.canUpgrade=false;dto.cannotUpgradeReason="INSUFFICIENT_PIECES";}
        if(state==7){dto.currentPieces=2;dto.requiredUniversalPiece=3;dto.requiredGrowthCell=10;}
        return dto;
    }
}
#endif
