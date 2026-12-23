using System;
using System.Collections.Generic;
using LCBChess.Core.Combat;
using LCBChess.Core.Data;

namespace LCBChess.Core.Run
{
    /// <summary>
    /// 로그라이크 한 판(런)의 규칙 전부. 골드, 상점, 벤치, 합성, 레벨, 노드 맵, 전투 정산, 보상을 처리한다.
    /// 유니티에 의존하지 않으므로 서버에서도 같은 코드를 돌릴 수 있다.
    /// 같은 콘텐츠, 같은 시드, 같은 조작 순서면 항상 같은 결과가 나온다.
    /// </summary>
    public sealed class RunSession
    {
        private readonly GameContent _content;
        private readonly HexBoard _board;
        private readonly DeterministicRng _shopRng;
        private readonly DeterministicRng _mapRng;
        private readonly Dictionary<string, int> _pool = new Dictionary<string, int>();
        private readonly List<List<MapNode>> _floorMap = new List<List<MapNode>>();
        private readonly List<RewardOption> _rewards = new List<RewardOption>();
        private UnitInstance _overflow;
        private int _nextInstanceId = 1;
        private int _combatCount;

        public GameContent Content => _content;
        public HexBoard Board => _board;
        public uint Seed { get; }
        public PlayerState Player { get; }
        public RunPhase Phase { get; private set; }
        /// <summary>현재 층. 1부터.</summary>
        public int Floor { get; private set; } = 1;
        /// <summary>현재 층의 몇 번째 전투인지. 1부터. 일반 전투 수보다 1 크면 보스다.</summary>
        public int Step { get; private set; } = 1;
        /// <summary>현재 층의 맵. 바깥 목록이 전투 순서, 안쪽 목록이 그 차례에 고를 수 있는 노드다.</summary>
        public IReadOnlyList<List<MapNode>> FloorMap => _floorMap;
        public MapNode CurrentNode { get; private set; }
        public CombatSimulation Combat { get; private set; }
        public RoundResult LastResult { get; private set; }
        public IReadOnlyList<RewardOption> RewardOptions => _rewards;

        public bool IsBossStep => Step > _content.Run.fightsPerFloor;
        public bool IsOver => Phase == RunPhase.Victory || Phase == RunPhase.Defeat;

        /// <summary>지금 고를 수 있는 노드. 노드를 고르는 단계가 아니면 비어 있다.</summary>
        public IReadOnlyList<MapNode> NodeChoices
        {
            get
            {
                if (Phase != RunPhase.MapSelect || Step < 1 || Step > _floorMap.Count) return Array.Empty<MapNode>();
                return _floorMap[Step - 1];
            }
        }

        public EncounterData CurrentEncounter => CurrentNode != null ? _content.GetEncounter(CurrentNode.EncounterId) : null;

        public RunSession(GameContent content, uint seed)
        {
            _content = content ?? throw new ArgumentNullException(nameof(content));
            Seed = seed;
            _board = content.CreateBoard();
            _shopRng = new DeterministicRng(unchecked(seed * 2654435761u + 1u));
            _mapRng = new DeterministicRng(unchecked(seed * 2246822519u + 7u));

            EconomyConfig economy = content.Economy;
            Player = new PlayerState(economy.benchSize, _board.CellCount, economy.shopSlotCount)
            {
                Health = economy.startingHealth,
                Gold = economy.startingGold,
                Level = Math.Min(Math.Max(1, economy.startingLevel), economy.maxLevel),
            };

            for (int i = 0; i < content.Units.Count; i++)
            {
                UnitData unit = content.Units[i];
                _pool[unit.id] = economy.GetPoolSize(unit.cost);
            }

            GenerateFloorMap();
            RollShop();
            Phase = RunPhase.MapSelect;
        }

        // ------------------------------------------------------------------ 맵

