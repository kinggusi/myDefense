using UnityEngine;
using UnityEngine.UI;

namespace MyDefense.Battle.Presentation
{
    public sealed partial class BattleHudPresentation
    {
        // The atlas holds only the frame, icons and button skins. All values are live.
        private const int DetailWidth = 196, DetailHeight = 145;
        private const float Density = 3f;
        private RectTransform _unitCard, _leader;
        private RawImage _tip, _sellSkin, _mutationSkin, _mutationCoin, _mutationLock, _gradeTag, _dnaIcon, _receipt;
        private readonly Text[] _values = new Text[3];
        private readonly RawImage[] _deltas = new RawImage[3];
        private Text _saleCaption, _unitName, _unitGrade, _skillName, _skillSummary, _dnaTitle, _dnaSummary;
        private Text _mutationLabelOnCard, _priceOnCard, _spent;
        private Font _unitFont;
        private Texture2D _unitAtlas;
        private Rect _unitRect;
        private float _spentUntil;
        private static readonly Color32 Ivory = new(255, 245, 227, 255);

        // Design coordinates are top-down, atlas coordinates are in 3x pixels.
        private static Rect Slice(float x, float y, float w, float h) =>
            new(x / 1024f, 1f - (y + h) / 512f, w / 1024f, h / 512f);

        private static void Box(RectTransform t, float x, float y, float w, float h)
        {
            t.anchorMin = t.anchorMax = t.pivot = Vector2.up;
            t.anchoredPosition = new Vector2(x, -y) * Density;
            t.sizeDelta = new Vector2(w, h) * Density;
        }

        private RawImage Skin(Transform parent, string name, Rect slice, float x, float y, float w, float h)
        {
            var image = Container(parent, name).gameObject.AddComponent<RawImage>();
            image.texture = _unitAtlas;
            image.uvRect = slice;
            image.raycastTarget = false;
            Box(image.rectTransform, x, y, w, h);
            return image;
        }

        private Text CardLabel(Transform parent, string name, float size, Color ink, float x, float y,
            float width, float height, TextAnchor anchor = TextAnchor.MiddleCenter, bool body = false)
        {
            int px = Mathf.RoundToInt(size * Density);
            var t = Label(parent, name, px, ink, anchor);
            t.font = body ? _font : _unitFont;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = Mathf.RoundToInt(px * .72f);
            t.resizeTextMaxSize = px;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            Box(t.rectTransform, x, y, width, height);
            return t;
        }

        private static BattleDrawerButton UnitButton(Transform parent, string name,
            float x, float y, float w, float h, UnityEngine.Events.UnityAction action)
        {
            var hit = Container(parent, name);
            Box(hit,x,y,w,h);
            var target = hit.gameObject.AddComponent<Image>();
            target.color = Color.clear;
            var button = hit.gameObject.AddComponent<BattleDrawerButton>();
            button.targetGraphic = target;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(action);
            return button;
        }

