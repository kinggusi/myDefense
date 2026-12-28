using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

public sealed class QuestController : MonoBehaviour
{
    private const string ScreenResource = "Prefabs/Lobby/Quest/QuestScreen";
    private const string ShortcutResource = "Prefabs/Lobby/Quest/QuestShortcut";
    private const string Received = "보상을 받았습니다.";
    private const string AlreadyReceived = "이미 받은 보상입니다.";
    private const string BalanceCap = "보유 한도 초과 · 재화를 사용한 뒤 다시 받아 주세요.";

    private LobbyManager lobby;
    private QuestUiView view;
    private QuestShortcutView shortcut;
    private QuestBoardResponse board;
    private Tab selectedTab;
    private bool requesting;
    private bool boardFresh;
    private bool reconcileClaimWallet;
    private string boardFailure;
    private int requestVersion;
    private System.Func<bool> RequestGuard()
    {
        int version=++requestVersion;string username=lobby.CurrentUsername;
        var session=MyDefense.Auth.AuthSession.Instance;int generation=session?.Generation??0;
        return ()=>
        {
            if(this==null||version!=requestVersion)return false;
            if(lobby!=null&&lobby.CurrentUsername==username&&session==MyDefense.Auth.AuthSession.Instance&&(session==null||session.Generation==generation))return true;
            requesting=false;boardFresh=false;board=null;reconcileClaimWallet=false;boardFailure=null;
            if(shortcut!=null)shortcut.SetClaimable(0);
            SetBusy(true);SetStatus("계정이 변경됐습니다. 퀘스트를 다시 열어 주세요.");
            return false;
        };
    }
    private void OnDestroy(){requestVersion++;}

    public void Initialize(LobbyManager manager)
    {
        if (lobby != null) return;
        lobby = manager;
        Canvas canvas = FindFirstObjectByType<Canvas>();
        GameObject screenPrefab = Resources.Load<GameObject>(ScreenResource);
        GameObject shortcutPrefab = Resources.Load<GameObject>(ShortcutResource);
        if (canvas == null || screenPrefab == null || shortcutPrefab == null || manager.viewObjects.Length <= 2)
        {
            Debug.LogWarning("[Quest] Quest UI Prefab 또는 메인 화면을 찾지 못했습니다.");
            return;
        }

        GameObject screen = Instantiate(screenPrefab, canvas.transform, false);
        screen.name = "QuestScreen";
        view = screen.GetComponent<QuestUiView>();
        if(MidnightLobbyTheme.Enabled)view.ApplyMidnightPresentation();
        screen.SetActive(false);
        shortcut = Instantiate(shortcutPrefab, manager.viewObjects[2].transform, false).GetComponent<QuestShortcutView>();
        shortcut.name = "QuestShortcut";
        RectTransform shortcutRect = shortcut.GetComponent<RectTransform>();
        shortcutRect.anchorMin = shortcutRect.anchorMax = shortcutRect.pivot = new Vector2(0f, 1f);
        shortcutRect.anchoredPosition = new Vector2(28f, -150f);
        if(MidnightLobbyTheme.Enabled)MidnightLobbyPresentation.PositionQuest(shortcut);
        WireEvents();
    }

    private void WireEvents()
    {
        shortcut.button.onClick.AddListener(Open);
        view.closeButton.onClick.AddListener(Close);
        view.dailyTabButton.onClick.AddListener(() => SelectCycle(false));
        view.weeklyTabButton.onClick.AddListener(() => SelectCycle(true));
        view.achievementTabButton.onClick.AddListener(() => SelectTab(Tab.Achievement));
    }

    public void SetLobbyTab(int index)
    {
        if (view != null && view.gameObject.activeSelf && index != 2) Close();
        if (index == 2) RefreshStatus();
    }

    public void RefreshStatus()
    {
        if (requesting || lobby == null || NetworkManager.Instance == null || shortcut == null) return;
        RequestBoard();
    }

