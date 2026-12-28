using System;
using UnityEngine;
using UnityEngine.UI;
using MyDefense.Lobby;

namespace MyDefense.Tutorial
{
    public sealed class TutorialView : MonoBehaviour
    {
        public Text titleText,bodyText,statusText;
        public Button primaryButton,refreshButton,closeButton,verifyButton;
        private RectTransform introduction;
        public static TutorialView Build(Transform parent)
        {
            var root=ShopCatalogView.Rect("TutorialOverlay",parent);ShopCatalogView.Stretch(root,0,0,1,1);
            root.gameObject.AddComponent<Image>().color=new Color(.0f,.01f,.025f,.92f);
            var view=root.gameObject.AddComponent<TutorialView>();
            var panel=ShopCatalogView.Rect("Panel",root);ShopCatalogView.Stretch(panel,.075f,.22f,.925f,.79f);
            ShopCatalogView.Frame(panel,LobbyNeonGraphic.FrameStyle.Panel);
            view.titleText=ShopCatalogView.Label(panel,"Title","왹져 첫걸음",42,.06f,.83f,.94f,.96f);
            view.bodyText=ShopCatalogView.Label(panel,"Body","",31,.08f,.34f,.92f,.80f,TextAnchor.UpperLeft);
            view.statusText=ShopCatalogView.Label(panel,"Status","",23,.08f,.245f,.92f,.34f);
            view.primaryButton=ShopCatalogView.Button(panel,"Primary","안내 시작",.08f,.14f,.92f,.23f);
            view.verifyButton=ShopCatalogView.Button(panel,"Verify","연습 완료 확인",.08f,.035f,.48f,.115f);
            view.refreshButton=ShopCatalogView.Button(panel,"Refresh","다시 조회",.52f,.035f,.92f,.115f);
            view.closeButton=ShopCatalogView.Button(root,"Close","나중에 하기 / 닫기",.24f,.135f,.76f,.19f);
            if(MidnightLobbyTheme.Enabled)view.ApplyMidnightPresentation();
            return view;
        }
        public void ApplyMidnightPresentation()
        {
            var panel=titleText.transform.parent;
            MidnightSecondaryPresentation.Panel(panel.gameObject,true);
            MidnightSecondaryPresentation.Place(panel,.055f,.19f,.945f,.85f);
            MidnightSecondaryPresentation.Place(titleText,.06f,.80f,.94f,.96f);
            MidnightSecondaryPresentation.Text(titleText,64,true);
            MidnightSecondaryPresentation.Place(bodyText,.07f,.37f,.93f,.77f);
            MidnightSecondaryPresentation.Text(bodyText,32);
            MidnightSecondaryPresentation.Place(statusText,.07f,.255f,.93f,.36f);
            MidnightSecondaryPresentation.Text(statusText,26);
            MidnightSecondaryPresentation.Place(primaryButton,.07f,.135f,.93f,.235f);
            MidnightSecondaryPresentation.Button(primaryButton,true);
            MidnightSecondaryPresentation.Button(verifyButton);
            MidnightSecondaryPresentation.Button(refreshButton);
            MidnightSecondaryPresentation.Button(closeButton);
            if(!MidnightLobbyTheme.Enabled)return;
            MidnightSecondaryPresentation.Place(panel,.033f,.07f,.967f,.885f);
            MidnightSecondaryPresentation.Place(primaryButton,.055f,.115f,.945f,.22f);
            primaryButton.GetComponent<LobbyNeonGraphic>().UseMidnightMainCta();
            var action=primaryButton.GetComponentInChildren<Text>();
            MidnightLobbyTheme.DisplayTypography(action,78);action.resizeTextMinSize=34;
            MidnightSecondaryPresentation.Place(verifyButton,.04f,.028f,.35f,.095f);
            MidnightSecondaryPresentation.Place(refreshButton,.708f,.028f,.963f,.095f);
            MidnightSecondaryPresentation.Place(closeButton,.37f,.093f,.685f,.15f);
            MidnightSecondaryPresentation.Place(statusText,.03f,.228f,.97f,.285f);
            if(introduction!=null)return;
            introduction=ShopCatalogView.Rect("PracticeIntroduction",panel);
            ShopCatalogView.Stretch(introduction,0,0,1,1);
            MidnightPanelArt.Place(introduction,"Guide","start",2,new Rect(31,124,140,130),.036f,.832f,.329f,.99f);
            MidnightPanelArt.Place(introduction,"Steps","start",2,new Rect(32,269,448,127),.032f,.667f,.968f,.819f);
            var captions=new[]{"납치","이동","합성"};
            for(int i=0;i<captions.Length;i++)
            {
                var tag=ShopCatalogView.Rect("Caption"+i,introduction);
                ShopCatalogView.Stretch(tag,.106f+.30f*i,.618f,.312f+.30f*i,.663f);
                ShopCatalogView.Frame(tag,LobbyNeonGraphic.FrameStyle.Panel);
                ShopCatalogView.Label(tag,"Step",captions[i],37,0,0,1,1).fontStyle=FontStyle.Bold;
            }
            MidnightPanelArt.Place(introduction,"Mythics","start",2,new Rect(38,504,437,161),.045f,.343f,.955f,.536f);
            var rewards=ShopCatalogView.Label(introduction,"Rewards","완료 보상",53,.18f,.537f,.82f,.608f);
            MidnightLobbyTheme.DisplayTypography(rewards,53);
            var names=ShopCatalogView.Label(introduction,"Units","디아드 · 메카론",53,.15f,.272f,.85f,.345f);
            MidnightLobbyTheme.DisplayTypography(names,53);
            introduction.gameObject.SetActive(false);
        }
        public void Render(TutorialStatus status,bool busy,bool clientAvailable,bool pending)
        {
            string step=status?.step;
            titleText.text=TutorialPresentation.Title(step);bodyText.text=TutorialPresentation.Message(step);
            primaryButton.GetComponentInChildren<Text>().text=pending?"같은 요청 재시도":TutorialPresentation.Action(step);
            primaryButton.interactable=!busy&&status!=null&&TutorialPresentation.Known(step);
            refreshButton.interactable=!busy;
            verifyButton.gameObject.SetActive(step=="PRACTICE_PENDING");
            verifyButton.interactable=!busy&&!pending&&status!=null&&!string.IsNullOrEmpty(status.practiceRunId)&&status.practiceAvailable;
            closeButton.interactable=true; // Closing never cancels or rewinds the server transaction.
            statusText.text=busy?"서버에서 진행을 확인하는 중...":pending?"요청 결과를 확인하지 못했어요. 재시도 또는 다시 조회해 주세요.":
                step=="PRACTICE_PENDING"&&(!status.practiceAvailable||!clientAvailable)?"연습 전투 연결 준비 중 · 진행 저장됨":"";
            if(introduction==null)return;
            bool first=step=="NOT_STARTED"&&!pending;
            introduction.gameObject.SetActive(first);
            if(first)
            {
                MidnightSecondaryPresentation.Place(titleText,.334f,.88f,.975f,.982f);
                MidnightLobbyTheme.DisplayTypography(titleText,91);titleText.resizeTextMinSize=48;
                MidnightSecondaryPresentation.Place(bodyText,.32f,.835f,.982f,.89f);
                bodyText.alignment=TextAnchor.MiddleCenter;
                bodyText.text="무료 연습으로 왹져를 배워요!";
                MidnightLobbyTheme.Typography(bodyText,38);
                primaryButton.GetComponentInChildren<Text>().text="무료 연습 시작";
            }
            else
            {
                MidnightSecondaryPresentation.Place(titleText,.06f,.80f,.94f,.96f);
                MidnightLobbyTheme.DisplayTypography(titleText,64);
                MidnightSecondaryPresentation.Place(bodyText,.07f,.37f,.93f,.77f);
                bodyText.alignment=TextAnchor.UpperLeft;MidnightLobbyTheme.Typography(bodyText,32);
            }
            closeButton.GetComponentInChildren<Text>().text=first?"나중에 하기":"닫기";
            MidnightSecondaryPresentation.Place(closeButton,verifyButton.gameObject.activeSelf?.37f:.238f,.093f,.685f,.15f);
        }
    }
}
