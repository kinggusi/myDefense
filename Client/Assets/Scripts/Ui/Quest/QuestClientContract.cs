using System;
using System.Collections.Generic;

public static class QuestClientContract
{
    public static bool IsBalanceCap(string error)
    {
        if (string.IsNullOrWhiteSpace(error)) return false;
        try
        {
            var code = Newtonsoft.Json.Linq.JObject.Parse(error)["code"];
            return code?.Type == Newtonsoft.Json.Linq.JTokenType.String && (string)code == "QUEST_BALANCE_CAP";
        }
        catch (Newtonsoft.Json.JsonException) { return false; }
    }

    public static QuestClaimResponse ReadClaim(string json)
    {
        try{var document=Newtonsoft.Json.Linq.JObject.Parse(json);
            if(!CompleteCurrencyObject(document["wallet"])||!CompleteCurrencyObject(document["reward"]))return null;
            var value=UnityEngine.JsonUtility.FromJson<QuestClaimResponse>(json);return ValidClaim(value)?value:null;}
        catch(Exception){return null;}
    }
    public static QuestBoardResponse ReadBoard(string json,string username)
    {
        try{var document=Newtonsoft.Json.Linq.JObject.Parse(json);
            if(!CompleteCurrencyObject(document["wallet"]))return null;
            foreach(var reward in document.SelectTokens("$..reward"))if(!CompleteCurrencyObject(reward))return null;
            var value=UnityEngine.JsonUtility.FromJson<QuestBoardResponse>(json);return ValidBoard(value,username)?value:null;}
        catch(Exception){return null;}
    }
    private static bool CompleteCurrencyObject(Newtonsoft.Json.Linq.JToken token)
    {
        if(!(token is Newtonsoft.Json.Linq.JObject value))return false;
        foreach(string field in new[]{"gold","universalPiece","diamond"})
        {
            var number=value[field];
            if(number==null||number.Type!=Newtonsoft.Json.Linq.JTokenType.Integer)return false;
            long amount=(long)number;if(amount<0||amount>int.MaxValue)return false;
        }
        return true;
    }
    public static bool ValidWallet(QuestWalletDto wallet)=>wallet!=null&&wallet.gold>=0&&wallet.universalPiece>=0&&wallet.diamond>=0;
    private static bool ValidReward(QuestRewardDto reward)=>reward!=null&&reward.gold>=0&&reward.universalPiece>=0&&reward.diamond>=0;
    public static bool ValidClaim(QuestClaimResponse response)=>response!=null&&!string.IsNullOrEmpty(response.rewardKey)&&ValidReward(response.reward)&&ValidWallet(response.wallet);
    public static bool ValidBoard(QuestBoardResponse value,string username)
    {
        if(value==null||value.username!=username||!DateTimeOffset.TryParse(value.serverTime,out _)||!ValidWallet(value.wallet)
            ||!ValidCycle(value.daily,"DAILY")||!ValidCycle(value.weekly,"WEEKLY")||value.achievements==null)return false;
        var ids=new HashSet<string>();
        foreach(var item in value.achievements)
            if(item==null||string.IsNullOrEmpty(item.achievementId)||!ids.Add(item.achievementId)||item.progress<0||item.targetAmount<=0||!ValidReward(item.reward))return false;
        return true;
    }
    private static bool ValidCycle(QuestCycleDto cycle,string type)
    {
        if(cycle==null||cycle.cycleType!=type||string.IsNullOrEmpty(cycle.cycleKey)||!DateTimeOffset.TryParse(cycle.nextResetAt,out _)
            ||cycle.activityPoints<0||cycle.quests==null||cycle.milestones==null)return false;
        var ids=new HashSet<string>();
        foreach(var item in cycle.quests)
            if(item==null||string.IsNullOrEmpty(item.questId)||!ids.Add(item.questId)||item.progress<0||item.targetAmount<=0||!ValidReward(item.reward))return false;
        foreach(var item in cycle.milestones)if(item==null||item.requiredActivityPoints<0||!ValidReward(item.reward))return false;
        return true;
    }
    public const string BoardPath = "/quests?username=";
    public const string QuestClaimPath = "/quests/claims";
    public const string MilestoneClaimPath = "/quests/milestone-claims";
    public const string AchievementClaimPath = "/quests/achievement-claims";

    public static QuestCycleDto SelectCycle(QuestBoardResponse board, bool weekly)
        => weekly ? board?.weekly : board?.daily;

    public static int CountClaimable(QuestCycleDto cycle)
    {
        if (cycle == null) return 0;
        int count = 0;
        if (cycle.quests != null)
            foreach (QuestItemDto quest in cycle.quests)
                if (quest != null && quest.completed && !quest.claimed) count++;
        if (cycle.milestones != null)
            foreach (QuestMilestoneDto milestone in cycle.milestones)
                if (milestone != null && milestone.unlocked && !milestone.claimed) count++;
        return count;
    }

    public static int CountClaimable(QuestAchievementDto[] achievements)
    {
        if (achievements == null) return 0;
        int count = 0;
        foreach (QuestAchievementDto achievement in achievements)
            if (achievement != null && achievement.completed && !achievement.claimed) count++;
        return count;
    }

    public static string FormatReward(QuestRewardDto reward)
    {
        if (reward == null) return "보상 없음";
        var parts = new List<string>(3);
        if (reward.gold > 0) parts.Add("Gold " + reward.gold.ToString("N0"));
        if (reward.universalPiece > 0) parts.Add("왹져 DNA " + reward.universalPiece.ToString("N0"));
        if (reward.diamond > 0) parts.Add("Gem " + reward.diamond.ToString("N0"));
        return parts.Count == 0 ? "보상 없음" : string.Join(" / ", parts);
    }

    public static string FormatProgress(long progress, long target)
        => Math.Min(Math.Max(0L, progress), Math.Max(0L, target)).ToString("N0") + " / " + Math.Max(0L, target).ToString("N0");

    public static string FormatReset(string resetIso, string serverTimeIso)
    {
        if (!DateTimeOffset.TryParse(resetIso, out DateTimeOffset reset)
            || !DateTimeOffset.TryParse(serverTimeIso, out DateTimeOffset serverTime))
            return "서버 기준";

        TimeSpan remaining = reset - serverTime;
        if (remaining < TimeSpan.Zero) remaining = TimeSpan.Zero;
        return remaining.TotalDays >= 1
            ? ((int)remaining.TotalDays) + "일 " + remaining.Hours + "시간 후"
            : remaining.Hours + "시간 " + remaining.Minutes + "분 후";
    }

    public static string NewRequestId() => Guid.NewGuid().ToString("N");
}
