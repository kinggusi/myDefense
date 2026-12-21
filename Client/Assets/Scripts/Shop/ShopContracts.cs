using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using GachaShop.Core;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace MyDefense.Shop
{
    [Serializable] public sealed class ShopWallet { public int gold, diamond, universalPiece, growthCell; }
    [Serializable] public sealed class ShopOffer
    {
        public string offerId, slotKey, category, currencyType, rewardType, grade;
        public int price, regularPrice, rewardAmount, remainingPurchases, discountRemaining;
        public long alienId;
        public bool purchased;
        public bool CanBuy => !purchased && remainingPurchases != 0;
    }
    [Serializable] public sealed class ShopCatalog
    {
        public string serverTime, dayKey, weekKey, dailyResetAt, weeklyResetAt, catalogRevision;
        public ShopWallet wallet;
        public ShopOffer[] offers;
        public int rerollsRemaining, luckyPurchasesRemaining;
        public bool adAvailable, developmentAd;
    }
    [Serializable] public sealed class ShopPurchaseRequest
    {
        public string requestId, offerId, slotKey, expectedRevision, expectedCurrency;
        public int expectedPrice;
        public static ShopPurchaseRequest Confirm(ShopCatalog catalog, ShopOffer offer) => new ShopPurchaseRequest
        { requestId = Guid.NewGuid().ToString(), offerId = offer.offerId, slotKey = offer.slotKey ?? "",
          expectedRevision = catalog.catalogRevision, expectedCurrency = offer.currencyType, expectedPrice = offer.price };
    }
    [Serializable] public sealed class ShopPurchaseResponse
    {
        public string requestId, offerId, currencyType, rewardType;
        public int chargedPrice, rewardAmount;
        public long alienId;
        public GachaPurchaseResponse gacha;
        public ShopCatalog catalog;
    }
    [Serializable] public sealed class ShopChallengeRequest { public string requestId; }
    [Serializable] public sealed class ShopChallenge { public string challengeId, expiresAt; public bool developmentAd; }
    [Serializable] public sealed class ShopRerollRequest { public string requestId, challengeId, expectedRevision; }
    [Serializable] public sealed class ShopRerollResponse { public string requestId; public ShopCatalog catalog; }
    [Serializable] public sealed class ShopPendingRequest { public string kind, json; }

    public static class ShopResponseValidation
    {
        public static ShopCatalog ReadCatalog(string json)
        {
            // JsonUtility silently treats missing balances as zero, which is also a valid balance.
            var document = JObject.Parse(json, new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });
            if (!(document["wallet"] is JObject wallet)) throw new FormatException();
            foreach (var field in new[] { "gold", "diamond", "universalPiece", "growthCell" })
                if (wallet[field]?.Type != JTokenType.Integer) throw new FormatException();
            var catalog = document.ToObject<ShopCatalog>();
            if (!ValidCatalog(catalog)) throw new FormatException();
            return catalog;
        }

        public static bool ValidCatalog(ShopCatalog catalog)
        {
            var wallet = catalog?.wallet;
            if (wallet == null || wallet.gold < 0 || wallet.diamond < 0 || wallet.growthCell < 0 || wallet.universalPiece < 0
                || string.IsNullOrWhiteSpace(catalog.catalogRevision) || catalog.rerollsRemaining < 0 || catalog.luckyPurchasesRemaining < -1
                || catalog.offers == null || catalog.offers.Length == 0) return false;
            var seen = new HashSet<(string, string)>();
            foreach (var offer in catalog.offers)
            {
                if (offer == null || string.IsNullOrWhiteSpace(offer.offerId) || !seen.Add((offer.offerId, offer.slotKey ?? ""))
                    || (offer.currencyType != "GOLD" && offer.currencyType != "DIAMOND")
                    || offer.price <= 0 || offer.regularPrice < offer.price || offer.rewardAmount <= 0
                    || offer.remainingPurchases < -1 || offer.discountRemaining < 0) return false;
                bool slotted = offer.category == "DAILY" || offer.category == "LUCKY";
                if (slotted != !string.IsNullOrWhiteSpace(offer.slotKey)) return false;
                switch (offer.rewardType)
                {
                    case "GACHA":
                        if (offer.category != "GACHA" || offer.alienId != 0) return false;
                        break;
                    case "ALIEN_PIECE":
                        if (offer.category != "DAILY" || offer.alienId <= 0 || string.IsNullOrWhiteSpace(offer.grade)) return false;
                        break;
                    case "DNA": case "GOLD": case "GROWTH_CELL":
                        if ((offer.category != "RESOURCE" && offer.category != "LUCKY") || offer.alienId != 0) return false;
                        break;
                    default: return false;
                }
            }
            return true;
        }

        public static bool Matches(ShopPurchaseRequest request, ShopPurchaseResponse receipt)
        {
            if (request == null || receipt == null || string.IsNullOrEmpty(request.requestId)
                || receipt.requestId != request.requestId || receipt.offerId != request.offerId
                || receipt.currencyType != request.expectedCurrency || receipt.chargedPrice != request.expectedPrice
                || !ValidCatalog(receipt.catalog)) return false;
            // This is the receipt's own post-purchase snapshot, not today's catalog. A final discount
            // changes the next price, so only the confirmed request determines the expected charge.
            var offer = Array.Find(receipt.catalog.offers, item => item.offerId == request.offerId
                && (item.slotKey ?? "") == (request.slotKey ?? ""));
            if (offer == null || offer.currencyType != receipt.currencyType || offer.rewardType != receipt.rewardType
                || offer.rewardAmount != receipt.rewardAmount || offer.alienId != receipt.alienId
                || (!string.IsNullOrEmpty(request.slotKey) && !offer.purchased)) return false;
            var gacha = receipt.gacha;
            if (receipt.rewardType != "GACHA") return gacha == null || (string.IsNullOrEmpty(gacha.productId) && gacha.drawCount == 0);
            if (gacha == null || ShopPresentation.GachaOfferId(gacha.productId) != request.offerId
                || gacha.price != receipt.chargedPrice || gacha.currencyType != receipt.currencyType || gacha.remainingDiamond < 0
                || gacha.drawCount != receipt.rewardAmount || gacha.draws?.Length != gacha.drawCount || gacha.rewards == null) return false;
            var counts = new Dictionary<(long, string), int>();
            for (int i = 0; i < gacha.draws.Length; i++)
            {
                var draw = gacha.draws[i];
                if (draw == null || draw.order != i + 1 || draw.alienId <= 0 || string.IsNullOrWhiteSpace(draw.grade)) return false;
                var key = (draw.alienId, draw.grade);
                counts.TryGetValue(key, out int count);
                counts[key] = count + 1;
            }
            foreach (var reward in gacha.rewards)
            {
                if (reward == null || !counts.TryGetValue((reward.alienId, reward.grade), out int count)
                    || reward.occurrenceCount != count || reward.piecesAdded < 0 || reward.currentPieces < 0) return false;
                counts.Remove((reward.alienId, reward.grade));
            }
            return counts.Count == 0;
        }
    }

    public static class ShopPresentation
    {
        public static string Currency(string value) => value == "GOLD" ? "골드" : "다이아";
        public static string Title(ShopOffer offer, string alienName = null)
        {
            switch (offer.rewardType)
            {
                case "GACHA": return "왹져 " + offer.rewardAmount + "회 뽑기";
                case "GOLD": return "골드 " + offer.rewardAmount.ToString("N0");
                case "DNA": return "왹져DNA " + offer.rewardAmount + "개";
                case "GROWTH_CELL": return "성장세포 " + offer.rewardAmount + "개";
                default: return (string.IsNullOrEmpty(alienName) ? offer.grade + " 유닛" : alienName) + " 조각 " + offer.rewardAmount + "개";
            }
        }
        public static bool DevelopmentAdAllowed(bool isDevelopment, string environment, string endpoint, ShopCatalog catalog)
            => isDevelopment && (environment == "local" || environment == "dev") && catalog != null
               && catalog.adAvailable && catalog.developmentAd && Uri.TryCreate(endpoint, UriKind.Absolute, out var uri)
               && uri.IsLoopback && (uri.Scheme == "http" || uri.Scheme == "https");
        public static bool Retryable(long status) => status == 0 || status >= 500 || status == 408 || status == 429;
        public static string GachaOfferId(string legacyId) => legacyId == "ALIEN_GACHA_SINGLE" ? "GACHA_SINGLE" : legacyId == "ALIEN_GACHA_TEN" ? "GACHA_TEN" : legacyId;
        public static bool IsDefinitiveRejection(long status,string code)
        {
            if(status==404)return code=="SHOP_PRODUCT_NOT_FOUND";
            if(status!=400&&status!=409&&status!=422)return false;
            switch(code)
            {
                case "SHOP_QUOTE_CHANGED": case "SHOP_LIMIT_REACHED": case "INSUFFICIENT_ACCOUNT_GOLD":
                case "INSUFFICIENT_DIAMOND": case "SHOP_PRODUCT_INACTIVE": case "SHOP_PRODUCT_NOT_FOUND":
                case "SHOP_BALANCE_CAP": case "SHOP_AD_INVALID": case "SHOP_AD_UNAVAILABLE": return true;
                default:return false;
            }
        }
        public static string Scope(string endpoint, long userId)
        {
            using (var sha = SHA256.Create())
                return "MyDefense.Shop.Pending." + BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(endpoint + "|" + userId))).Replace("-", "");
        }
    }
    public sealed class ShopPendingRequestStore
    {
        private readonly string key;
        public ShopPendingRequestStore(string endpoint, long userId) { key = ShopPresentation.Scope(endpoint, userId); }
        public ShopPendingRequest Load()
        {
            if (!PlayerPrefs.HasKey(key)) return null;
            try
            {
                var value=JsonUtility.FromJson<ShopPendingRequest>(PlayerPrefs.GetString(key));
                if(value==null||string.IsNullOrEmpty(value.json))throw new FormatException();
                if(value.kind=="purchase")
                {
                    var request=JsonUtility.FromJson<ShopPurchaseRequest>(value.json);
                    if(request==null||!Guid.TryParse(request.requestId,out _)||string.IsNullOrEmpty(request.offerId)
                       ||string.IsNullOrEmpty(request.expectedRevision)||string.IsNullOrEmpty(request.expectedCurrency)||request.expectedPrice<0)throw new FormatException();
                }
                else if(value.kind=="reroll")
                {
                    var request=JsonUtility.FromJson<ShopRerollRequest>(value.json);
                    if(request==null||!Guid.TryParse(request.requestId,out _)||!Guid.TryParse(request.challengeId,out _)
                       ||string.IsNullOrEmpty(request.expectedRevision))throw new FormatException();
                }
                else throw new FormatException();
                return value;
            }
            catch (Exception) { throw new InvalidOperationException("저장된 구매 요청을 읽지 못했습니다. 지원 요청이 필요합니다."); }
        }
        public void Save(string kind, string json) { PlayerPrefs.SetString(key, JsonUtility.ToJson(new ShopPendingRequest {kind=kind,json=json})); PlayerPrefs.Save(); }
        public void Clear() { PlayerPrefs.DeleteKey(key); PlayerPrefs.Save(); }
    }
}
