using System.Collections.Generic;
using System.Text;
using LCBChess.Core.Combat;
using LCBChess.Core.Data;
using LCBChess.Core.Run;
using LCBChess.Game.View;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace LCBChess.Game.UI
{
    /// <summary>
    /// 화면 UI 전체. 위쪽 상태 줄, 왼쪽 시너지, 오른쪽 유닛 정보, 아래쪽 상점, 그리고
    /// 노드 선택, 보상 선택, 런 종료 창을 코드로 만든다.
    /// 상태는 갖지 않는다. 바뀔 때마다 RunSession을 다시 읽어서 그린다.
    /// </summary>
    public sealed class GameHud : MonoBehaviour
    {
        private const string FontResourcePath = "Fonts/NanumGothic-Regular";

        private static readonly Color PanelColor = new Color(0.08f, 0.09f, 0.12f, 0.92f);
        private static readonly Color SoftPanelColor = new Color(0.08f, 0.09f, 0.12f, 0.6f);
        private static readonly Color ButtonColor = new Color(0.25f, 0.3f, 0.4f, 1f);
        private static readonly Color AccentColor = new Color(0.8f, 0.45f, 0.2f, 1f);
        private static readonly Color DimColor = new Color(0f, 0f, 0f, 0.72f);

        private GameFlowController _flow;
        private BoardPresenter _presenter;

        private TextMeshProUGUI _statusText;
        private TextMeshProUGUI _speedLabel;
        private TextMeshProUGUI _synergyText;
        private TextMeshProUGUI _infoText;
        private GameObject _infoPanel;
        private RectTransform _shopPanel;
        private Button _xpButton;
        private TextMeshProUGUI _xpLabel;
        private Button _rerollButton;
        private TextMeshProUGUI _rerollLabel;
        private Button _startButton;
        private TextMeshProUGUI _startLabel;
        private readonly List<Button> _shopButtons = new List<Button>();
        private readonly List<TextMeshProUGUI> _shopLabels = new List<TextMeshProUGUI>();
        private readonly List<Image> _shopImages = new List<Image>();
        private GameObject _toast;
        private TextMeshProUGUI _toastText;
        private float _toastTimer;
        private GameObject _overlay;
        private RectTransform _overlayContent;
        private TextMeshProUGUI _overlayTitle;
        private TextMeshProUGUI _overlayFooter;

        private string _hoveredShopUnit;
        private string _shownInfoKey;
        private int _shownCombatSecond = -1;
        private readonly StringBuilder _builder = new StringBuilder();

        public void Initialize(GameFlowController flow, BoardPresenter presenter)
        {
            _flow = flow;
            _presenter = presenter;

            UiFactory.LoadFont(FontResourcePath);
            EnsureEventSystem();
            Build();

            _flow.StateChanged += Refresh;
            _flow.ActionFailed += OnActionFailed;
            _flow.RoundFinished += OnRoundFinished;
            _presenter.IsOverSellZone = IsOverShopPanel;
        }

        private void OnDestroy()
        {
            if (_flow == null) return;
            _flow.StateChanged -= Refresh;
            _flow.ActionFailed -= OnActionFailed;
            _flow.RoundFinished -= OnRoundFinished;
        }

        private static void EnsureEventSystem()
        {
            if (EventSystem.current != null || FindAnyObjectByType<EventSystem>() != null) return;

            var eventSystem = new GameObject("EventSystem");
            eventSystem.AddComponent<EventSystem>();
            eventSystem.AddComponent<InputSystemUIInputModule>();
        }

        private bool IsOverShopPanel(Vector2 screenPoint)
        {
            return _shopPanel != null && RectTransformUtility.RectangleContainsScreenPoint(_shopPanel, screenPoint, null);
        }

        // ---------------------------------------------------------------- 만들기

        private void Build()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            gameObject.AddComponent<GraphicRaycaster>();

            // 유닛 이름표와 피해 숫자가 올라가는 층. 다른 패널보다 아래에 깔린다.
            RectTransform labelLayer = UiFactory.Rect(transform, "World Labels");
            UiFactory.Stretch(labelLayer);
            _presenter.SetLabelLayer(labelLayer);

            BuildTopBar();
            BuildSidePanels();
            BuildShop();
            BuildToast();
            BuildOverlay();
        }

        private void BuildTopBar()
        {
            Image bar = UiFactory.Panel(transform, "Top Bar", PanelColor, false);
            UiFactory.Anchor(bar.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -64f), Vector2.zero);

            _statusText = UiFactory.Text(bar.transform, "Status", "", 26f, TextAlignmentOptions.Left, Color.white);
            UiFactory.Anchor(_statusText.rectTransform, Vector2.zero, Vector2.one, new Vector2(24f, 0f), new Vector2(-180f, 0f));

            Button speed = UiFactory.Button(bar.transform, "Speed", "x1", 24f, ButtonColor, () => _flow.ToggleCombatSpeed(), out _speedLabel);
            UiFactory.Place((RectTransform)speed.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-16f, 0f), new Vector2(140f, 48f));
        }

        private void BuildSidePanels()
        {
            Image synergy = UiFactory.Panel(transform, "Synergies", SoftPanelColor, false);
            UiFactory.Anchor(synergy.rectTransform, new Vector2(0f, 0.24f), new Vector2(0f, 0.92f), new Vector2(12f, 0f), new Vector2(352f, 0f));
            _synergyText = UiFactory.Text(synergy.transform, "Text", "", 21f, TextAlignmentOptions.TopLeft, Color.white);
            UiFactory.Stretch(_synergyText.rectTransform, 14f);

            Image info = UiFactory.Panel(transform, "Unit Info", SoftPanelColor, false);
            UiFactory.Anchor(info.rectTransform, new Vector2(1f, 0.24f), new Vector2(1f, 0.92f), new Vector2(-392f, 0f), new Vector2(-12f, 0f));
            _infoText = UiFactory.Text(info.transform, "Text", "", 20f, TextAlignmentOptions.TopLeft, Color.white);
            UiFactory.Stretch(_infoText.rectTransform, 14f);
            _infoPanel = info.gameObject;
            _infoPanel.SetActive(false);
        }

        private void BuildShop()
        {
            Image shop = UiFactory.Panel(transform, "Shop", PanelColor);
            _shopPanel = shop.rectTransform;
            UiFactory.Anchor(_shopPanel, Vector2.zero, new Vector2(1f, 0.2f), Vector2.zero, Vector2.zero);

            TextMeshProUGUI hint = UiFactory.Text(shop.transform, "Sell Hint", "유닛을 이 패널로 끌어다 놓으면 판매", 18f, TextAlignmentOptions.Center, new Color(1f, 1f, 1f, 0.55f));
            UiFactory.Anchor(hint.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -34f), new Vector2(0f, -4f));

            _xpButton = UiFactory.Button(shop.transform, "Buy XP", "", 22f, ButtonColor, () => _flow.BuyXp(), out _xpLabel);
            UiFactory.Place((RectTransform)_xpButton.transform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(16f, 94f), new Vector2(220f, 76f));

            _rerollButton = UiFactory.Button(shop.transform, "Reroll", "", 22f, ButtonColor, () => _flow.Reroll(), out _rerollLabel);
            UiFactory.Place((RectTransform)_rerollButton.transform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(16f, 12f), new Vector2(220f, 76f));

            int slots = _flow.Content.Economy.shopSlotCount;
            for (int i = 0; i < slots; i++)
            {
                int slot = i;
                Button card = UiFactory.Button(shop.transform, "Card " + i, "", 20f, ButtonColor, () => _flow.BuyFromShop(slot), out TextMeshProUGUI label);
                UiFactory.Place((RectTransform)card.transform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(256f + i * 262f, 12f), new Vector2(250f, 158f));

                var hover = card.gameObject.AddComponent<HoverRelay>();
                hover.Entered = () => _hoveredShopUnit = _flow.Run.Player.GetShop(slot);
                hover.Exited = () => _hoveredShopUnit = null;

                _shopButtons.Add(card);
                _shopLabels.Add(label);
                _shopImages.Add(card.GetComponent<Image>());
            }

            _startButton = UiFactory.Button(shop.transform, "Start Combat", "전투 시작", 34f, AccentColor, () => _flow.StartCombat(), out _startLabel);
            UiFactory.Place((RectTransform)_startButton.transform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-16f, 12f), new Vector2(290f, 158f));
        }

        private void BuildToast()
        {
            Image toast = UiFactory.Panel(transform, "Toast", PanelColor, false);
            UiFactory.Place(toast.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -78f), new Vector2(900f, 56f));
            _toastText = UiFactory.Text(toast.transform, "Text", "", 24f, TextAlignmentOptions.Center, Color.white);
            UiFactory.Stretch(_toastText.rectTransform, 6f);
            _toast = toast.gameObject;
            _toast.SetActive(false);
        }

        private void BuildOverlay()
        {
            Image dim = UiFactory.Panel(transform, "Overlay", DimColor);
            UiFactory.Stretch(dim.rectTransform);
            _overlay = dim.gameObject;

            _overlayTitle = UiFactory.Text(dim.transform, "Title", "", 44f, TextAlignmentOptions.Center, Color.white);
            UiFactory.Place(_overlayTitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -130f), new Vector2(1600f, 120f));

            _overlayContent = UiFactory.Rect(dim.transform, "Content");
            UiFactory.Place(_overlayContent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 20f), new Vector2(1600f, 460f));

            _overlayFooter = UiFactory.Text(dim.transform, "Footer", "", 24f, TextAlignmentOptions.Center, new Color(1f, 1f, 1f, 0.8f));
            UiFactory.Place(_overlayFooter.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 150f), new Vector2(1700f, 90f));

            _overlay.SetActive(false);
        }

        // ---------------------------------------------------------------- 그리기

        private void Refresh()
        {
            RunSession run = _flow.Run;
            RefreshStatus();
            RefreshSynergies(run);
            RefreshShop(run);
            RefreshOverlay(run);
            _speedLabel.text = "전투 x" + _flow.CombatSpeed;
            _shownInfoKey = null;
        }

        private void RefreshStatus()
        {
            RunSession run = _flow.Run;
            PlayerState player = run.Player;
            RunConfig config = _flow.Content.Run;

            _builder.Length = 0;
            _builder.Append(run.Floor).Append("층 ");
            if (run.IsBossStep) _builder.Append("보스");
            else _builder.Append(run.Step).Append('/').Append(config.fightsPerFloor);

            _builder.Append("      체력 ").Append(player.Health);
            _builder.Append("      골드 ").Append(player.Gold);
            int interest = _flow.Content.Economy.GetInterest(player.Gold);
            if (interest > 0) _builder.Append(" (이자 +").Append(interest).Append(')');

            _builder.Append("      레벨 ").Append(player.Level);
            int needed = run.GetXpToNextLevel();
            if (needed > 0) _builder.Append(" (").Append(player.Xp).Append('/').Append(needed).Append(')');
            else _builder.Append(" (최고)");

            _builder.Append("      배치 ").Append(player.BoardCount).Append('/').Append(player.Level);
            if (player.WinStreak >= 2) _builder.Append("      ").Append(player.WinStreak).Append("연승");
            else if (player.LossStreak >= 2) _builder.Append("      ").Append(player.LossStreak).Append("연패");

            if (run.Phase == RunPhase.Combat)
            {
                int remaining = Mathf.Max(0, _flow.Content.Rules.combatMaxSeconds - Mathf.FloorToInt(_flow.CombatElapsedSeconds));
                _builder.Append("      전투 중 ").Append(remaining).Append('초');
            }

            _statusText.text = _builder.ToString();
        }

        private void RefreshSynergies(RunSession run)
        {
            List<SynergyStatus> synergies = run.GetPlayerSynergies();
            _builder.Length = 0;
            _builder.Append("<b>시너지</b>\n");
            if (synergies.Count == 0) _builder.Append("<color=#9AA0A8>보드에 유닛을 올리면 여기에 표시됩니다.</color>");

            // 켜진 것을 먼저, 그다음 아직 안 켜진 것을 보여 준다.
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < synergies.Count; i++)
                {
                    SynergyStatus status = synergies[i];
                    if (status.IsActive != (pass == 0)) continue;

                    SynergyData synergy = status.Synergy;
                    if (status.IsActive)
                    {
                        string hex = ColorUtility.ToHtmlStringRGB(_flow.GetSynergyColor(synergy.id));
                        _builder.Append("\n<color=#").Append(hex).Append("><b>").Append(synergy.displayName).Append("</b> ").Append(status.Count);
                        if (status.NextRequiredCount > 0) _builder.Append('/').Append(status.NextRequiredCount);
                        _builder.Append("</color>\n<size=85%>").Append(status.ActiveTier.description).Append("</size>\n");
                    }
                    else
                    {
                        _builder.Append("\n<color=#80868F>").Append(synergy.displayName).Append(' ').Append(status.Count).Append('/').Append(status.NextRequiredCount).Append("</color>\n");
                    }
                }
            }

            _synergyText.text = _builder.ToString();
        }

        private void RefreshShop(RunSession run)
        {
            EconomyConfig economy = _flow.Content.Economy;
            PlayerState player = run.Player;
            bool prep = run.Phase == RunPhase.Prep;

            _xpLabel.text = player.Level >= economy.maxLevel ? "최고 레벨" : "경험치 +" + economy.buyXpAmount + "\n" + economy.buyXpCost + " 골드";
            _xpButton.interactable = prep && player.Level < economy.maxLevel && player.Gold >= economy.buyXpCost;
            _rerollLabel.text = "새로고침\n" + economy.rerollCost + " 골드";
            _rerollButton.interactable = prep && player.Gold >= economy.rerollCost;

            for (int i = 0; i < _shopButtons.Count; i++)
            {
                UnitData unit = _flow.Content.GetUnit(player.GetShop(i));
                if (unit == null)
                {
                    _shopLabels[i].text = "";
                    _shopImages[i].color = new Color(0.16f, 0.17f, 0.2f, 1f);
                    _shopButtons[i].interactable = false;
                    continue;
                }

                _builder.Length = 0;
                _builder.Append("<b>").Append(VisualDefaults.ShortName(unit)).Append("</b>  <color=#FFD66B>").Append(unit.cost).Append(" 골드</color>\n<size=80%>");
                for (int s = 0; s < unit.synergyIds.Count; s++)
                {
                    SynergyData synergy = _flow.Content.GetSynergy(unit.synergyIds[s]);
                    if (synergy == null) continue;
                    _builder.Append(s == 0 ? "" : " · ").Append(synergy.displayName);
                }
                _builder.Append("</size>");

                _shopLabels[i].text = _builder.ToString();
                _shopImages[i].color = VisualDefaults.CostColor(unit.cost);
                _shopButtons[i].interactable = prep && player.Gold >= unit.cost;
            }

            _startButton.interactable = prep;
            _startLabel.text = run.Phase == RunPhase.Combat ? "전투 중" : "전투 시작";
        }

        private void ClearOverlayContent()
        {
            for (int i = _overlayContent.childCount - 1; i >= 0; i--) Destroy(_overlayContent.GetChild(i).gameObject);
        }

        private Button AddOverlayButton(int index, int count, string text, Color color, UnityEngine.Events.UnityAction onClick, Vector2 size)
        {
            Button button = UiFactory.Button(_overlayContent, "Option " + index, text, 26f, color, onClick, out TextMeshProUGUI _);
            float spacing = size.x + 40f;
            float x = (index - (count - 1) * 0.5f) * spacing;
            UiFactory.Place((RectTransform)button.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(x, 0f), size);
            return button;
        }

        private void RefreshOverlay(RunSession run)
        {
            ClearOverlayContent();
            _overlayFooter.text = "";

            switch (run.Phase)
            {
                case RunPhase.MapSelect:
                    ShowMap(run);
                    break;
                case RunPhase.Reward:
                    ShowRewards(run);
                    break;
                case RunPhase.Victory:
                    ShowEnding("승리", "마지막 보스를 쓰러뜨렸습니다.");
                    break;
                case RunPhase.Defeat:
                    ShowEnding("패배", run.Floor + "층에서 체력이 바닥났습니다.");
                    break;
                default:
                    _overlay.SetActive(false);
                    break;
            }
        }

        private void ShowMap(RunSession run)
        {
            _overlay.SetActive(true);
            _overlayTitle.text = run.Floor + "층 · " + (run.IsBossStep ? "보스" : run.Step + "번째 전투") + "\n<size=60%>갈 곳을 고르세요</size>";

            IReadOnlyList<MapNode> choices = run.NodeChoices;
            for (int i = 0; i < choices.Count; i++)
            {
                int index = i;
                MapNode node = choices[i];
                EncounterData encounter = _flow.Content.GetEncounter(node.EncounterId);
                Color color = node.Kind == NodeKind.Boss ? new Color(0.55f, 0.2f, 0.25f) : ButtonColor;
                AddOverlayButton(i, choices.Count, DescribeEncounter(node, encounter), color, () => _flow.ChooseNode(index), new Vector2(440f, 400f));
            }

            // 이 층에 남은 길을 한 줄로 보여 준다.
            _builder.Length = 0;
            _builder.Append("이 층의 길:  ");
            for (int step = 0; step < run.FloorMap.Count; step++)
            {
                bool boss = step == run.FloorMap.Count - 1;
                bool current = step == run.Step - 1;
                if (step > 0) _builder.Append("  →  ");
                if (current) _builder.Append("<color=#FFD66B><b>");
                else if (step < run.Step - 1) _builder.Append("<color=#70757D>");
                _builder.Append(boss ? "보스" : "전투 " + (step + 1));
                if (current) _builder.Append("</b></color>");
                else if (step < run.Step - 1) _builder.Append("</color>");
            }
            _overlayFooter.text = _builder.ToString();
        }

        private string DescribeEncounter(MapNode node, EncounterData encounter)
        {
            _builder.Length = 0;
            _builder.Append("<b>").Append(encounter != null ? encounter.displayName : "알 수 없음").Append("</b>\n<size=80%>");
            _builder.Append(node.Kind == NodeKind.Boss ? "보스 전투" : node.Kind == NodeKind.Elite ? "정예 전투" : "일반 전투").Append("</size>\n");
            if (encounter == null) return _builder.ToString();

            _builder.Append("<size=75%>");
            for (int i = 0; i < encounter.units.Count; i++)
            {
                UnitData unit = _flow.Content.GetUnit(encounter.units[i].unitId);
                if (unit == null) continue;
                _builder.Append('\n').Append(VisualDefaults.ShortName(unit)).Append(' ').Append(VisualDefaults.Stars(encounter.units[i].star));
            }
            _builder.Append("</size>");
            return _builder.ToString();
        }

        private void ShowRewards(RunSession run)
        {
            _overlay.SetActive(true);
            _overlayTitle.text = "보스 격파\n<size=60%>보상을 하나 고르세요</size>";

            IReadOnlyList<RewardOption> rewards = run.RewardOptions;
            for (int i = 0; i < rewards.Count; i++)
            {
                int index = i;
                RewardOption reward = rewards[i];
                string text;
                switch (reward.Kind)
                {
                    case RewardKind.Gold:
                        text = "<b>골드</b>\n+" + reward.Amount;
                        break;
                    case RewardKind.Xp:
                        text = "<b>경험치</b>\n+" + reward.Amount;
                        break;
                    default:
                    {
                        UnitData unit = _flow.Content.GetUnit(reward.UnitId);
                        text = "<b>유닛</b>\n" + (unit != null ? unit.displayName : reward.UnitId);
                        break;
                    }
                }
                AddOverlayButton(i, rewards.Count, text, ButtonColor, () => _flow.ChooseReward(index), new Vector2(440f, 260f));
            }
        }

        private void ShowEnding(string title, string detail)
        {
            _overlay.SetActive(true);
            _overlayTitle.text = title + "\n<size=50%>" + detail + "</size>";
            AddOverlayButton(0, 1, "새 런 시작", AccentColor, () => _flow.StartNewRun(), new Vector2(420f, 140f));
        }

        // ---------------------------------------------------------------- 알림

        private void ShowToast(string message, float seconds)
        {
            _toastText.text = message;
            _toastTimer = seconds;
            _toast.SetActive(true);
        }

        private void OnActionFailed(ActionResult result)
        {
            string message;
            switch (result)
            {
                case ActionResult.NotEnoughGold: message = "골드가 모자랍니다."; break;
                case ActionResult.BenchFull: message = "벤치가 가득 찼습니다."; break;
                case ActionResult.BoardFull: message = "레벨만큼만 배치할 수 있습니다. 경험치를 사서 레벨을 올리세요."; break;
                case ActionResult.DuplicateSinner: message = "같은 수감자의 인격은 동시에 배치할 수 없습니다."; break;
                case ActionResult.InvalidTarget: message = "거기에는 놓을 수 없습니다."; break;
                case ActionResult.MaxLevel: message = "이미 최고 레벨입니다."; break;
                case ActionResult.WrongPhase: message = "지금은 할 수 없습니다."; break;
                default: return;
            }
            ShowToast(message, 2f);
        }

        private void OnRoundFinished(RoundResult result)
        {
            _builder.Length = 0;
            if (result.Won) _builder.Append("<color=#7FE08A>승리</color>");
            else _builder.Append("<color=#FF7B7B>").Append(result.Outcome == CombatOutcome.Draw ? "시간 초과" : "패배").Append("</color>  체력 -").Append(result.DamageTaken);

            if (result.TotalIncome > 0)
            {
                _builder.Append("    수입 +").Append(result.TotalIncome).Append(" (기본 ").Append(result.BaseIncome);
                if (result.Interest > 0) _builder.Append(", 이자 ").Append(result.Interest);
                if (result.WinBonus > 0) _builder.Append(", 승리 ").Append(result.WinBonus);
                if (result.StreakBonus > 0) _builder.Append(", 연속 ").Append(result.StreakBonus);
                _builder.Append(')');
            }
            if (result.WasBoss && !result.Won) _builder.Append("    보스와 다시 싸웁니다.");
            ShowToast(_builder.ToString(), 4f);
        }

        // ---------------------------------------------------------------- 매 프레임

        private void Update()
        {
            if (_flow == null) return;

            if (_toastTimer > 0f)
            {
                _toastTimer -= Time.deltaTime;
                if (_toastTimer <= 0f) _toast.SetActive(false);
            }

            if (_flow.Run.Phase == RunPhase.Combat)
            {
                int second = Mathf.FloorToInt(_flow.CombatElapsedSeconds);
                if (second != _shownCombatSecond)
                {
                    _shownCombatSecond = second;
                    RefreshStatus();
                }
            }

            UpdateInfoPanel();
        }

        private void UpdateInfoPanel()
        {
            string unitId = _hoveredShopUnit;
            int star = 1;
            if (unitId == null && _presenter != null)
            {
                unitId = _presenter.HoveredUnitId;
                star = Mathf.Max(1, _presenter.HoveredStar);
            }

            string key = unitId == null ? "" : unitId + "#" + star;
            if (key == _shownInfoKey) return;
            _shownInfoKey = key;

            UnitData unit = _flow.Content.GetUnit(unitId);
            _infoPanel.SetActive(unit != null);
            if (unit != null) _infoText.text = DescribeUnit(unit, star);
        }

        private string DescribeUnit(UnitData unit, int star)
        {
            int scale = unit.GetStarScalePercent(star);
            int ticksPerSecond = Mathf.Max(1, _flow.Content.Rules.ticksPerSecond);

            _builder.Length = 0;
            _builder.Append("<b>").Append(unit.displayName).Append("</b>\n").Append(VisualDefaults.Stars(star)).Append("   ").Append(unit.cost).Append(" 코스트\n\n");

            for (int i = 0; i < unit.synergyIds.Count; i++)
            {
                SynergyData synergy = _flow.Content.GetSynergy(unit.synergyIds[i]);
                if (synergy == null) continue;
                string hex = ColorUtility.ToHtmlStringRGB(_flow.GetSynergyColor(synergy.id));
                _builder.Append(i == 0 ? "" : " · ").Append("<color=#").Append(hex).Append('>').Append(synergy.displayName).Append("</color>");
            }

            _builder.Append("\n\n체력 ").Append(unit.maxHealth * scale / 100);
            _builder.Append("\n공격력 ").Append(unit.attackDamage * scale / 100).Append(" (").Append(VisualDefaults.AttackTypeName(unit.attackType)).Append(')');
            _builder.Append("\n공격 간격 ").Append((unit.attackIntervalTicks / (float)ticksPerSecond).ToString("0.0")).Append("초");
            _builder.Append("\n사거리 ").Append(unit.attackRange).Append("칸");
            _builder.Append("\n치명타 ").Append(unit.critChancePercent).Append('%');

            _builder.Append("\n\n참격 ").Append(VisualDefaults.ResistanceName(unit.slashResistance));
            _builder.Append(" · 관통 ").Append(VisualDefaults.ResistanceName(unit.pierceResistance));
            _builder.Append(" · 타격 ").Append(VisualDefaults.ResistanceName(unit.bluntResistance));

            if (unit.skill != null && unit.maxMana > 0 && unit.skill.effects.Count > 0)
            {
                _builder.Append("\n\n<b>").Append(unit.skill.displayName).Append("</b> (마나 ").Append(unit.maxMana).Append(")\n<size=90%>").Append(unit.skill.description).Append("</size>");
            }

            return _builder.ToString();
        }
    }
}