        public ActionResult ChooseNode(int index)
        {
            if (Phase != RunPhase.MapSelect) return ActionResult.WrongPhase;

            IReadOnlyList<MapNode> choices = NodeChoices;
            if (index < 0 || index >= choices.Count) return ActionResult.InvalidTarget;

            CurrentNode = choices[index];
            Phase = RunPhase.Prep;
            return ActionResult.Ok;
        }

        private void GenerateFloorMap()
        {
            _floorMap.Clear();
            RunConfig run = _content.Run;

            for (int step = 1; step <= run.fightsPerFloor; step++)
            {
                List<EncounterData> candidates = _content.FindEncounters(Floor, step, NodeKind.Normal);
                int wanted = run.minNodeChoices;
                if (run.maxNodeChoices > run.minNodeChoices) wanted = _mapRng.NextInt(run.minNodeChoices, run.maxNodeChoices + 1);
                wanted = Math.Min(Math.Max(1, wanted), candidates.Count);

                var nodes = new List<MapNode>(wanted);
                for (int i = 0; i < wanted; i++)
                {
                    // 남은 후보에서 하나씩 뽑아 같은 편성이 한 차례에 두 번 나오지 않게 한다.
                    int pick = _mapRng.NextInt(i, candidates.Count);
                    EncounterData chosen = candidates[pick];
                    candidates[pick] = candidates[i];
                    candidates[i] = chosen;
                    nodes.Add(new MapNode(NodeKind.Normal, chosen.id));
                }
                _floorMap.Add(nodes);
            }

            List<EncounterData> bosses = _content.FindEncounters(Floor, 0, NodeKind.Boss);
            var bossNodes = new List<MapNode>(1);
            if (bosses.Count > 0) bossNodes.Add(new MapNode(NodeKind.Boss, bosses[_mapRng.NextInt(bosses.Count)].id));
            _floorMap.Add(bossNodes);
        }

        // ---------------------------------------------------------------- 상점

        public int GetPoolRemaining(string unitId)
        {
            return unitId != null && _pool.TryGetValue(unitId, out int count) ? count : 0;
        }

        public ActionResult Reroll()
        {
            if (Phase != RunPhase.Prep) return ActionResult.WrongPhase;
            int cost = _content.Economy.rerollCost;
            if (Player.Gold < cost) return ActionResult.NotEnoughGold;

            Player.Gold -= cost;
            RollShop();
            return ActionResult.Ok;
        }

        public ActionResult BuyXp()
        {
            if (Phase != RunPhase.Prep) return ActionResult.WrongPhase;
            EconomyConfig economy = _content.Economy;
            if (Player.Level >= economy.maxLevel) return ActionResult.MaxLevel;
            if (Player.Gold < economy.buyXpCost) return ActionResult.NotEnoughGold;

            Player.Gold -= economy.buyXpCost;
            AddXp(economy.buyXpAmount);
            return ActionResult.Ok;
        }

        public ActionResult BuyFromShop(int slot)
        {
            if (Phase != RunPhase.Prep) return ActionResult.WrongPhase;
            if (slot < 0 || slot >= Player.ShopSlotCount) return ActionResult.InvalidTarget;

            string unitId = Player.GetShop(slot);
            UnitData unit = _content.GetUnit(unitId);
            if (unit == null) return ActionResult.NothingThere;
            if (Player.Gold < unit.cost) return ActionResult.NotEnoughGold;

            // 벤치가 꽉 차도, 이 한 장으로 합성이 일어나면 살 수 있다.
            int free = Player.FirstFreeBench();
            if (free < 0 && CountCopies(unitId, 1) < 2) return ActionResult.BenchFull;

            Player.Gold -= unit.cost;
            Player.SetShop(slot, null);
            GrantUnit(unitId, 1);
            return ActionResult.Ok;
        }

        /// <summary>유닛을 팔 때 돌려받는 골드. 1성은 원가, 그 위는 들어간 장수의 값에서 1을 뺀다(1코스트는 빼지 않는다).</summary>
        public int GetSellValue(UnitInstance unit)
        {
            UnitData data = unit != null ? _content.GetUnit(unit.UnitId) : null;
            if (data == null) return 0;

            int copies = CopiesInStar(unit.Star);
            int value = data.cost * copies;
            if (unit.Star > 1 && data.cost > 1) value -= 1;
            return value;
        }