    public void Open()
    {
        if (view == null) return;
        view.gameObject.SetActive(true);
        view.transform.SetAsLastSibling();
        if (board != null) Render();
        if (!requesting) RequestBoard();
    }

    public void Close()
    {
        if (view == null) return;
        view.gameObject.SetActive(false);
    }

    private void SelectCycle(bool selectWeekly)
    {
        SelectTab(selectWeekly ? Tab.Weekly : Tab.Daily);
    }

    private void SelectTab(Tab tab)
    {
        selectedTab = tab;
        Render();
    }

    private void RequestBoard(string claimNotice = null)
    {
        if(lobby==null||NetworkManager.Instance==null){Fail(claimNotice);return;}
        requesting = true;
        boardFresh=false;
        SetBusy(true);
        var valid=RequestGuard();
        string path = QuestClientContract.BoardPath + UnityWebRequest.EscapeURL(lobby.CurrentUsername);
        NetworkManager.Instance.Get(path, json =>
        {
            if(!valid())return;
            requesting = false;
            var parsed=QuestClientContract.ReadBoard(json,lobby.CurrentUsername);
            if(parsed==null){Fail(claimNotice);return;}
            board = parsed;boardFresh=true;boardFailure=null;
            if(reconcileClaimWallet){lobby.UpdateQuestWallet(board.wallet.gold,board.wallet.universalPiece,board.wallet.diamond);reconcileClaimWallet=false;}
            shortcut.SetClaimable(QuestClientContract.CountClaimable(board?.daily)
                                  + QuestClientContract.CountClaimable(board?.weekly)
                                  + QuestClientContract.CountClaimable(board?.achievements));
            SetBusy(false);
            if (view.gameObject.activeSelf) RenderWithNotice(claimNotice);
        }, _=>{if(valid())Fail(claimNotice);});
    }

    private void Render() => RenderWithNotice(boardFailure);

    private void RenderWithNotice(string claimNotice)
    {
        if (view == null || board == null) return;
        SetStatus(claimNotice ?? string.Empty);
        if (selectedTab == Tab.Achievement)
        {
            RenderAchievements();
            return;
        }

        bool weekly = selectedTab == Tab.Weekly;
        QuestCycleDto cycle = QuestClientContract.SelectCycle(board, weekly);
        if (cycle == null) return;
        view.titleText.text = weekly ? "주간 퀘스트" : "일일 퀘스트";
        view.activityText.text = "활동도 " + cycle.activityPoints + " / 100";
        view.activitySlider.minValue = 0;
        view.activitySlider.maxValue = 100;
        view.activitySlider.value = cycle.activityPoints;
        view.resetText.text = "초기화 " + QuestClientContract.FormatReset(cycle.nextResetAt, board.serverTime);
        view.dailyTabButton.interactable = weekly;
        view.weeklyTabButton.interactable = !weekly;
        view.achievementTabButton.interactable = true;
        view.StyleMidnightTabs(weekly?1:0);
        SetCyclePanelsVisible(true);
        ClearGenerated(view.milestoneRoot, view.milestoneTemplate.gameObject);
        ClearGenerated(view.questRoot, view.questTemplate.gameObject);

        if (cycle.milestones != null)
            foreach (QuestMilestoneDto milestone in cycle.milestones)
            {
                Button button = Instantiate(view.milestoneTemplate, view.milestoneRoot, false);
                button.gameObject.SetActive(true);
                button.GetComponentInChildren<Text>().text = milestone.requiredActivityPoints + "\n"
                    + QuestClientContract.FormatReward(milestone.reward) + "\n"
                    + (milestone.claimed ? "수령 완료" : milestone.unlocked ? "받기" : "잠김");
                button.interactable = milestone.unlocked && !milestone.claimed && !requesting && boardFresh;
                int points = milestone.requiredActivityPoints;
                button.onClick.AddListener(() => ClaimMilestone(cycle.cycleType, points));
                view.StyleMidnightMilestone(button,points,QuestClientContract.FormatReward(milestone.reward),milestone.claimed,milestone.unlocked);
            }

        if (cycle.quests != null)
            foreach (QuestItemDto quest in cycle.quests)
            {
                Button button = Instantiate(view.questTemplate, view.questRoot, false);
                button.gameObject.SetActive(true);
                button.GetComponentInChildren<Text>().text = quest.title + "\n" + quest.description + "   "
                    + QuestClientContract.FormatProgress(quest.progress, quest.targetAmount) + "\n"
                    + QuestClientContract.FormatReward(quest.reward) + "   "
                    + (quest.claimed ? "수령 완료" : quest.completed ? "받기" : "진행 중");
                button.interactable = quest.completed && !quest.claimed && !requesting && boardFresh;
                string questId = quest.questId;
                button.onClick.AddListener(() => ClaimQuest(questId));
                view.StyleMidnightQuest(button,quest.title,quest.description,QuestClientContract.FormatProgress(quest.progress,quest.targetAmount),QuestClientContract.FormatReward(quest.reward),quest.claimed);
            }
    }