        private void BuildUnitCard()
        {
            _unitFont = Resources.Load<Font>("Lobby/Midnight/Fonts/BlackHanSans-Regular") ?? _font;
            _unitAtlas = Resources.Load<Texture2D>("Battle/Presentation/Orbit/UnitInfo");
            if (_unitAtlas == null) Debug.LogWarning("[BattleHud] UnitInfo atlas missing.", this);
            _unitCard = Container(_root, "UnitCard");
            _unitCard.gameObject.AddComponent<Image>().color = Color.clear;
            _leader = Container(_unitCard, "PointerLine");
            var connector = _leader.gameObject.AddComponent<Image>();
            connector.color = new Color32(122,237,255,169);
            connector.raycastTarget = false;
            var details = Container(_unitCard, "Details");
            Box(details,0,0,DetailWidth,DetailHeight);
            Skin(details,"Frame",Slice(0,0,642,489),-9,-9,214,163);
            UnitButton(details,"Close",166,0,30,27,CloseUnitCard);
            _unitName = CardLabel(details,"UnitName",15,Ivory,10,2,99,23,TextAnchor.MiddleLeft);
            _gradeTag = Skin(details,"GradeTag",Slice(4,492,126,18),59,6,29,15);
            _unitGrade = CardLabel(_gradeTag.rectTransform,"Grade",9.1f,Color.white,0,0,29,15,body:true);
            _receipt = Skin(details,"Receipt",Slice(136,492,180,18),110,5.5f,55,17);
            Skin(_receipt.transform,"Coin",Slice(960,201,48,48),2,1,15,15);
            _spent = CardLabel(_receipt.transform,"Spent",10.5f,new Color32(255,218,129,255),16,0,37,17);
            string[] stats = { "공격력", "공속", "사거리" };
            for (int j=0; j<3; j++)
            {
                float mid = 35 + 63*j;
                CardLabel(details,"Stat"+j,9.9f,new Color32(197,215,238,255),mid-12,27,38,16,body:true).text = stats[j];
                _values[j] = CardLabel(details,"Value"+j,14.7f,Color.white,mid-29,40,58,19);
                _deltas[j] = Skin(details,"Delta"+j,Slice(320,492,19,18),mid+16,47,6,6);
            }
            _skillName = CardLabel(details,"Skill",11,Color.white,28,61,82,19,TextAnchor.MiddleLeft);
            _skillSummary = CardLabel(details,"SkillDetail",10,new Color32(177,205,235,255),111,61,73,19,TextAnchor.MiddleRight,true);
            _dnaIcon = Skin(details,"Helix",Slice(960,145,51,51),7.7f,84,17,17);
            _dnaTitle = CardLabel(details,"Dna",11,Color.white,28,83,64,19,TextAnchor.MiddleLeft);
            _dnaSummary = CardLabel(details,"Effect",10,new Color32(214,227,246,255),93,83,91,19,TextAnchor.MiddleRight,true);

            _unitMutation = UnitButton(details,"Mutation",85,106,106,36,MutateSelection);
            _mutationSkin = Skin(_unitMutation.transform,"Skin",Slice(650,145,303,87),2,3.7f,101,29);
            _unitMutation.targetGraphic = _mutationSkin;
            _mutationLabelOnCard = CardLabel(_unitMutation.transform,"Action",12.5f,Color.white,6,7,44,22);
            _mutationCoin = Skin(_unitMutation.transform,"Coin",Slice(960,201,48,48),47,10,16,16);
            _mutationLock = Skin(_unitMutation.transform,"Lock",Slice(960,254,45,45),19,10,15,15);
            _priceOnCard = CardLabel(_unitMutation.transform,"Cost",12.1f,new Color32(255,243,191,255),64,7,37,22,TextAnchor.MiddleLeft);
            _sell = UnitButton(_unitCard,"SellUnit",5,106,77,36,ConfirmSale);
            _sellSkin = Skin(_sell.transform,"Skin",Slice(650,330,216,87),3,3.7f,72,29);
            _sell.targetGraphic = _sellSkin;
            _saleCaption = CardLabel(_sell.transform,"Label",12,Ivory,0,0,49,25);
            _tip = Skin(_unitCard,"Pointer",Slice(960,303,63,24),0,0,21,8);
            _unitCard.gameObject.SetActive(false);
        }

        internal static void DismissDragCard(UnityEngine.SceneManagement.Scene scene)
        {
            foreach (var hud in Active)
                if (hud != null && hud.gameObject.scene == scene) hud.ResetUnitCard();
        }

        private void ResetUnitCard()
        {
            _sell?.CancelPress();
            _unitMutation?.CancelPress();
            _confirmSaleUntil = _spentUntil = 0;
            if (_unitCard != null) _unitCard.gameObject.SetActive(false);
        }

        private void CheckUnitSelection(DisplayState previous)
        {
            if (!_state.CanSell || previous.SessionId != _state.SessionId || previous.SalePlayer != _state.SalePlayer ||
                previous.SaleSlot != _state.SaleSlot || previous.SelectionAlienId != _state.SelectionAlienId ||
                previous.SaleGrade != _state.SaleGrade) ResetUnitCard();
            if (!_state.SameSale(previous))
            {
                _confirmSaleUntil = 0;
                _sell.CancelPress();
                _unitMutation.CancelPress();
            }
            if (!_state.MatchesMutation(previous)) _unitMutation.CancelPress();
        }

        private void CloseUnitCard()
        {
            if (!_visible || !_unitCard.gameObject.activeSelf) return;
            ResetUnitCard();
            _controller?.CloseUnitSelection(_state);
        }

        private void ConfirmSale()
        {
            if (!_visible || !_unitCard.gameObject.activeSelf || !CanOpenDrawer || !_state.CanSell) return;
            if (_confirmSaleUntil <= Time.unscaledTime)
            {
                _confirmSaleUntil = Time.unscaledTime + 4f;
                RefreshUnitCard();
                return;
            }
            _controller?.OnConfirmSale(_state);
            ResetUnitCard();
        }