        public ActionResult Sell(SlotRef slot)
        {
            if (Phase != RunPhase.Prep) return ActionResult.WrongPhase;
            if (!IsValidSlot(slot)) return ActionResult.InvalidTarget;

            UnitInstance unit = Player.Get(slot);
            if (unit == null) return ActionResult.NothingThere;

            Player.Gold += GetSellValue(unit);
            _pool[unit.UnitId] = GetPoolRemaining(unit.UnitId) + CopiesInStar(unit.Star);
            Player.Set(slot, null);
            return ActionResult.Ok;
        }

        private static int CopiesInStar(int star)
        {
            int copies = 1;
            for (int i = 1; i < star; i++) copies *= 3;
            return copies;
        }

        // 지금 상점에 깔린 유닛을 풀에 돌려놓고 새로 뽑는다.
        private void RollShop()
        {
            for (int slot = 0; slot < Player.ShopSlotCount; slot++)
            {
                string current = Player.GetShop(slot);
                if (current != null) _pool[current] = GetPoolRemaining(current) + 1;
                Player.SetShop(slot, null);
            }

            for (int slot = 0; slot < Player.ShopSlotCount; slot++)
            {
                string unitId = RollShopUnit();
                if (unitId == null) continue;
                _pool[unitId] = GetPoolRemaining(unitId) - 1;
                Player.SetShop(slot, unitId);
            }
        }

        // 코스트를 확률표로 뽑고, 그 코스트의 유닛 중 하나를 풀에 남은 장수에 비례해서 뽑는다.
        // 풀이 바닥난 코스트는 처음부터 후보에서 뺀다.
        private string RollShopUnit()
        {
            ShopOddsRow odds = _content.Economy.GetOdds(Player.Level);
            if (odds == null || odds.costWeights == null) return null;

            int totalWeight = 0;
            for (int cost = 1; cost <= EconomyConfig.MaxCost; cost++) totalWeight += GetCostWeight(odds, cost);
            if (totalWeight <= 0) return null;

            int roll = _shopRng.NextInt(totalWeight);
            int chosenCost = 0;
            for (int cost = 1; cost <= EconomyConfig.MaxCost; cost++)
            {
                roll -= GetCostWeight(odds, cost);
                if (roll < 0) { chosenCost = cost; break; }
            }

            int remaining = CountPoolForCost(chosenCost);
            if (remaining <= 0) return null;

            int pick = _shopRng.NextInt(remaining);
            for (int i = 0; i < _content.Units.Count; i++)
            {
                UnitData unit = _content.Units[i];
                if (unit.cost != chosenCost) continue;
                pick -= GetPoolRemaining(unit.id);
                if (pick < 0) return unit.id;
            }
            return null;
        }

        private int GetCostWeight(ShopOddsRow odds, int cost)
        {
            if (cost - 1 >= odds.costWeights.Length) return 0;
            int weight = odds.costWeights[cost - 1];
            return weight > 0 && CountPoolForCost(cost) > 0 ? weight : 0;
        }

        private int CountPoolForCost(int cost)
        {
            int total = 0;
            for (int i = 0; i < _content.Units.Count; i++)
            {
                if (_content.Units[i].cost == cost) total += GetPoolRemaining(_content.Units[i].id);
            }
            return total;
        }

        // ------------------------------------------------------- 벤치와 합성

        // 유닛 한 기를 준다. 벤치에 자리가 없으면 임시 칸에 뒀다가 합성으로 소모한다.
        // 호출하는 쪽에서 자리가 있거나 합성이 된다는 것을 먼저 확인해야 한다.
        private void GrantUnit(string unitId, int star)
        {
            var instance = new UnitInstance(_nextInstanceId++, unitId, star);
            int free = Player.FirstFreeBench();
            if (free >= 0) Player.Set(SlotRef.Bench(free), instance);
            else _overflow = instance;

            ResolveMerges(unitId);
            _overflow = null;
        }