    private void RenderAchievements()
    {
        view.titleText.text = "업적";
        view.resetText.text = "영구 누적";
        view.dailyTabButton.interactable = true;
        view.weeklyTabButton.interactable = true;
        view.achievementTabButton.interactable = false;
        view.StyleMidnightTabs(2);
        SetCyclePanelsVisible(false);
        ClearGenerated(view.milestoneRoot, view.milestoneTemplate.gameObject);
        ClearGenerated(view.questRoot, view.questTemplate.gameObject);

        if (board.achievements != null)
            foreach (QuestAchievementDto achievement in board.achievements)
            {
                Button button = Instantiate(view.questTemplate, view.questRoot, false);
                button.gameObject.SetActive(true);
                button.GetComponentInChildren<Text>().text = achievement.title + "  T" + achievement.tier + "\n"
                    + achievement.description + "   "
                    + QuestClientContract.FormatProgress(achievement.progress, achievement.targetAmount) + "\n"
                    + QuestClientContract.FormatReward(achievement.reward) + "   "
                    + (achievement.claimed ? "수령 완료" : achievement.completed ? "받기" : "진행 중");
                button.interactable = achievement.completed && !achievement.claimed && !requesting && boardFresh;
                string achievementId = achievement.achievementId;
                button.onClick.AddListener(() => ClaimAchievement(achievementId));
                view.StyleMidnightQuest(button,achievement.title+"  T"+achievement.tier,achievement.description,QuestClientContract.FormatProgress(achievement.progress,achievement.targetAmount),QuestClientContract.FormatReward(achievement.reward),achievement.claimed);
            }
    }

    private void SetCyclePanelsVisible(bool visible)
    {
        view.activityText.gameObject.SetActive(visible);
        view.activitySlider.gameObject.SetActive(visible);
        view.milestoneRoot.gameObject.SetActive(visible);
        if (view.questScrollRect != null)
            view.questScrollRect.offsetMax = new Vector2(-30f,
                visible ? -QuestUiView.CycleScrollTop : -QuestUiView.AchievementScrollTop);
        view.SetMidnightCycleLayout(visible);
    }

    private void ClaimQuest(string questId)
    {
        var request = new QuestClaimRequest
        {
            requestId = QuestClientContract.NewRequestId(), username = lobby.CurrentUsername, questId = questId
        };
        PostClaim(QuestClientContract.QuestClaimPath, JsonUtility.ToJson(request));
    }

    private void ClaimMilestone(string cycleType, int points)
    {
        var request = new QuestMilestoneClaimRequest
        {
            requestId = QuestClientContract.NewRequestId(), username = lobby.CurrentUsername,
            cycleType = cycleType, requiredActivityPoints = points
        };
        PostClaim(QuestClientContract.MilestoneClaimPath, JsonUtility.ToJson(request));
    }

