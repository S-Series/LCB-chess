using System;
using System.Collections.Generic;
using System.Text;
using LCBChess.Core;
using LCBChess.Core.Combat;
using LCBChess.Core.Data;
using LCBChess.Core.Run;
using LCBChess.Game.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace LCBChess.Game.View
{
    /// <summary>
    /// 보드 위의 유닛을 그리고, 준비 단계의 끌어다 놓기와 전투 연출을 맡는다.
    /// 준비 단계에서는 RunSession의 벤치와 보드를 그대로 그리고,
    /// 전투 중에는 CombatSimulation의 유닛 상태와 이벤트 기록을 읽어서 재생한다. 로직은 바꾸지 않는다.
    /// </summary>
    public sealed class BoardPresenter : MonoBehaviour
    {
        private sealed class SlotEntry
        {
            public SlotRef Slot;
            public UnitView View;
        }

        private sealed class FloatingText
        {
            public TextMeshProUGUI Text;
            public Vector3 World;
            public float Age;
            public float Life;
        }

        private readonly List<SlotEntry> _playerViews = new List<SlotEntry>();
        private readonly List<UnitView> _enemyPreviews = new List<UnitView>();
        private readonly List<UnitView> _combatViews = new List<UnitView>();
        private readonly List<FloatingText> _floating = new List<FloatingText>();
        private readonly StringBuilder _labelBuilder = new StringBuilder();

        private GameFlowController _flow;
        private BoardView _board;
        private Camera _camera;
        private RectTransform _labelLayer;
        private CombatSimulation _combat;
        private int _eventIndex;
        private SlotEntry _dragging;

        /// <summary>포인터가 올라가 있는 유닛. 없으면 null. HUD가 정보 창에 쓴다.</summary>
        public string HoveredUnitId { get; private set; }
        public int HoveredStar { get; private set; }
        public bool IsDragging => _dragging != null;

        /// <summary>화면 좌표가 판매 영역(상점 패널) 위인지. HUD가 넣어 준다.</summary>
        public Func<Vector2, bool> IsOverSellZone { get; set; }

        public void Initialize(GameFlowController flow, BoardView board)
        {
            _flow = flow;
            _board = board;
            _camera = Camera.main;
            _flow.StateChanged += OnStateChanged;
        }

        /// <summary>이름표와 피해 숫자를 올릴 캔버스 레이어. HUD가 만들어서 넘겨준다.</summary>
        public void SetLabelLayer(RectTransform layer)
        {
            _labelLayer = layer;
        }

        private void OnDestroy()
        {
            if (_flow != null) _flow.StateChanged -= OnStateChanged;
        }

        private void OnStateChanged()
        {
            RunSession run = _flow.Run;
            if (run.Phase == RunPhase.Combat && run.Combat != null)
            {
                if (_combat != run.Combat) BuildCombatViews(run.Combat);
                return;
            }

            _combat = null;
            RebuildPrepViews();
        }

        // ---------------------------------------------------------------- 뷰 만들기

        private UnitView CreateView(string unitId, int star, bool isEnemy, Vector3 position, int rowForSorting)
        {
            UnitData data = _flow.Content.GetUnit(unitId);
            UnitDefinition definition = _flow.Database != null ? _flow.Database.FindUnit(unitId) : null;

            var viewObject = new GameObject((isEnemy ? "Enemy " : "Unit ") + unitId);
            viewObject.transform.SetParent(transform, false);
            viewObject.transform.position = position;

            TextMeshProUGUI label = null;
            if (_labelLayer != null)
            {
                label = UiFactory.Text(_labelLayer, "Label " + unitId, "", 20f, TextAlignmentOptions.Top, Color.white);
                label.rectTransform.sizeDelta = new Vector2(220f, 60f);
                label.rectTransform.pivot = new Vector2(0.5f, 1f);
            }

            var view = viewObject.AddComponent<UnitView>();
            view.Build(unitId, star, VisualDefaults.ShortName(data), _flow.GetUnitColor(unitId),
                isEnemy ? VisualDefaults.EnemyRing : VisualDefaults.PlayerRing,
                definition != null ? definition.viewPrefab : null, label, _camera);
            // 아래쪽(화면 앞쪽) 줄의 유닛이 위에 그려지게 한다.
            view.SetSortingBase(100 - rowForSorting * 2);
            return view;
        }

        private void ClearViews()
        {
            for (int i = 0; i < _playerViews.Count; i++) DestroyView(_playerViews[i].View);
            for (int i = 0; i < _enemyPreviews.Count; i++) DestroyView(_enemyPreviews[i]);
            for (int i = 0; i < _combatViews.Count; i++) DestroyView(_combatViews[i]);
            _playerViews.Clear();
            _enemyPreviews.Clear();
            _combatViews.Clear();
            _dragging = null;
        }

        private static void DestroyView(UnitView view)
        {
            if (view != null) Destroy(view.gameObject);
        }

        private void RebuildPrepViews()
        {
            ClearViews();
            RunSession run = _flow.Run;
            PlayerState player = run.Player;

            for (int cell = 0; cell < player.BoardCellCount; cell++)
            {
                UnitInstance unit = player.GetBoard(cell);
                if (unit == null) continue;
                HexCoord hex = run.Board.CellAt(cell);
                UnitView view = CreateView(unit.UnitId, unit.Star, false, _board.HexToWorld(hex), hex.OffsetRow);
                view.SetBarsVisible(false);
                _playerViews.Add(new SlotEntry { Slot = SlotRef.Board(cell), View = view });
            }

            for (int i = 0; i < player.BenchSize; i++)
            {
                UnitInstance unit = player.GetBench(i);
                if (unit == null) continue;
                UnitView view = CreateView(unit.UnitId, unit.Star, false, _board.BenchToWorld(i), -1);
                view.SetBarsVisible(false);
                _playerViews.Add(new SlotEntry { Slot = SlotRef.Bench(i), View = view });
            }

            // 준비 단계에서는 이번에 싸울 적을 미리 보여 준다.
            EncounterData encounter = run.Phase == RunPhase.Prep ? run.CurrentEncounter : null;
            if (encounter == null) return;

            for (int i = 0; i < encounter.units.Count; i++)
            {
                EncounterUnit enemy = encounter.units[i];
                HexCoord hex = HexCoord.FromOffset(enemy.column, enemy.row);
                if (!run.Board.Contains(hex) || _flow.Content.GetUnit(enemy.unitId) == null) continue;
                UnitView view = CreateView(enemy.unitId, enemy.star, true, _board.HexToWorld(hex), hex.OffsetRow);
                view.SetBarsVisible(false);
                _enemyPreviews.Add(view);
            }
        }

        private void BuildCombatViews(CombatSimulation combat)
        {
            ClearViews();
            _combat = combat;
            _eventIndex = 0;

            for (int i = 0; i < combat.Units.Count; i++)
            {
                CombatUnit unit = combat.Units[i];
                UnitView view = CreateView(unit.DefinitionId, unit.Star, unit.Team == TeamId.Enemy, _board.HexToWorld(unit.Position), unit.Position.OffsetRow);
                view.SmoothMove = true;
                _combatViews.Add(view);
            }
        }

        // ---------------------------------------------------------------- 매 프레임

        private void Update()
        {
            if (_flow == null || _board == null) return;
            if (_camera == null) _camera = Camera.main;
            if (_camera == null) return;

            UpdateFloatingTexts();

            Pointer pointer = Pointer.current;
            Vector2 screen = pointer != null ? pointer.position.ReadValue() : Vector2.zero;
            Vector3 world = _camera.ScreenToWorldPoint(new Vector3(screen.x, screen.y, -_camera.transform.position.z));
            world.z = 0f;

            if (_combat != null)
            {
                UpdateCombat();
                if (pointer != null) UpdateCombatHover(world);
                return;
            }

            if (pointer == null) return;
            UpdatePrepHover(world);
            UpdateDrag(pointer, screen, world);
        }

        private static bool IsPointerOverUi()
        {
            return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        }

        private SlotEntry FindPlayerView(SlotRef slot)
        {
            for (int i = 0; i < _playerViews.Count; i++)
            {
                if (_playerViews[i].Slot.Equals(slot)) return _playerViews[i];
            }
            return null;
        }

        private static UnitView FindNearest(List<UnitView> views, Vector3 world, float maxDistance)
        {
            UnitView best = null;
            float bestDistance = maxDistance * maxDistance;
            for (int i = 0; i < views.Count; i++)
            {
                UnitView view = views[i];
                if (view == null || !view.gameObject.activeSelf) continue;
                float distance = (view.transform.position - world).sqrMagnitude;
                if (distance < bestDistance)
                {
                    best = view;
                    bestDistance = distance;
                }
            }
            return best;
        }

        private void SetHover(UnitView view)
        {
            HoveredUnitId = view != null ? view.UnitId : null;
            HoveredStar = view != null ? view.Star : 0;
        }

        private void UpdatePrepHover(Vector3 world)
        {
            if (_dragging != null)
            {
                SetHover(_dragging.View);
                return;
            }
            if (IsPointerOverUi())
            {
                SetHover(null);
                return;
            }

            UnitView hovered = null;
            if (_board.TryGetSlotAt(world, out SlotRef slot))
            {
                SlotEntry entry = FindPlayerView(slot);
                if (entry != null) hovered = entry.View;
            }
            if (hovered == null) hovered = FindNearest(_enemyPreviews, world, 0.8f);
            SetHover(hovered);
        }

        private void UpdateCombatHover(Vector3 world)
        {
            SetHover(IsPointerOverUi() ? null : FindNearest(_combatViews, world, 0.8f));
        }

        // ---------------------------------------------------------------- 끌어다 놓기

        private void UpdateDrag(Pointer pointer, Vector2 screen, Vector3 world)
        {
            RunPhase phase = _flow.Run.Phase;
            bool canArrange = phase == RunPhase.Prep;

            if (_dragging == null)
            {
                if (!canArrange || !pointer.press.wasPressedThisFrame || IsPointerOverUi()) return;
                if (!_board.TryGetSlotAt(world, out SlotRef slot)) return;

                SlotEntry entry = FindPlayerView(slot);
                if (entry == null) return;

                _dragging = entry;
                entry.View.SetSortingBase(500);
                return;
            }

            if (!canArrange)
            {
                CancelDrag();
                return;
            }

            _dragging.View.transform.position = world;
            if (pointer.press.isPressed) return;

            // 놓았다. 판매 영역이면 팔고, 칸 위면 옮기고, 아니면 제자리로 돌려보낸다.
            SlotRef from = _dragging.Slot;
            _dragging = null;

            bool handled;
            if (IsOverSellZone != null && IsOverSellZone(screen)) handled = _flow.Sell(from);
            else if (_board.TryGetSlotAt(world, out SlotRef to)) handled = _flow.Move(from, to);
            else handled = false;

            // 성공하면 StateChanged로 이미 다시 그려졌다. 실패했으면 여기서 원래대로 그린다.
            if (!handled) RebuildPrepViews();
        }

        private void CancelDrag()
        {
            _dragging = null;
            RebuildPrepViews();
        }

        // ---------------------------------------------------------------- 전투 연출

        private void UpdateCombat()
        {
            IReadOnlyList<CombatEvent> events = _combat.Events;
            for (; _eventIndex < events.Count; _eventIndex++) PlayEvent(events[_eventIndex]);

            for (int i = 0; i < _combat.Units.Count && i < _combatViews.Count; i++)
            {
                CombatUnit unit = _combat.Units[i];
                UnitView view = _combatViews[i];
                if (view == null) continue;

                if (!unit.IsAlive)
                {
                    view.SetVisible(false);
                    continue;
                }

                view.MoveSpeed = 6f * _flow.CombatSpeed;
                view.TargetPosition = _board.HexToWorld(unit.Position);
                view.SetHealth(unit.Health / (float)unit.MaxHealth);
                view.SetMana(unit.MaxMana > 0 ? unit.Mana / (float)unit.MaxMana : 0f);
                view.SetLabel(BuildCombatLabel(view, unit));
            }
        }

        private string BuildCombatLabel(UnitView view, CombatUnit unit)
        {
            _labelBuilder.Length = 0;
            _labelBuilder.Append(view.BaseLabel);

            bool any = false;
            for (int i = 0; i < StatusIds.Count; i++)
            {
                int stacks = unit.GetStatus((StatusId)i);
                if (stacks <= 0) continue;
                _labelBuilder.Append(any ? " " : "\n<size=80%>");
                _labelBuilder.Append(VisualDefaults.StatusShort((StatusId)i)).Append(stacks);
                any = true;
            }
            if (unit.StunTicks > 0)
            {
                _labelBuilder.Append(any ? " " : "\n<size=80%>").Append("멈춤");
                any = true;
            }
            if (any) _labelBuilder.Append("</size>");
            return _labelBuilder.ToString();
        }

        private UnitView GetCombatView(int unitId)
        {
            return unitId >= 0 && unitId < _combatViews.Count ? _combatViews[unitId] : null;
        }

        private void PlayEvent(CombatEvent e)
        {
            UnitView source = GetCombatView(e.SourceId);
            UnitView target = GetCombatView(e.TargetId);
            Vector3 targetWorld = _board.HexToWorld(e.To);

            switch (e.Type)
            {
                case CombatEventType.Attack:
                    if (source != null) source.Punch(targetWorld - _board.HexToWorld(e.From));
                    if (target != null) target.Flash();
                    SpawnFloatingText(e.IsCritical ? e.Value + "!" : e.Value.ToString(), targetWorld, e.IsCritical ? new Color(1f, 0.9f, 0.3f) : Color.white, e.IsCritical ? 30f : 24f);
                    break;

                case CombatEventType.EffectDamage:
                    if (target != null) target.Flash();
                    SpawnFloatingText(e.Value.ToString(), targetWorld, new Color(1f, 0.65f, 0.3f), 28f);
                    break;

                case CombatEventType.StatusDamage:
                    SpawnFloatingText(e.Value.ToString(), targetWorld, VisualDefaults.SynergyColor(StatusColorKey((StatusId)e.Detail)), 20f);
                    break;

                case CombatEventType.Heal:
                    SpawnFloatingText("+" + e.Value, targetWorld, new Color(0.45f, 0.95f, 0.5f), 24f);
                    break;

                case CombatEventType.Cast:
                {
                    CombatUnit caster = _combat.Units[e.SourceId];
                    string skillName = caster.Skill != null && !string.IsNullOrEmpty(caster.Skill.displayName) ? caster.Skill.displayName : "스킬";
                    SpawnFloatingText(skillName, _board.HexToWorld(e.From) + new Vector3(0f, 0.5f, 0f), new Color(0.75f, 0.9f, 1f), 26f, 1.1f);
                    break;
                }

                case CombatEventType.Stun:
                    SpawnFloatingText("진동 폭발", targetWorld + new Vector3(0f, 0.3f, 0f), VisualDefaults.SynergyColor(DefaultContent.Tremor), 22f);
                    break;
            }
        }

        private static string StatusColorKey(StatusId status)
        {
            switch (status)
            {
                case StatusId.Burn: return DefaultContent.Burn;
                case StatusId.Bleed: return DefaultContent.Bleed;
                case StatusId.Tremor: return DefaultContent.Tremor;
                case StatusId.Poise: return DefaultContent.Poise;
                default: return "";
            }
        }

        private void SpawnFloatingText(string text, Vector3 world, Color color, float size, float life = 0.7f)
        {
            if (_labelLayer == null) return;

            TextMeshProUGUI label = UiFactory.Text(_labelLayer, "Floating", text, size, TextAlignmentOptions.Center, color);
            label.rectTransform.sizeDelta = new Vector2(260f, 44f);
            // 같은 칸에 숫자가 겹치지 않게 살짝 흩는다. 연출용이라 UnityEngine.Random을 써도 된다.
            world += new Vector3(UnityEngine.Random.Range(-0.25f, 0.25f), 0.35f, 0f);
            _floating.Add(new FloatingText { Text = label, World = world, Life = life });
        }

        private void UpdateFloatingTexts()
        {
            for (int i = _floating.Count - 1; i >= 0; i--)
            {
                FloatingText item = _floating[i];
                item.Age += Time.deltaTime;
                if (item.Age >= item.Life || item.Text == null)
                {
                    if (item.Text != null) Destroy(item.Text.gameObject);
                    _floating.RemoveAt(i);
                    continue;
                }

                float t = item.Age / item.Life;
                Vector3 screen = _camera.WorldToScreenPoint(item.World + new Vector3(0f, t * 0.8f, 0f));
                screen.z = 0f;
                item.Text.rectTransform.position = screen;
                Color color = item.Text.color;
                color.a = 1f - t * t;
                item.Text.color = color;
            }
        }
    }
}