        private int CountCopies(string unitId, int star)
        {
            int count = 0;
            for (int i = 0; i < Player.BoardCellCount; i++)
            {
                UnitInstance unit = Player.GetBoard(i);
                if (unit != null && unit.UnitId == unitId && unit.Star == star) count++;
            }
            for (int i = 0; i < Player.BenchSize; i++)
            {
                UnitInstance unit = Player.GetBench(i);
                if (unit != null && unit.UnitId == unitId && unit.Star == star) count++;
            }
            return count;
        }

        // 같은 유닛 같은 성급이 3기 모이면 하나로 합친다. 보드에 있는 쪽을 남기고, 없으면 벤치 앞쪽을 남긴다.
        private void ResolveMerges(string unitId)
        {
            var slots = new List<SlotRef>(3);
            for (int star = 1; star < UnitData.MaxStar; star++)
            {
                while (true)
                {
                    slots.Clear();
                    for (int i = 0; i < Player.BoardCellCount && slots.Count < 3; i++)
                    {
                        UnitInstance unit = Player.GetBoard(i);
                        if (unit != null && unit.UnitId == unitId && unit.Star == star) slots.Add(SlotRef.Board(i));
                    }
                    for (int i = 0; i < Player.BenchSize && slots.Count < 3; i++)
                    {
                        UnitInstance unit = Player.GetBench(i);
                        if (unit != null && unit.UnitId == unitId && unit.Star == star) slots.Add(SlotRef.Bench(i));
                    }

                    bool useOverflow = slots.Count == 2 && _overflow != null && _overflow.UnitId == unitId && _overflow.Star == star;
                    if (slots.Count < 3 && !useOverflow) break;

                    Player.Get(slots[0]).Star = star + 1;
                    Player.Set(slots[1], null);
                    if (useOverflow) _overflow = null;
                    else Player.Set(slots[2], null);
                }
            }
        }

        private bool IsValidSlot(SlotRef slot)
        {
            return slot.Index >= 0 && slot.Index < (slot.OnBoard ? Player.BoardCellCount : Player.BenchSize);
        }

        /// <summary>
        /// 유닛을 옮긴다. 도착 칸에 유닛이 있으면 서로 자리를 바꾼다.
        /// 보드는 플레이어 진영만, 레벨만큼만, 같은 수감자는 하나만 올릴 수 있다.
        /// </summary>
        public ActionResult Move(SlotRef from, SlotRef to)
        {
            if (Phase != RunPhase.Prep && Phase != RunPhase.MapSelect) return ActionResult.WrongPhase;
            if (!IsValidSlot(from) || !IsValidSlot(to)) return ActionResult.InvalidTarget;
            if (to.OnBoard && !_board.IsPlayerSide(_board.CellAt(to.Index))) return ActionResult.InvalidTarget;

            UnitInstance moving = Player.Get(from);
            if (moving == null) return ActionResult.NothingThere;
            if (from.Equals(to)) return ActionResult.Ok;

            UnitInstance displaced = Player.Get(to);

            if (to.OnBoard && !from.OnBoard)
            {
                if (displaced == null && Player.BoardCount >= Player.Level) return ActionResult.BoardFull;
                if (HasSinnerOnBoard(moving, displaced)) return ActionResult.DuplicateSinner;
            }
            else if (!to.OnBoard && from.OnBoard && displaced != null)
            {
                // 벤치의 유닛이 보드로 올라오는 교체다.
                if (HasSinnerOnBoard(displaced, moving)) return ActionResult.DuplicateSinner;
            }

            Player.Set(to, moving);
            Player.Set(from, displaced);
            return ActionResult.Ok;
        }

