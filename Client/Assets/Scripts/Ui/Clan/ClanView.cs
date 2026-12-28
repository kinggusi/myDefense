using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;
using MyDefense.Lobby;

namespace MyDefense.Clans
{
    public sealed class ClanView : MonoBehaviour
    {
        public RectTransform safeRoot,content;
        public ScrollRect scroll;
        public Text titleText,subtitleText,statusText,pageText;
        public InputField searchInput;
        public Button refreshButton,searchButton,createButton,previousButton,nextButton,retryButton;
        [SerializeField] private RectTransform toolbar;
        [SerializeField] private Text listTitle;
        public Sprite mascotSprite;
        private static readonly Color Ink = new Color(.91f,.95f,1f);
        private static readonly Color Muted = new Color(.58f,.68f,.79f);
        private static readonly Color Accent = new Color(.29f,.79f,.87f);
        private GameObject modal;
        private Button detailJoin;
        private ClanSummary detailClan;
        private RectTransform detailPanel;
        private Text detailDescription;
        private Vector2 detailBounds;
        private readonly List<Button> mutationButtons=new List<Button>();
        private float lastBottom=-1;
        private Canvas viewCanvas;
        private bool midnightApplied,lastJoined;
        private long draftClanId=-1;
        private string draftName,draftDescription,draftNotice,draftMode;
        public void ClearFormDraft(){draftClanId=-1;draftName=draftDescription=draftNotice=draftMode=null;}
        public bool HasModal=>modal!=null;
        public Action<string> SearchRequested;
        public Action CreateRequested,RefreshRequested,RetryRequested;
        public Action<int> PageRequested;
        public Action<ClanSummary> DetailRequested;
        public Action<string,long,long> CommandRequested;
        public Action SettingsRequested;
        public static ClanView Build(Transform parent)
        {
            var root=ShopCatalogView.Rect("ClanScreen",parent);ShopCatalogView.Stretch(root,0,0,1,1);
            var view=root.gameObject.AddComponent<ClanView>();
            view.safeRoot=ShopCatalogView.Rect("SafeContent",root);view.safeRoot.anchorMin=Vector2.zero;view.safeRoot.anchorMax=Vector2.one;
            view.safeRoot.offsetMin=new Vector2(48,225);view.safeRoot.offsetMax=new Vector2(-48,-165);
            // The shared profile, wallet HUD and navigation remain outside this subtree.
            var backdrop=Surface(view.safeRoot,"Backdrop",0,0,1,1,new Color(.025f,.055f,.10f,.87f));
            backdrop.border=new Color(0,0,0,0);backdrop.raycastTarget=false;
            view.titleText=Label(view.safeRoot,"Title","클랜",58,.025f,.935f,.7f,.995f,TextAnchor.MiddleLeft);
            view.titleText.fontStyle=FontStyle.Bold;
            view.refreshButton=Button(view.safeRoot,"Refresh","새로고침",.79f,.755f,.975f,.805f);
            view.refreshButton.onClick.AddListener(()=>view.RefreshRequested?.Invoke());
            view.subtitleText=Label(view.safeRoot,"Subtitle","함께할 동료를 찾아보세요",28,.025f,.895f,.975f,.935f,TextAnchor.MiddleLeft);view.subtitleText.color=Muted;
            view.statusText=Label(view.safeRoot,"Status","서버 정보를 확인하는 중...",21,.025f,.006f,.975f,.052f,TextAnchor.MiddleLeft);view.statusText.color=Muted;
            view.retryButton=Button(view.safeRoot,"Retry","같은 요청 재시도",.67f,.006f,.975f,.052f);
            view.retryButton.onClick.AddListener(()=>view.RetryRequested?.Invoke());view.retryButton.gameObject.SetActive(false);
            view.toolbar=ShopCatalogView.Rect("Toolbar",view.safeRoot);ShopCatalogView.Stretch(view.toolbar,.025f,.83f,.975f,.89f);
            view.searchInput=Input(view.toolbar,"SearchInput","클랜 이름 검색",0,.05f,.77f,.95f,40);
            view.searchButton=Button(view.toolbar,"Search","검색",.79f,.05f,1,.95f);
            view.searchButton.onClick.AddListener(()=>view.SearchRequested?.Invoke(view.searchInput.text));
            view.createButton=Button(view.safeRoot,"Create","클랜 생성",.73f,.945f,.975f,.989f);view.createButton.onClick.AddListener(()=>view.CreateRequested?.Invoke());
            view.listTitle=Label(view.safeRoot,"ListTitle","추천 클랜",36,.025f,.755f,.75f,.805f,TextAnchor.MiddleLeft);view.listTitle.fontStyle=FontStyle.Bold;
            var viewport=ShopCatalogView.Rect("Viewport",view.safeRoot);ShopCatalogView.Stretch(viewport,.015f,.115f,.985f,.75f);
            var image=viewport.gameObject.AddComponent<Image>();image.color=new Color(0,0,0,.001f);viewport.gameObject.AddComponent<RectMask2D>();
            view.content=ShopCatalogView.Rect("Rows",viewport);view.content.anchorMin=new Vector2(0,1);view.content.anchorMax=new Vector2(1,1);view.content.pivot=new Vector2(.5f,1);view.content.sizeDelta=Vector2.zero;
            var layout=view.content.gameObject.AddComponent<VerticalLayoutGroup>();layout.padding=new RectOffset(10,10,8,42);layout.spacing=18;layout.childControlWidth=true;layout.childControlHeight=true;layout.childForceExpandWidth=true;layout.childForceExpandHeight=false;
            view.content.gameObject.AddComponent<ContentSizeFitter>().verticalFit=ContentSizeFitter.FitMode.PreferredSize;
            view.scroll=viewport.gameObject.AddComponent<ScrollRect>();view.scroll.viewport=viewport;view.scroll.content=view.content;view.scroll.horizontal=false;view.scroll.vertical=true;view.scroll.movementType=ScrollRect.MovementType.Clamped;view.scroll.scrollSensitivity=38;
            view.previousButton=Button(view.safeRoot,"Previous","이전",.08f,.06f,.28f,.105f);view.previousButton.onClick.AddListener(()=>view.PageRequested?.Invoke(-1));
            view.nextButton=Button(view.safeRoot,"Next","다음",.72f,.06f,.92f,.105f);view.nextButton.onClick.AddListener(()=>view.PageRequested?.Invoke(1));
            view.pageText=Label(view.safeRoot,"Page","",26,.30f,.06f,.70f,.105f);
            return view;
        }
        private void Update()
        {
            if(safeRoot==null)return;if(!midnightApplied&&MidnightLobbyTheme.IsPresentationTarget(transform))ApplyMidnightPresentation(lastJoined);
            if(detailPanel!=null&&detailBounds!=safeRoot.rect.size)FitDetail();
            if(viewCanvas==null)viewCanvas=GetComponentInParent<Canvas>();float bottom=Screen.safeArea.yMin/Mathf.Max(.01f,viewCanvas==null?1:viewCanvas.scaleFactor);
            if(Mathf.Abs(lastBottom-bottom)<.1f)return;lastBottom=bottom;safeRoot.offsetMin=new Vector2(48,(midnightApplied?MidnightLobbyTheme.ContentBottom:225)+Mathf.Max(0,bottom));
        }
        // Unity does not serialize runtime lambda UnityEvent listeners into a prefab.
        // Bind after every controller attachment, including Resources prefab reload.
        public void BindCoreActions()
        {
            refreshButton.onClick.RemoveAllListeners();refreshButton.onClick.AddListener(()=>RefreshRequested?.Invoke());
            retryButton.onClick.RemoveAllListeners();retryButton.onClick.AddListener(()=>RetryRequested?.Invoke());
            searchButton.onClick.RemoveAllListeners();searchButton.onClick.AddListener(()=>SearchRequested?.Invoke(searchInput.text));
            createButton.onClick.RemoveAllListeners();createButton.onClick.AddListener(()=>CreateRequested?.Invoke());
            previousButton.onClick.RemoveAllListeners();previousButton.onClick.AddListener(()=>PageRequested?.Invoke(-1));
            nextButton.onClick.RemoveAllListeners();nextButton.onClick.AddListener(()=>PageRequested?.Invoke(1));
        }
        public void Render(ClanStatus state,ClanPolicyDto policy,ClanSearch results,string section,bool busy,bool pending,bool blocked,string message,double elapsed,bool fresh=true)
        {
            ClearRows();mutationButtons.Clear();
            bool joined=state?.clan!=null;
            titleText.text="클랜";
            subtitleText.text=state==null?"로그인 후 클랜 정보를 확인해 주세요.":joined?"동료들과 함께 지구를 지켜요":"함께할 동료를 찾아보세요";
            statusText.text=!string.IsNullOrEmpty(message)?message:busy?"서버에서 확인하는 중...":blocked?"저장된 요청 확인 실패 · 새 작업 중단":pending?"이전 요청의 결과를 확인해 주세요.":joined?"클랜 정보는 서버에 저장됩니다.":policy==null?"":$"가입 Lv.{policy.minimumLevel} 이상 · 생성 {policy.creationGold:N0} 골드";
            toolbar.gameObject.SetActive(!joined);retryButton.gameObject.SetActive(pending&&!blocked);retryButton.interactable=!busy&&!blocked;
            ShopCatalogView.Stretch(statusText.rectTransform,.025f,.006f,pending&&!blocked?.64f:.975f,.052f);
            createButton.gameObject.SetActive(!joined);listTitle.gameObject.SetActive(!joined);
            ShopCatalogView.Stretch((RectTransform)refreshButton.transform,.79f,joined?.945f:.755f,.975f,joined?.989f:.805f);
            ShopCatalogView.Stretch(scroll.viewport,.015f,joined?.065f:.115f,.985f,joined?.89f:.75f);
            refreshButton.interactable=!busy;searchButton.interactable=!busy;searchInput.interactable=!busy;
            RefreshEligibility(state,policy,fresh&&!busy&&!pending&&!blocked,elapsed,!joined&&!busy&&!pending&&!blocked&&string.IsNullOrEmpty(message));
            if(policy!=null)searchInput.characterLimit=policy.nameMaximum*2;
            previousButton.gameObject.SetActive(!joined);nextButton.gameObject.SetActive(!joined);pageText.gameObject.SetActive(!joined);
            previousButton.interactable=!busy&&(results?.page??0)>0;nextButton.interactable=!busy&&(results?.hasNext??false);
            pageText.text=results==null?"":(results.page+1)+" 페이지";
            lastJoined=joined;if(MidnightLobbyTheme.IsPresentationTarget(transform))ApplyMidnightPresentation(joined);
            if(state==null||policy==null)return;
            if(!joined)
            {
                if(state.pendingClanId>0)
                {
                    var row=Row("PendingApplication",155);Label(row,"Text","가입 신청 대기 중\n클랜 #"+state.pendingClanId,27,.035f,.22f,.63f,.88f,TextAnchor.MiddleLeft);
                    AddAction(row,"CancelApplication","신청 취소",.65f,.2f,.96f,.8f,()=>CommandRequested?.Invoke("CANCEL_APPLICATION",state.pendingClanId,0));
                }
                if(results?.clans!=null)foreach(var c in results.clans)
                {
                    if(midnightApplied){RenderRecommendation(c,busy);continue;}
                    var row=Row("Clan_"+c.clanId,225);Emblem(row,"Emblem",.035f,.17f,.215f,.83f,true);
                    var name=Label(row,"Name",c.name,34,.25f,.62f,.73f,.91f,TextAnchor.MiddleLeft);name.fontStyle=FontStyle.Bold;
                    Label(row,"Mode",$"{ClanClientContract.ModeName(c.joinMode)} · {c.memberCount}/{c.maximumMembers}명",25,.25f,.39f,.73f,.62f,TextAnchor.MiddleLeft).color=Muted;
                    Label(row,"Description",Preview(c.description,37),24,.25f,.09f,.73f,.38f,TextAnchor.UpperLeft).color=Muted;
                    var button=Button(row,"Detail","살펴보기",.76f,.32f,.965f,.66f);button.onClick.AddListener(()=>DetailRequested?.Invoke(c));button.interactable=!busy;
                }
                if(results?.clans==null||results.clans.Length==0)TextRow("검색 결과가 없습니다. 다른 이름으로 찾아보세요.",130);
            }
            else
            {
                if(midnightApplied&&section!="MANAGE")scroll.viewport.offsetMax=new Vector2(0,-151);
                RenderIdentity(state);
                if(section=="MANAGE"&&ClanClientContract.Officer(state.role))RenderManagement(state);
                else RenderHome(state);
            }
            foreach(var button in mutationButtons)button.interactable=fresh&&!busy&&!pending&&!blocked;
        }
        private void RenderIdentity(ClanStatus state)
        {
            if(midnightApplied)
            {
                var hero=Row("ClanIdentity",505,false);
                var clan=state.clan.clan;
                if(CrestVariant(clan)==0)
                    MidnightPanelArt.Place(hero,"Station","clan",2,new Rect(5,159,502,184),0,.276f,1,1);
                else
                {
                    MidnightLobbyTheme.Art(hero,"StationSky",MidnightLobbyTheme.BackgroundResource,0,.276f,1,1);
                    PlaceCrest(hero,clan,.299f,.284f,.701f,.995f);
                }
                var heading=Label(hero,"ClanName",clan.name,82,.025f,.092f,.975f,.277f);
                MidnightLobbyTheme.DisplayTypography(heading,82);heading.resizeTextMinSize=35;heading.color=new Color(.39f,.99f,1);
                Label(hero,"ClanMode",$"{ClanClientContract.ModeName(clan.joinMode)}  ·  {clan.memberCount}/{clan.maximumMembers}명",37,.06f,0,.94f,.131f);
                if(state.role=="LEADER")AddAction(hero,"Settings","설정",.82f,.765f,.975f,.961f,()=>SettingsRequested?.Invoke());
                return;
            }
            var identity=Row("ClanIdentity",245);Emblem(identity,"Emblem",.035f,.13f,.23f,.87f,true);
            var name=Label(identity,"ClanName",state.clan.clan.name,37,.27f,.60f,.82f,.91f,TextAnchor.MiddleLeft);name.fontStyle=FontStyle.Bold;
            Label(identity,"ClanMode",$"{ClanClientContract.ModeName(state.clan.clan.joinMode)} · {state.clan.clan.memberCount}/{state.clan.clan.maximumMembers}명",27,.27f,.38f,.96f,.60f,TextAnchor.MiddleLeft).color=Muted;
            Label(identity,"Description",Preview(state.clan.clan.description,38),24,.27f,.09f,.96f,.35f,TextAnchor.UpperLeft).color=Muted;
            if(state.role=="LEADER")AddAction(identity,"Settings","설정",.84f,.65f,.965f,.91f,()=>SettingsRequested?.Invoke());
        }
        private void RenderHome(ClanStatus state)
        {
            var notice=Row("Announcement",112);Label(notice,"Label","공지",30,.035f,.1f,.17f,.9f,TextAnchor.MiddleLeft).color=Accent;
            Label(notice,"Preview",Preview(string.IsNullOrWhiteSpace(state.clan.notice)?"아직 공지가 없어요.":state.clan.notice,33),25,.18f,.10f,.79f,.90f,TextAnchor.MiddleLeft);
            AddAction(notice,"Notice","전체보기",.80f,.19f,.965f,.81f,()=>ShowInformation(state.clan),false);
            var header=Row("MemberHeading",85,false);var text=Label(header,"Title","멤버  "+state.clan.clan.memberCount+"명",34,.015f,0,.55f,1,TextAnchor.MiddleLeft);text.fontStyle=FontStyle.Bold;
            if(midnightApplied)
            {
                var noticeTitle=notice.Find("Label").GetComponent<Text>();
                notice.GetComponent<LayoutElement>().preferredHeight=120;
                MidnightPanelArt.Place(notice,"Horn","clan",2,new Rect(32,436,36,39),.022f,.18f,.096f,.82f);
                MidnightSecondaryPresentation.Place(noticeTitle,.1f,.07f,.26f,.93f);
                MidnightLobbyTheme.DisplayTypography(noticeTitle,44);noticeTitle.color=Color.white;
                MidnightSecondaryPresentation.Place(notice.Find("Preview"),.246f,.04f,.776f,.96f);
                MidnightSecondaryPresentation.Place(notice.Find("Notice"),.79f,.16f,.98f,.84f);
                MidnightPanelArt.Place(header,"Group","clan",2,new Rect(25,499,40,30),.018f,.138f,.102f,.862f);
                MidnightLobbyTheme.DisplayTypography(text,45);
                MidnightSecondaryPresentation.Place(text,.113f,0,.605f,1);
            }
            if(ClanClientContract.Officer(state.role))AddAction(header,"Manage","가입 신청  "+(state.clan.applications?.Length??0),.63f,.08f,.985f,.92f,()=>CommandRequested?.Invoke("SECTION_MANAGE",0,0),false);
            RenderMembers(state.clan,state);
            var row=Row("LeaveActions",90,false);string op=state.role=="LEADER"?"DISBAND":"LEAVE";
            if(state.role!="LEADER"||state.clan.clan.memberCount==1)AddAction(row,op,ClanClientContract.ActionName(op),.64f,.1f,.985f,.9f,()=>CommandRequested?.Invoke(op,state.clan.clan.clanId,0));
            else Label(row,"TransferHint","탈퇴하려면 멤버에게 클랜장을 위임해 주세요.",23,.025f,0,.975f,1,TextAnchor.MiddleLeft).color=Muted;
            if(midnightApplied&&row.Find(op)!=null)MidnightSecondaryPresentation.Place(row.Find(op),.34f,.08f,.66f,.92f);
        }