        private void MutateSelection()
        {
            if (!_visible || !_unitCard.gameObject.activeSelf || !CanOpenDrawer || !_state.CanMutateUnit) return;
            _confirmSaleUntil = 0;
            _sell.CancelPress();
            _controller?.OnUnitMutation(_state);
            RefreshUnitCard();
        }

        // Only an acknowledged gold mutation shows a receipt. Injector and failed requests do not.
        internal void ShowUnitSpend(DisplayState sent)
        {
            if (!_visible || !_unitCard.gameObject.activeSelf || _state.SessionId != sent.SessionId ||
                _state.SalePlayer != sent.SalePlayer || _state.SaleSlot != sent.SaleSlot ||
                _state.SelectionAlienId != sent.SelectionAlienId) return;
            _spent.text = $"-{GoldAmount(sent.MutationPrice)} G";
            _spentUntil = Time.unscaledTime + 1.45f;
        }

        private void RefreshUnitCard()
        {
            if (!_visible || !_layoutReady || _drawerOpen || _developmentDrawer >= 0 || !CanOpenDrawer ||
                !_state.CanSell || (_controller != null && _controller.DraggingUnit))
            {
                ResetUnitCard();
                return;
            }
            _unitCard.gameObject.SetActive(true);
            PositionUnitCard();
            bool confirm = _confirmSaleUntil > Time.unscaledTime;
            _sellSkin.uvRect = Slice(650, confirm ? 421 : 330, 216, 87);
            Box(_saleCaption.rectTransform, confirm ? 3 : 17, 7, 59, 22);
            _saleCaption.text = confirm ? $"+{GoldAmount(_state.SaleGold)} G" : "판매";
            _saleCaption.color = confirm ? new Color32(50,28,6,255) : new Color32(255,243,205,255);
            _unitName.text = BattleRosterArt.Label(_state.SelectionAlienId) ?? $"왹져 {_state.SelectionAlienId}";
            _unitGrade.text = _state.SaleGrade switch { 0=>"노말",1=>"에픽",2=>"유니크",3=>"레전더리",_=>"신화" };
            _unitGrade.color = _gradeTag.color = BattleBoardInteractionPresentation.GradeColor(_state.SaleGrade);
            float badgeWidth = _state.SaleGrade == 3 ? 44 : _state.SaleGrade == 2 ? 35 : 28;
            bool spent = _spentUntil > Time.unscaledTime;
            _receipt.gameObject.SetActive(spent);
            float nameWidth = Mathf.Min(_unitName.preferredWidth / Density + 2, (spent?94:151) - badgeWidth);
            Box(_unitName.rectTransform,10,2,nameWidth,23);
            Box(_gradeTag.rectTransform,15+nameWidth,6.5f,badgeWidth,14.5f);
            Box(_unitGrade.rectTransform,0,0,badgeWidth,14.5f);
            RenderStats();
            _skillName.text = _state.Skill;
            _skillSummary.text = _state.SkillDetail;
            _dnaTitle.text = _state.SelectionDna;
            var spec = _state.SelectionLocked ? null : _state.SelectionSpec;
            _dnaTitle.color = _dnaIcon.color = _state.SelectionLocked ? new Color32(176,192,216,255)
                : spec?.MutationType switch
                {
                    "FROZEN" => new Color32(148,228,255,255),
                    "GIANT" or "BERSERK" => new Color32(255,179,149,255),
                    "GREEDY" => new Color32(255,221,122,255),
                    "SWIFT" or "TOXIC" => new Color32(116,245,202,255),
                    _ => new Color32(221,189,255,255)
                };
            _dnaSummary.text = _state.SelectionLocked
                ? (_state.SelectionDna == "DNA 없음" ? "미해금 신화" : "봉인 · 효과 미적용")
                : spec == null ? (_state.SaleGrade == 4 ? "무작위 획득" : "인젝터 사용 가능")
                : spec.MutationType switch
                {
                    "FROZEN" => $"{spec.SlowDurationSeconds:0.##}초간 {1f-spec.SlowMultiplier:0%} 감속",
                    "GIANT" or "BERSERK" => $"공격력 +{spec.AttackMultiplier-1f:0%}",
                    "OBESE" => $"사거리 +{spec.RangeMultiplier-1f:0%}",
                    "SWIFT" => $"공속 +{spec.AttackSpeedMultiplier-1f:0%}",
                    _ => _highlights
                };

            bool priced = _state.HasUnitMutation && _state.MutationPrice > 0;
            bool allowed = _state.CanMutateUnit;
            _unitMutation.interactable = allowed;
            _mutationSkin.uvRect = Slice(650,allowed?145:237,303,87);
            _mutationCoin.gameObject.SetActive(priced);
            _mutationLock.gameObject.SetActive(!priced);
            _priceOnCard.gameObject.SetActive(priced);
            _priceOnCard.text = priced ? GoldAmount(_state.MutationPrice) : "";
            _priceOnCard.color = allowed ? new Color32(255,243,191,255) : new Color32(208,218,236,255);
            _mutationLabelOnCard.color = allowed ? Color.white : new Color32(182,200,222,255);
            Box(_mutationLabelOnCard.rectTransform,priced?6:34,7,priced?44:62,22);
            _mutationLabelOnCard.text = priced ? (_state.MutationInitial?"변이":"재변이") :
                _state.SaleGrade < 4 ? "신화 전용" : _state.SelectionLocked ? "변이 잠금" : "변이 불가";
        }