        // incoming을 보드에 올렸을 때 같은 수감자가 겹치는지. leaving은 같이 내려가는 유닛이라 세지 않는다.
        private bool HasSinnerOnBoard(UnitInstance incoming, UnitInstance leaving)
        {
            UnitData incomingData = _content.GetUnit(incoming.UnitId);
            if (incomingData == null) return false;

            for (int i = 0; i < Player.BoardCellCount; i++)
            {
                UnitInstance other = Player.GetBoard(i);
                if (other == null || other == incoming || other == leaving) continue;
                UnitData otherData = _content.GetUnit(other.UnitId);
                if (otherData != null && otherData.sinnerId == incomingData.sinnerId) return true;
            }
            return false;
        }

        /// <summary>지금 보드에 올라가 있는 유닛의 시너지 현황.</summary>
        public List<SynergyStatus> GetPlayerSynergies()
        {
            var unitIds = new List<string>();
            for (int i = 0; i < Player.BoardCellCount; i++)
            {
                UnitInstance unit = Player.GetBoard(i);
                if (unit != null) unitIds.Add(unit.UnitId);
            }
            return CombatSetup.ComputeSynergies(_content, unitIds);
        }

        // ---------------------------------------------------------------- 전투

        public ActionResult StartCombat()
        {
            if (Phase != RunPhase.Prep) return ActionResult.WrongPhase;
            EncounterData encounter = CurrentEncounter;
            if (encounter == null) return ActionResult.InvalidTarget;

            var players = new List<Combatant>();
            for (int i = 0; i < Player.BoardCellCount; i++)
            {
                UnitInstance unit = Player.GetBoard(i);
                if (unit != null) players.Add(new Combatant(unit.UnitId, unit.Star, _board.CellAt(i)));
            }

            var enemies = new List<Combatant>(encounter.units.Count);
            for (int i = 0; i < encounter.units.Count; i++)
            {
                EncounterUnit entry = encounter.units[i];
                enemies.Add(new Combatant(entry.unitId, entry.star, HexCoord.FromOffset(entry.column, entry.row)));
            }

            _combatCount++;
            uint combatSeed = unchecked(Seed * 2654435761u + (uint)_combatCount * 40503u + 99991u);
            Combat = CombatSetup.Build(_content, players, enemies, combatSeed);
            Phase = RunPhase.Combat;
            return ActionResult.Ok;
        }

        /// <summary>
        /// 끝난 전투를 정산한다. 체력을 깎고, 연승과 연패를 갱신하고, 수입과 경험치를 주고, 상점을 새로 깐다.
        /// 보스에게 지면 같은 보스와 다시 싸운다.
        /// </summary>
        public ActionResult FinishCombat()
        {
            if (Phase != RunPhase.Combat || Combat == null) return ActionResult.WrongPhase;
            if (!Combat.IsFinished) return ActionResult.CombatNotFinished;

            EconomyConfig economy = _content.Economy;
            bool wasBoss = CurrentNode != null && CurrentNode.Kind == NodeKind.Boss;
            var result = new RoundResult
            {
                Outcome = Combat.Outcome,
                WasBoss = wasBoss,
                EnemySurvivors = Combat.CountAlive(TeamId.Enemy),
            };

            if (result.Won)
            {
                Player.WinStreak++;
                Player.LossStreak = 0;
                result.WinBonus = economy.winBonus;
                result.StreakBonus = economy.GetStreakBonus(Player.WinStreak);
            }
            else
            {
                Player.LossStreak++;
                Player.WinStreak = 0;
                result.DamageTaken = economy.baseLossDamage + economy.lossDamagePerSurvivor * result.EnemySurvivors;
                Player.Health = Math.Max(0, Player.Health - result.DamageTaken);
                result.StreakBonus = economy.GetStreakBonus(Player.LossStreak);
            }

            LastResult = result;

            if (Player.Health <= 0)
            {
                Phase = RunPhase.Defeat;
                return ActionResult.Ok;
            }

            result.BaseIncome = economy.baseIncome;
            result.Interest = economy.GetInterest(Player.Gold);
            Player.Gold += result.TotalIncome;
            AddXp(economy.xpPerRound);
            RollShop();

            if (wasBoss && result.Won)
            {
                if (Floor >= _content.Run.floors)
                {
                    Phase = RunPhase.Victory;
                }
                else
                {
                    GenerateRewards();
                    Phase = RunPhase.Reward;
                }
            }
            else if (wasBoss)
            {
                // 보스에게 졌다. 준비 단계로 돌아가 같은 보스와 다시 싸운다.
                Phase = RunPhase.Prep;
            }
            else
            {
                Step++;
                CurrentNode = null;
                Phase = RunPhase.MapSelect;
            }

            return ActionResult.Ok;
        }