    private void ClaimAchievement(string achievementId)
    {
        var request = new QuestAchievementClaimRequest
        {
            requestId = QuestClientContract.NewRequestId(), username = lobby.CurrentUsername,
            achievementId = achievementId
        };
        PostClaim(QuestClientContract.AchievementClaimPath, JsonUtility.ToJson(request));
    }

    private void PostClaim(string path, string body)
    {
        if (requesting||!boardFresh||NetworkManager.Instance==null) return;
        requesting = true;
        boardFresh=false;
        SetBusy(true);
        var valid=RequestGuard();
        NetworkManager.Instance.PostJson(path, body, json =>
        {
            if(!valid())return;
            var response=QuestClientContract.ReadClaim(json);
            if(response==null){RecoverClaim();return;}
            lobby.UpdateQuestWallet(response.wallet.gold, response.wallet.universalPiece, response.wallet.diamond);
            requesting = false;
            string notice = response.alreadyProcessed ? AlreadyReceived : Received;
            SetStatus(notice);
            RequestBoard(notice);
        }, error=>{if(valid())RecoverClaim(error);});
    }

    private void RecoverClaim(string error = null)
    {
        requesting=false;boardFresh=false;
        reconcileClaimWallet=true;
        string notice = QuestClientContract.IsBalanceCap(error) ? BalanceCap : null;
        SetStatus(notice ?? "보상 수령 여부 확인 중…");
        RequestBoard(notice);
    }

    private void Fail(string claimNotice)
    {
        requesting = false;
        boardFresh=false;
        // A failed GET does not invalidate a confirmed POST. Keep stale claims locked until a fresh board arrives.
        switch(claimNotice)
        {
            case Received: boardFailure="보상 수령 완료 · 목록 갱신 실패";break;
            case AlreadyReceived: boardFailure="이미 받은 보상 · 목록 갱신 실패";break;
            case BalanceCap: boardFailure="보유 한도 초과로 미수령 · 목록 갱신 실패";break;
            default:
                if(boardFailure==null)boardFailure=reconcileClaimWallet
                    ? "수령 여부 미확인 · 다시 열어 확인하세요."
                    : "퀘스트 조회 실패 · 다시 열어 주세요.";
                break;
        }
        SetBusy(false);
        if(view!=null&&view.gameObject.activeInHierarchy&&board!=null)Render();
        else SetStatus(boardFailure);
    }

    private void SetBusy(bool busy)
    {
        if (view?.inputCanvasGroup == null) return;
        // Network 요청 중에도 닫기와 로비 탭 이동은 항상 가능해야 한다.
        // 중복 보상 요청은 requesting guard가 막고, 새로 그린 보상 버튼은 Render에서 잠근다.
        view.inputCanvasGroup.interactable = true;
        view.inputCanvasGroup.blocksRaycasts = true;
        view.closeButton.interactable = true;
        if(busy)
        {
            if(view.questRoot!=null)foreach(var button in view.questRoot.GetComponentsInChildren<Button>(true))button.interactable=false;
            if(view.milestoneRoot!=null)foreach(var button in view.milestoneRoot.GetComponentsInChildren<Button>(true))button.interactable=false;
        }
    }

    private void SetStatus(string message)
    {
        if (view?.statusText != null) view.statusText.text = message;
    }

    private static void ClearGenerated(Transform root, GameObject template)
    {
        if (root == null) return;
        for (int index = root.childCount - 1; index >= 0; index--)
        {
            GameObject child = root.GetChild(index).gameObject;
            if (child != template)
            {
                child.SetActive(false);
                if(Application.isPlaying)Destroy(child);else DestroyImmediate(child);
            }
        }
    }

    private enum Tab
    {
        Daily,
        Weekly,
        Achievement
    }

}