        // The clan contract has no custom badge; use the same stable fallback in every view.
        private static int CrestVariant(ClanSummary clan)=>(int)((clan.clanId-1)%3);
        private static void PlaceCrest(Transform parent,ClanSummary clan,float x0,float y0,float x1,float y1)
        {
            int top=341+111*CrestVariant(clan);
            MidnightPanelArt.Place(parent,"Emblem","clan",0,new Rect(39,top,114,96),x0,y0,x1,y1);
        }

        private void RenderRecommendation(ClanSummary clan,bool busy)
        {
            var row=Row("Clan_"+clan.clanId,205);
            PlaceCrest(row,clan,.04f,.025f,.279f,.975f);
            var heading=Label(row,"Name",clan.name,56,.307f,.445f,.76f,.895f,TextAnchor.MiddleLeft);
            MidnightLobbyTheme.DisplayTypography(heading,56);heading.resizeTextMinSize=27;
            MidnightPanelArt.Place(row,"People","clan",0,new Rect(171,393,28,27),.31f,.165f,.37f,.435f);
            var mode=Label(row,"Mode",$"{clan.memberCount}/{clan.maximumMembers}  ·  {ClanClientContract.ModeName(clan.joinMode)}",35,.385f,.114f,.76f,.488f,TextAnchor.MiddleLeft);
            mode.resizeTextMinSize=25;
            var detail=Button(row,"Detail","보기",.79f,.282f,.975f,.722f);
            MidnightLobbyTheme.Typography(detail.GetComponentInChildren<Text>(),41);
            detail.onClick.AddListener(()=>DetailRequested?.Invoke(clan));detail.interactable=!busy;
        }
        private void ShowInformation(ClanDetail detail)
        {
            Modal("클랜 소개 · 공지",out var body);
            var viewport=ShopCatalogView.Rect("InformationViewport",body);ShopCatalogView.Stretch(viewport,0,0,1,1);
            ReadableText(viewport,"FullInformation","클랜 소개\n"+(string.IsNullOrWhiteSpace(detail.clan.description)?"아직 소개가 없어요.":detail.clan.description)+"\n\n클랜 공지\n"+(string.IsNullOrWhiteSpace(detail.notice)?"아직 공지가 없어요.":detail.notice));
        }
        private static Text ReadableText(RectTransform viewport,string name,string value)
        {
            var image=viewport.gameObject.AddComponent<Image>();image.color=new Color(0,0,0,.001f);viewport.gameObject.AddComponent<RectMask2D>();
            var text=Label(viewport,name,value,29,0,1,1,1,TextAnchor.UpperLeft);
            text.resizeTextForBestFit=false;text.rectTransform.pivot=new Vector2(.5f,1);text.rectTransform.sizeDelta=new Vector2(0,100);
            text.gameObject.AddComponent<ContentSizeFitter>().verticalFit=ContentSizeFitter.FitMode.PreferredSize;
            var reader=viewport.gameObject.AddComponent<ScrollRect>();reader.viewport=viewport;reader.content=text.rectTransform;reader.horizontal=false;reader.movementType=ScrollRect.MovementType.Clamped;reader.scrollSensitivity=38;
            return text;
        }
        private void RenderManagement(ClanStatus state)
        {
            var heading=Row("ApplicationHeading",90,false);Label(heading,"Title","가입 신청",34,.015f,0,.58f,1,TextAnchor.MiddleLeft).fontStyle=FontStyle.Bold;
            AddAction(heading,"Members","멤버 목록",.65f,.08f,.985f,.92f,()=>CommandRequested?.Invoke("SECTION_MEMBERS",0,0),false);
            TextRow("승인 시 가입 조건과 정원을 다시 확인합니다.",80);
            var list=state.clan.applications??Array.Empty<ClanApplicant>();
            if(list.Length==0)TextRow("대기 중인 가입 신청이 없습니다.",130);
            foreach(var applicant in list)
            {
                var row=Row("Applicant_"+applicant.userId,145);Emblem(row,"Avatar",.025f,.18f,.13f,.82f,false);Label(row,"Name",applicant.displayName,29,.16f,.20f,.55f,.85f,TextAnchor.MiddleLeft);
                AddAction(row,"Approve","승인",.57f,.23f,.75f,.78f,()=>CommandRequested?.Invoke("APPROVE",state.clan.clan.clanId,applicant.userId));
                AddAction(row,"Reject","거절",.78f,.23f,.96f,.78f,()=>CommandRequested?.Invoke("REJECT",state.clan.clan.clanId,applicant.userId));
            }
            if(list.Length>=100)TextRow("먼저 접수된 신청부터 표시합니다. 처리 후 새로고침해 주세요.",125);
        }
        private void RenderMembers(ClanDetail detail,ClanStatus viewer)
        {
            foreach(var member in detail.members??Array.Empty<ClanMember>())
            {
                bool self=member.userId==viewer.userId;
                var row=Row("Member_"+member.userId,132);var surface=row.GetComponent<ClanSurfaceGraphic>();surface.color=self?new Color(.065f,.16f,.23f,.95f):new Color(.035f,.07f,.12f,.18f);surface.border=self?new Color(.18f,.38f,.5f,.65f):new Color(0,0,0,0);
                if(midnightApplied)
                {
                    int top=member.role=="LEADER"?542:self?616:member.userId%2==0?691:766;
                    MidnightPanelArt.Place(row,"Avatar","clan",2,new Rect(37,top,77,61),.028f,.022f,.19f,.978f);
                    surface.color=new Color(.05f,.094f,.17f,.98f);
                }
                else Emblem(row,"Avatar",.025f,.17f,.13f,.83f,false);
                var memberName=Label(row,"Name",member.displayName+(self?" (나)":""),30,.17f,.13f,.62f,.87f,TextAnchor.MiddleLeft);
                memberName.fontStyle=FontStyle.Bold;
                if(midnightApplied)
                {
                    MidnightSecondaryPresentation.Place(memberName,.223f,.075f,.642f,.934f);
                    MidnightLobbyTheme.DisplayTypography(memberName,45);memberName.resizeTextMinSize=23;
                }
                var badge=Surface(row,"RoleBadge",.64f,.31f,.83f,.69f,new Color(.10f,.15f,.22f,.9f));badge.border=new Color(.26f,.38f,.50f,.6f);badge.corner=10;badge.raycastTarget=false;
                Label(badge.transform,"Role",ClanClientContract.RoleName(member.role),23,.04f,.06f,.96f,.94f).color=member.role=="MEMBER"?Muted:new Color(.88f,.73f,.39f);
                if(!self){var line=Surface(row,"Divider",.17f,0,.98f,.012f,new Color(.2f,.34f,.46f,.6f));line.thickness=0;line.raycastTarget=false;}
                string[] actions=ClanClientContract.MemberActions(viewer.role,viewer.userId,member);
                if(midnightApplied)
                {
                    MidnightSecondaryPresentation.Place(badge,actions.Length>0?.65f:.76f,.256f,actions.Length>0?.84f:.964f,.744f);
                    var role=badge.transform.Find("Role").GetComponent<Text>();
                    MidnightLobbyTheme.DisplayTypography(role,31);role.color=Ink;
                }
                if(actions.Length>0)AddAction(row,"MemberActions","···",.86f,.19f,.975f,.81f,()=>ShowActions(member.displayName,actions,op=>CommandRequested?.Invoke(op,detail.clan.clanId,member.userId)));
            }
        }
        public void RefreshEligibility(ClanStatus state,ClanPolicyDto policy,bool canAct,double elapsed,bool showHint)
        {
            bool eligible=ClanClientContract.Eligible(state,policy,elapsed);
            createButton.interactable=canAct&&eligible&&state.accountGold>=policy.creationGold;
            if(showHint&&state!=null&&policy!=null)
                statusText.text=eligible?$"가입 Lv.{policy.minimumLevel} 이상 · 생성 {policy.creationGold:N0} 골드":ClanClientContract.Eligibility(state,policy,elapsed);
            if(detailJoin==null||detailClan==null)return;
            bool open=detailClan.joinMode=="OPEN";
            detailJoin.interactable=canAct&&eligible&&detailClan.memberCount<detailClan.maximumMembers&&(open||state.pendingClanId==0);
            var label=detailJoin.GetComponentInChildren<Text>();
            if(label!=null)label.text=canAct&&!eligible?ClanClientContract.Eligibility(state,policy,elapsed):ClanClientContract.ActionName(open?"JOIN":"APPLY");
        }
        public void ShowDetail(ClanDetail detail,ClanStatus state,ClanPolicyDto policy,bool canAct,Action<string> join,double elapsed=0)
        {
            var panel=Modal("클랜 정보",out var body);
            detailPanel=panel;
            ShopCatalogView.Stretch(panel,.025f,.5f,.975f,.5f);
            MidnightLobbyPresentation.Top((RectTransform)panel.Find("Title"),.06f,.73f,22,110);
            MidnightLobbyPresentation.Top((RectTransform)panel.Find("Close"),.76f,.95f,22,110);
            ShopCatalogView.Stretch(body,.06f,0,.94f,1);
            body.offsetMin=new Vector2(0,28);body.offsetMax=new Vector2(0,-135);
            var name=Label(body,"Name",detail.clan.name,37,0,0,1,1,TextAnchor.MiddleLeft);
            name.fontStyle=FontStyle.Bold;name.color=Accent;
            MidnightLobbyPresentation.Top(name.rectTransform,0,1,0,78);
            var mode=Label(body,"Info",$"{ClanClientContract.ModeName(detail.clan.joinMode)} · {detail.clan.memberCount}/{detail.clan.maximumMembers}명",27,0,0,1,1,TextAnchor.MiddleLeft);
            MidnightLobbyPresentation.Top(mode.rectTransform,0,1,82,126);
            var leader=Label(body,"Leader","클랜장: "+Array.Find(detail.members,m=>m.role=="LEADER")?.displayName,25,0,0,1,1,TextAnchor.MiddleLeft);
            leader.color=Muted;MidnightLobbyPresentation.Top(leader.rectTransform,0,1,128,172);
            var viewport=ShopCatalogView.Rect("DescriptionViewport",body);
            viewport.anchorMin=Vector2.zero;viewport.anchorMax=Vector2.one;
            viewport.offsetMin=new Vector2(0,128);viewport.offsetMax=new Vector2(0,-195);
            detailDescription=ReadableText(viewport,"Description",string.IsNullOrWhiteSpace(detail.clan.description)?"아직 소개가 없어요.":detail.clan.description);
            FitDetail();
            string op=detail.clan.joinMode=="OPEN"?"JOIN":"APPLY";
            var button=Button(body,"Join",ClanClientContract.ActionName(op),0,0,1,1);
            MidnightLobbyPresentation.BottomBox((RectTransform)button.transform,0,1,0,100);
            detailJoin=button;detailClan=detail.clan;
            if(midnightApplied)
            {
                modal.GetComponent<Image>().color=new Color(.005f,.012f,.04f,.69f);
                var title=panel.Find("Title").GetComponent<Text>();
                MidnightLobbyTheme.DisplayTypography(title,74);
                MidnightSecondaryPresentation.Place(title,.066f,.87f,.80f,.988f);
                var close=panel.Find("Close");
                MidnightSecondaryPresentation.Place(close,.855f,.887f,.967f,.972f);
                var cross=close.GetComponentInChildren<Text>();cross.text="×";MidnightLobbyTheme.Typography(cross,55);
                if(CrestVariant(detail.clan)==0)
                    MidnightPanelArt.Place(panel,"Crest","clan",1,new Rect(29,301,453,183),.012f,.571f,.988f,.89f);
                else PlaceCrest(panel,detail.clan,.256f,.571f,.744f,.89f);
                ShopCatalogView.Stretch(body,.065f,.05f,.935f,.57f);
                MidnightSecondaryPresentation.Place(name,0,.796f,1,1);
                MidnightLobbyTheme.DisplayTypography(name,77);name.resizeTextMinSize=31;name.alignment=TextAnchor.MiddleCenter;
                MidnightSecondaryPresentation.Place(mode,0,.65f,1,.812f);
                MidnightLobbyTheme.Typography(mode,40);mode.alignment=TextAnchor.MiddleCenter;
                MidnightSecondaryPresentation.Place(leader,0,.522f,1,.662f);
                MidnightLobbyTheme.Typography(leader,37,FontStyle.Normal);leader.resizeTextMinSize=23;leader.alignment=TextAnchor.MiddleCenter;
                ShopCatalogView.Stretch(viewport,.03f,.274f,.97f,.47f);
                detailDescription.alignment=TextAnchor.UpperCenter;detailDescription.fontSize=40;
                MidnightSecondaryPresentation.Place(button,0,.015f,1,.262f);
                var joinLabel=button.GetComponentInChildren<Text>();
                MidnightLobbyTheme.DisplayTypography(joinLabel,70);joinLabel.resizeTextMinSize=27;
            }
            RefreshEligibility(state,policy,canAct,elapsed,false);
            button.onClick.AddListener(()=>{CloseModal();join(op);});
        }
        private void FitDetail()
        {
            detailBounds=safeRoot.rect.size;
            if(midnightApplied)
            {
                detailPanel.anchoredPosition=new Vector2(0,Mathf.Clamp((detailBounds.y-1140)*.16f,0,62)*-1);
                detailPanel.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,1140);
                detailPanel.localScale=Vector3.one*Mathf.Min(1,detailBounds.y*.95f/1140);
                return;
            }
            // Header and footer stay visible. Only the introduction scrolls at the height cap.
            const float minimumLayoutHeight=600;
            float available=Mathf.Max(0,detailBounds.y*.95f);
            float desired=Mathf.Clamp(490+detailDescription.preferredHeight,minimumLayoutHeight,840);
            // Keep a usable viewport below the fixed rows on short windows. Scale only the
            // centered panel, not the full-area input blocker, and restore 1:1 on resize.
            float height=Mathf.Max(minimumLayoutHeight,Mathf.Min(desired,available));
            detailPanel.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,height);
            detailPanel.localScale=Vector3.one*Mathf.Min(1,available/minimumLayoutHeight);
        }
        public void ShowForm(ClanPolicyDto policy,ClanDetail existing,Action<string,string,string,string> accepted)
        {
            bool editing=existing!=null;Modal(editing?"클랜 설정":"클랜 만들기",out var body);
            Label(body,"NameLabel",editing?existing.clan.name:$"클랜 이름 ({policy.nameMinimum}~{policy.nameMaximum}자)",27,.04f,.88f,.96f,.98f,TextAnchor.MiddleLeft);
            InputField name=editing?null:Input(body,"NameInput","클랜 이름",.04f,.77f,.96f,.88f,policy.nameMaximum*2);
            Label(body,"DescriptionLabel","소개 (한 줄)",24,.04f,.66f,.96f,.75f,TextAnchor.MiddleLeft);
            var description=Input(body,"DescriptionInput","함께할 왹져에게 한마디",.04f,.52f,.96f,.66f,policy.descriptionMaximum*2,true);description.text=existing?.clan.description??"";
            InputField notice=null;
            if(editing){Label(body,"NoticeLabel","공지 (한 줄 · 멤버에게만 표시)",24,.04f,.43f,.96f,.52f,TextAnchor.MiddleLeft);notice=Input(body,"NoticeInput","클랜 공지",.04f,.27f,.96f,.43f,policy.noticeMaximum*2,true);notice.text=existing.notice??"";}
            string mode=existing?.clan.joinMode??"OPEN";
            var modeButton=Button(body,"JoinMode",ClanClientContract.ModeName(mode),.04f,.14f,.49f,.25f);
            long formKey=editing?existing.clan.clanId:0;
            if(draftClanId==formKey){if(name!=null)name.text=draftName??"";description.text=draftDescription??"";if(notice!=null)notice.text=draftNotice??"";mode=draftMode??mode;}
            draftClanId=formKey;
            Action remember=()=>{draftName=name?.text;draftDescription=description.text;draftNotice=notice?.text;draftMode=mode;};
            remember();
            if(name!=null)name.onValueChanged.AddListener(_=>remember());
            description.onValueChanged.AddListener(_=>remember());if(notice!=null)notice.onValueChanged.AddListener(_=>remember());
            modeButton.GetComponentInChildren<Text>().text=ClanClientContract.ModeName(mode);
            modeButton.onClick.AddListener(()=>{mode=mode=="OPEN"?"APPROVAL":"OPEN";modeButton.GetComponentInChildren<Text>().text=ClanClientContract.ModeName(mode);remember();});
            var formStatus=Label(body,"Cost",editing?"클랜장만 변경할 수 있어요.":$"생성 비용 {policy.creationGold:N0} 골드",23,.51f,.14f,.96f,.25f);
            var save=Button(body,"Save",editing?"저장":"생성 내용 확인",.08f,.01f,.92f,.12f);
            save.onClick.AddListener(()=>{string n=name==null?"":name.text,d=description.text,no=notice==null?"":notice.text;
                string error=ClanClientContract.FormError(policy,editing,n,d,no);
                if(error!=null){formStatus.text=error;formStatus.color=new Color(1,.65f,.65f);return;}
                remember();CloseModal();accepted(n,d,no,mode);});
        }
        public void Confirm(string title,string message,Action accepted)
        {
            Modal(title,out var body);Label(body,"Message",message,30,.06f,.27f,.94f,.94f,TextAnchor.UpperLeft);
            var cancel=Button(body,"Cancel","취소",.05f,.04f,.47f,.20f);cancel.onClick.AddListener(CloseModal);
            var confirm=Button(body,"Confirm","확인",.53f,.04f,.95f,.20f);confirm.onClick.AddListener(()=>{CloseModal();accepted();});
        }
        private void ShowActions(string name,string[] operations,Action<string> selected)
        {
            Modal(name,out var body);for(int i=0;i<operations.Length;i++){string op=operations[i];float top=.92f-i*.24f;var button=Button(body,op,ClanClientContract.ActionName(op),.08f,top-.18f,.92f,top);button.onClick.AddListener(()=>{CloseModal();selected(op);});}
        }
        private RectTransform Modal(string title,out RectTransform body)
        {
            CloseModal();var overlay=ShopCatalogView.Rect("ClanModal",safeRoot);ShopCatalogView.Stretch(overlay,0,0,1,1);
            var blocker=overlay.gameObject.AddComponent<Image>();blocker.color=new Color(.035f,.065f,.115f,1);blocker.raycastTarget=true;modal=overlay.gameObject;
            var panel=ShopCatalogView.Rect("Panel",overlay);ShopCatalogView.Stretch(panel,.025f,.025f,.975f,.975f);var frame=panel.gameObject.AddComponent<ClanSurfaceGraphic>();frame.color=new Color(.035f,.065f,.115f,1);frame.border=new Color(.27f,.46f,.59f,.75f);
            var heading=Label(panel,"Title",title,37,.06f,.89f,.76f,.98f,TextAnchor.MiddleLeft);if(MidnightLobbyTheme.IsPresentationTarget(panel))MidnightLobbyTheme.DisplayTypography(heading,56,false);
            var close=Button(panel,"Close","닫기",.78f,.90f,.95f,.97f);close.onClick.AddListener(CloseModal);
            body=ShopCatalogView.Rect("Body",panel);ShopCatalogView.Stretch(body,.03f,.035f,.97f,.88f);return panel;
        }
        public void CloseModal(){detailJoin=null;detailClan=null;detailPanel=null;detailDescription=null;if(modal!=null){modal.SetActive(false);if(Application.isPlaying)Destroy(modal);else DestroyImmediate(modal);modal=null;}}
        private void OnDisable(){CloseModal();}
        private void ClearRows(){for(int i=content.childCount-1;i>=0;i--){var child=content.GetChild(i).gameObject;child.SetActive(false);if(Application.isPlaying)Destroy(child);else DestroyImmediate(child);}}
        private RectTransform Row(string name,float height,bool frame=true){var row=ShopCatalogView.Rect(name,content);row.gameObject.AddComponent<LayoutElement>().preferredHeight=height;if(frame){var surface=row.gameObject.AddComponent<ClanSurfaceGraphic>();surface.color=new Color(.055f,.105f,.17f,.97f);surface.raycastTarget=true;}return row;}
        private void TextRow(string text,float height){var row=Row("Text",height);Label(row,"Label",text,27,.035f,.05f,.965f,.95f,TextAnchor.UpperLeft);}
        private Button AddAction(Transform parent,string name,string label,float x0,float y0,float x1,float y1,Action action,bool mutation=true){var button=Button(parent,name,label,x0,y0,x1,y1);button.onClick.AddListener(()=>action());if(mutation)mutationButtons.Add(button);return button;}
        public static Text Label(Transform parent,string name,string value,int size,float x0,float y0,float x1,float y1,TextAnchor alignment=TextAnchor.MiddleCenter)
        {var text=ShopCatalogView.Label(parent,name,value,size,x0,y0,x1,y1,alignment);text.supportRichText=false;text.color=Ink;text.resizeTextMaxSize=size;text.resizeTextMinSize=Mathf.Max(18,size-7);text.raycastTarget=false;return text;}
        public static Button Button(Transform parent,string name,string value,float x0,float y0,float x1,float y1)
        {
            var surface=Surface(parent,name,x0,y0,x1,y1,new Color(.08f,.19f,.27f,.98f));surface.border=new Color(.28f,.68f,.78f,.85f);surface.corner=12;surface.thickness=1.8f;
            var button=surface.gameObject.AddComponent<Button>();button.targetGraphic=surface;var colors=button.colors;colors.normalColor=Color.white;colors.highlightedColor=new Color(.85f,.95f,1);colors.pressedColor=new Color(.66f,.82f,.9f);colors.disabledColor=new Color(.5f,.55f,.6f,.5f);button.colors=colors;
            Label(surface.transform,"Text",value,27,.055f,.06f,.945f,.94f).fontStyle=FontStyle.Bold;
            if(MidnightLobbyTheme.IsPresentationTarget(parent))StyleMidnightButton(button);return button;
        }
        public void ApplyMidnightPresentation(bool joined)
        {
            midnightApplied=true;
            safeRoot.offsetMin=new Vector2(48,MidnightLobbyTheme.ContentBottom+Mathf.Max(0,lastBottom));safeRoot.offsetMax=new Vector2(-48,-165);
            var backdrop=safeRoot.Find("Backdrop")?.GetComponent<ClanSurfaceGraphic>();if(backdrop!=null)backdrop.enabled=false;
            var badge=MidnightPanelArt.Place(safeRoot,"HeaderShield","clan",0,new Rect(28,103,80,62),0,0,1,1);
            MidnightLobbyPresentation.Top(badge.rectTransform,.009f,.174f,38,163);
            titleText.text=joined?"내 클랜":"클랜";subtitleText.gameObject.SetActive(!joined);
            MidnightLobbyPresentation.Top(titleText.rectTransform,.188f,.681f,23,189);MidnightLobbyTheme.DisplayTypography(titleText,120);
            MidnightLobbyPresentation.Top(subtitleText.rectTransform,.025f,.975f,171,246);MidnightLobbyTheme.Typography(subtitleText,37,FontStyle.Normal);subtitleText.color=Ink;
            MidnightLobbyPresentation.Top((RectTransform)createButton.transform,.684f,.989f,76,164);
            MidnightLobbyPresentation.Top(toolbar,.01f,.985f,268,370);
            MidnightLobbyPresentation.Top(listTitle.rectTransform,.012f,.75f,404,485);MidnightLobbyTheme.DisplayTypography(listTitle,64);
            MidnightLobbyPresentation.Top((RectTransform)refreshButton.transform,.79f,.975f,joined?51:411,joined?136:477);
            MidnightLobbyTheme.Typography(searchInput.textComponent,33,FontStyle.Normal);
            if(searchInput.placeholder is Text prompt)MidnightLobbyTheme.Typography(prompt,33,FontStyle.Normal);
            var layout=content.GetComponent<VerticalLayoutGroup>();layout.padding=new RectOffset(3,3,joined?3:42,12);
            layout.spacing=joined?13:18;
            scroll.viewport.anchorMin=new Vector2(-.009f,0);scroll.viewport.anchorMax=new Vector2(1.009f,1);
            scroll.viewport.offsetMin=new Vector2(0,joined?105:190);scroll.viewport.offsetMax=new Vector2(0,joined?-275:-460);
            MidnightLobbyPresentation.BottomBox((RectTransform)previousButton.transform,.08f,.28f,95,75);
            MidnightLobbyPresentation.BottomBox((RectTransform)nextButton.transform,.72f,.92f,95,75);
            MidnightLobbyPresentation.BottomBox(pageText.rectTransform,.30f,.70f,95,75);
            MidnightLobbyPresentation.BottomBox(statusText.rectTransform,.025f,retryButton.gameObject.activeSelf?.64f:.975f,8,75);MidnightLobbyTheme.Typography(statusText,25,FontStyle.Normal);
            MidnightLobbyPresentation.BottomBox((RectTransform)retryButton.transform,.67f,.975f,8,75);
            foreach(var button in new[]{refreshButton,searchButton,createButton,previousButton,nextButton,retryButton})StyleMidnightButton(button);
            MidnightLobbyTheme.DisplayTypography(createButton.GetComponentInChildren<Text>(true),43);
            MidnightLobbyTheme.Typography(searchButton.GetComponentInChildren<Text>(true),41);
        }
        public static void StyleMidnightButton(Button button)
        {
            if(button==null)return;var surface=button.GetComponent<ClanSurfaceGraphic>();if(surface==null)return;
            bool primary=button.name=="Create"||button.name=="Join"||button.name=="Save"||button.name=="Approve";
            surface.UseMidnightButton(primary);surface.raycastTarget=true;
            var label=button.GetComponentInChildren<Text>(true);if(label!=null){MidnightLobbyTheme.Typography(label,32);label.color=primary?new Color(.025f,.065f,.10f):Ink;}
            var colors=button.colors;colors.normalColor=Color.white;colors.highlightedColor=new Color(.90f,.97f,1);colors.pressedColor=new Color(.63f,.78f,.88f);colors.disabledColor=new Color(.43f,.49f,.58f,.55f);colors.fadeDuration=.09f;button.colors=colors;
        }
        private static ClanSurfaceGraphic Surface(Transform parent,string name,float x0,float y0,float x1,float y1,Color fill)
        {var rect=ShopCatalogView.Rect(name,parent);ShopCatalogView.Stretch(rect,x0,y0,x1,y1);var graphic=rect.gameObject.AddComponent<ClanSurfaceGraphic>();graphic.color=fill;return graphic;}
        private void Emblem(Transform parent,string name,float x0,float y0,float x1,float y1,bool shield)
        {
            var backing=Surface(parent,name,x0,y0,x1,y1,new Color(.11f,.22f,.31f,1));backing.shape=shield?ClanSurfaceGraphic.Shape.Shield:ClanSurfaceGraphic.Shape.Circle;backing.border=shield?new Color(.75f,.69f,.43f):new Color(.38f,.53f,.67f);backing.thickness=shield?6:2;backing.raycastTarget=false;
            var picture=ShopCatalogView.Rect("Mascot",backing.transform);ShopCatalogView.Stretch(picture,.16f,.12f,.84f,.84f);
            if(mascotSprite!=null){var image=picture.gameObject.AddComponent<Image>();image.sprite=mascotSprite;image.preserveAspect=true;image.raycastTarget=false;}
            else {var fallback=Label(picture,"Fallback","왹",40,0,0,1,1);fallback.color=Accent;}
        }
        private static string Preview(string value,int length)
        {
            if(string.IsNullOrEmpty(value))return "소개가 아직 없어요.";
            int[] elements=StringInfo.ParseCombiningCharacters(value);
            return elements.Length<=length?value:value.Substring(0,elements[length])+"…";
        }
        public static char ValidateSingleLineText(string text,int index,char character)
        {
            // InputField uses this both for typed/pasted characters and programmatic .text assignment.
            return char.IsControl(character)||char.GetUnicodeCategory(character)==UnicodeCategory.Format||character=='<'||character=='>'?'\0':character;
        }
        private static InputField Input(Transform parent,string name,string placeholder,float x0,float y0,float x1,float y1,int maximum,bool filterSingleLine=false)
        {
            var rect=ShopCatalogView.Rect(name,parent);ShopCatalogView.Stretch(rect,x0,y0,x1,y1);var background=rect.gameObject.AddComponent<ClanSurfaceGraphic>();background.color=new Color(.07f,.12f,.19f,.98f);background.border=new Color(.3f,.43f,.58f,.85f);
            var input=rect.gameObject.AddComponent<InputField>();input.targetGraphic=background;input.characterLimit=maximum;input.contentType=InputField.ContentType.Standard;input.lineType=InputField.LineType.SingleLine;
            if(filterSingleLine)input.onValidateInput=ValidateSingleLineText;
            input.textComponent=Label(rect,"Text","",28,.035f,.06f,.965f,.94f,TextAnchor.MiddleLeft);input.textComponent.resizeTextForBestFit=false;
            var hint=Label(rect,"Placeholder",placeholder,25,.035f,.06f,.965f,.94f,TextAnchor.MiddleLeft);hint.color=new Color(.43f,.56f,.62f);input.placeholder=hint;
            input.caretColor=new Color(.4f,.9f,.95f);input.customCaretColor=true;return input;
        }
    }
}