        private void AddXp(int amount)
        {
            EconomyConfig economy = _content.Economy;
            if (amount <= 0 || Player.Level >= economy.maxLevel) return;

            Player.Xp += amount;
            while (Player.Level < economy.maxLevel)
            {
                int needed = GetXpToNextLevel();
                if (needed <= 0 || Player.Xp < needed) break;
                Player.Xp -= needed;
                Player.Level++;
            }
            if (Player.Level >= economy.maxLevel) Player.Xp = 0;
        }

        /// <summary>다음 레벨까지 필요한 경험치. 최고 레벨이면 0.</summary>
        public int GetXpToNextLevel()
        {
            EconomyConfig economy = _content.Economy;
            if (Player.Level >= economy.maxLevel) return 0;
            int index = Player.Level - 1;
            if (index < 0 || index >= economy.xpToNextLevel.Length) return 0;
            return economy.xpToNextLevel[index];
        }

        // ---------------------------------------------------------------- 보상

        private void GenerateRewards()
        {
            _rewards.Clear();
            RunConfig run = _content.Run;
            _rewards.Add(new RewardOption(RewardKind.Gold, run.rewardGoldBase + run.rewardGoldPerFloor * Floor, null));

            string unitId = PickRewardUnit();
            if (unitId != null) _rewards.Add(new RewardOption(RewardKind.Unit, 1, unitId));

            _rewards.Add(new RewardOption(RewardKind.Xp, run.rewardXpBase + run.rewardXpPerFloor * Floor, null));
        }

        // 풀에 남아 있는 가장 비싼 코스트에서 한 종류를 고른다.
        private string PickRewardUnit()
        {
            for (int cost = EconomyConfig.MaxCost; cost >= 1; cost--)
            {
                var candidates = new List<string>();
                for (int i = 0; i < _content.Units.Count; i++)
                {
                    UnitData unit = _content.Units[i];
                    if (unit.cost == cost && GetPoolRemaining(unit.id) > 0) candidates.Add(unit.id);
                }
                if (candidates.Count > 0) return candidates[_mapRng.NextInt(candidates.Count)];
            }
            return null;
        }

        public ActionResult ChooseReward(int index)
        {
            if (Phase != RunPhase.Reward) return ActionResult.WrongPhase;
            if (index < 0 || index >= _rewards.Count) return ActionResult.InvalidTarget;

            RewardOption reward = _rewards[index];
            switch (reward.Kind)
            {
                case RewardKind.Gold:
                    Player.Gold += reward.Amount;
                    break;

                case RewardKind.Xp:
                    AddXp(reward.Amount);
                    break;

                case RewardKind.Unit:
                    if (Player.FirstFreeBench() < 0 && CountCopies(reward.UnitId, 1) < 2) return ActionResult.BenchFull;
                    _pool[reward.UnitId] = Math.Max(0, GetPoolRemaining(reward.UnitId) - 1);
                    GrantUnit(reward.UnitId, 1);
                    break;
            }

            _rewards.Clear();
            Floor++;
            Step = 1;
            CurrentNode = null;
            GenerateFloorMap();
            Phase = RunPhase.MapSelect;
            return ActionResult.Ok;
        }
    }
}