        private void RenderStats()
        {
            var spec = _state.SelectionLocked ? null : _state.SelectionSpec;
            for (int i=0;i<3;i++)
            {
                float stat = _state.SelectionStats[i];
                float multiplier = spec == null ? 1f : i == 0 ? spec.AttackMultiplier :
                    i == 1 ? spec.AttackSpeedMultiplier : spec.RangeMultiplier;
                bool changed = stat > 0 && !Mathf.Approximately(multiplier,1f);
                var label = _values[i];
                label.text = stat > 0 ? stat.ToString("0.##",System.Globalization.CultureInfo.InvariantCulture) : "-";
                label.color = !changed ? Color.white : multiplier > 1f
                    ? new Color32(98,246,210,255) : new Color32(255,173,133,255);
                float mid = 35 + 63*i;
                Box(label.rectTransform,mid-29,40,changed?49:58,19);
                var arrow = _deltas[i];
                arrow.enabled = changed;
                if (!changed) continue;
                arrow.color = label.color;
                arrow.uvRect = multiplier > 1f ? Slice(320,492,19,18) : Slice(320,510,19,-18);
                Box(arrow.rectTransform,mid+Mathf.Min(20,label.preferredWidth/(2*Density)),47,6,6);
            }
        }

        private void PositionUnitCard()
        {
            Rect world = _layout.World, tile = _state.SelectionBounds;
            if (tile.width <= 0) tile = new Rect(world.center - new Vector2(1,1), Vector2.one*2);
            const float w = DetailWidth, h = DetailHeight;
            float scale = Mathf.Min(_layout.Scale, (world.width - 8) / w, (world.height - 6) / h);
            if (scale <= 0) { ResetUnitCard(); return; }
            float width = w*scale, height = h*scale;
            float x = Mathf.Clamp(tile.center.x - width*.5f, world.xMin+4*scale, world.xMax-width-4*scale);
            float top = Mathf.Max(tile.yMax, _state.SelectionClearance);
            float y = Mathf.Min(top + 10*scale, world.yMax-height);
            // On a short landscape viewport prefer a side placement over hiding the unit.
            bool side = y < tile.yMax + 4*scale && world.width > width*2+tile.width+20*scale;
            if (side)
            {
                x = tile.center.x < world.center.x ? tile.xMax + 10*scale : tile.xMin-width-10*scale;
                y = tile.center.y - height*.5f;
            }
            y = Mathf.Clamp(y,world.yMin,world.yMax-height);
            _unitRect = new Rect(x,y,width,height);
            Local(_unitCard,x,y,w*Density,h*Density);
            _unitCard.localScale = Vector3.one * (scale / Density);
            float offset = Mathf.Clamp((tile.center.x-x)/scale,12,w-12);
            float reach = Mathf.Max(0,(y-tile.yMax)/scale-10);
            _leader.gameObject.SetActive(!side && reach > 1);
            Box(_leader,offset-.5f,h-1,1,reach+1);
            _tip.enabled = !side;
            Box(_tip.rectTransform,offset-10.5f,h+reach-1.25f,21,8);
        }
    }
}
