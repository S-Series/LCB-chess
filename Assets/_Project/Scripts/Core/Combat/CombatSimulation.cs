using System;
using System.Collections.Generic;
using LCBChess.Core.Data;

namespace LCBChess.Core.Combat
{
    /// <summary>
    /// 고정 틱으로 도는 결정론적 전투 시뮬레이션. 유니티에 의존하지 않는다.
    /// 같은 보드, 같은 유닛, 같은 시드를 넣으면 항상 같은 결과가 나온다.
    ///
    /// 기본 공격과 이동, 마나와 스킬, 공격 유형별 내성, 상태 이상, 조건부 효과(시너지)를 처리한다.
    /// 결정론을 지키려면 이 안에서 float, 현재 시각, Dictionary 순회 순서에 기대지 말 것.
    /// </summary>
    public sealed class CombatSimulation
    {
        private const int NoUnit = -1;

        private readonly HexBoard _board;
        private readonly DeterministicRng _rng;
        private readonly List<CombatUnit> _units = new List<CombatUnit>();
        private readonly List<CombatEvent> _events = new List<CombatEvent>();
        private readonly int[] _occupant;
        private readonly int _maxTicks;

        // 길 찾기에 재사용하는 버퍼
        private readonly int[] _visitStamp;
        private readonly int[] _firstStep;
        private readonly Queue<int> _frontier = new Queue<int>();
        private int _stamp;

        public HexBoard Board => _board;
        public IReadOnlyList<CombatUnit> Units => _units;
        public IReadOnlyList<CombatEvent> Events => _events;
        public int Tick { get; private set; }
        public CombatOutcome Outcome { get; private set; } = CombatOutcome.InProgress;
        public bool IsFinished => Outcome != CombatOutcome.InProgress;

        private readonly CombatRules _rules;
        private readonly List<List<CombatUnit>> _targetBuffers = new List<List<CombatUnit>>();
        private int _effectDepth;

        public CombatRules Rules => _rules;

        public CombatSimulation(HexBoard board, IReadOnlyList<CombatUnitSpec> specs, uint seed, int maxTicks, CombatRules rules = null)
        {
            if (board == null) throw new ArgumentNullException(nameof(board));
            if (specs == null) throw new ArgumentNullException(nameof(specs));
            if (maxTicks <= 0) throw new ArgumentOutOfRangeException(nameof(maxTicks));

            _board = board;
            _rules = rules ?? new CombatRules();
            _rng = new DeterministicRng(seed);
            _maxTicks = maxTicks;
            _occupant = new int[board.CellCount];
            _visitStamp = new int[board.CellCount];
            _firstStep = new int[board.CellCount];
            for (int i = 0; i < _occupant.Length; i++) _occupant[i] = NoUnit;

            for (int i = 0; i < specs.Count; i++)
            {
                CombatUnitSpec spec = specs[i];
                if (!board.Contains(spec.Position))
                    throw new ArgumentException("유닛 " + i + "의 위치 " + spec.Position + "가 보드 밖입니다.", nameof(specs));

                int cell = board.IndexOf(spec.Position);
                if (_occupant[cell] != NoUnit)
                    throw new ArgumentException("유닛 " + i + "의 위치 " + spec.Position + "에 이미 다른 유닛이 있습니다.", nameof(specs));

                _units.Add(new CombatUnit(i, spec));
                _occupant[cell] = i;
            }

            // 전투 시작 효과. Id 순서로 발동한다.
            for (int i = 0; i < _units.Count; i++)
            {
                RunTriggers(_units[i], EffectTrigger.CombatStart, null);
            }

            EvaluateOutcome();
        }

        /// <summary>한 틱 진행한다. 전투가 끝났으면 아무 일도 하지 않는다.</summary>
        public void Step()
        {
            if (IsFinished) return;

            Tick++;
            bool burnTick = _rules.burnIntervalTicks > 0 && Tick % _rules.burnIntervalTicks == 0;

            // 유닛은 항상 Id 순서로 행동한다. 순서가 결과에 영향을 주므로 고정이다.
            for (int i = 0; i < _units.Count; i++)
            {
                CombatUnit unit = _units[i];
                if (!unit.IsAlive) continue;

                if (unit.AttackCooldown > 0) unit.AttackCooldown--;
                if (unit.MoveCooldown > 0) unit.MoveCooldown--;

                if (burnTick)
                {
                    TickBurn(unit);
                    if (!unit.IsAlive) continue;
                }

                if (unit.StunTicks > 0)
                {
                    unit.StunTicks--;
                    continue;
                }

                CombatUnit target = FindTarget(unit);
                if (target == null) continue;

                bool inRange = HexCoord.Distance(unit.Position, target.Position) <= unit.AttackRange;

                if (IsReadyToCast(unit) && (inRange || !SkillNeedsTarget(unit.Skill)))
                {
                    Cast(unit, target);
                }
                else if (inRange)
                {
                    if (unit.AttackCooldown == 0) Attack(unit, target);
                }
                else if (unit.MoveCooldown == 0)
                {
                    MoveToward(unit, target);
                }
            }

            EvaluateOutcome();
        }

        /// <summary>전투가 끝날 때까지 돌린다. 서버 검증이나 테스트처럼 화면이 필요 없을 때 쓴다.</summary>
        public CombatOutcome RunToEnd()
        {
            while (!IsFinished) Step();
            return Outcome;
        }

        public int CountAlive(TeamId team)
        {
            int count = 0;
            for (int i = 0; i < _units.Count; i++)
            {
                if (_units[i].IsAlive && _units[i].Team == team) count++;
            }
            return count;
        }

        /// <summary>현재 상태의 체크섬. 두 번 돌린 결과가 같은지, 클라이언트끼리 어긋나지 않았는지 확인할 때 쓴다.</summary>
        public ulong ComputeChecksum()
        {
            ulong hash = 14695981039346656037UL;
            Mix(ref hash, Tick);
            Mix(ref hash, (int)Outcome);
            for (int i = 0; i < _units.Count; i++)
            {
                CombatUnit unit = _units[i];
                Mix(ref hash, unit.Health);
                Mix(ref hash, unit.Position.Q);
                Mix(ref hash, unit.Position.R);
                Mix(ref hash, unit.AttackCooldown);
                Mix(ref hash, unit.MoveCooldown);
                Mix(ref hash, unit.Mana);
                Mix(ref hash, unit.StunTicks);
                Mix(ref hash, unit.MaxHealth);
                Mix(ref hash, unit.AttackDamage);
                for (int status = 0; status < StatusIds.Count; status++) Mix(ref hash, unit.GetStatus((StatusId)status));
            }
            Mix(ref hash, (int)_rng.State);
            Mix(ref hash, (int)(_rng.State >> 32));
            return hash;
        }

        private static void Mix(ref ulong hash, int value)
        {
            unchecked
            {
                uint v = (uint)value;
                for (int shift = 0; shift < 32; shift += 8)
                {
                    hash ^= (v >> shift) & 0xFF;
                    hash *= 1099511628211UL;
                }
            }
        }

        // 가장 가까운 적. 거리가 같으면 Id가 작은 쪽.
        private CombatUnit FindTarget(CombatUnit unit)
        {
            CombatUnit best = null;
            int bestDistance = int.MaxValue;
            for (int i = 0; i < _units.Count; i++)
            {
                CombatUnit other = _units[i];
                if (!other.IsAlive || other.Team == unit.Team) continue;

                int distance = HexCoord.Distance(unit.Position, other.Position);
                if (distance < bestDistance)
                {
                    best = other;
                    bestDistance = distance;
                }
            }
            return best;
        }

        private void Attack(CombatUnit attacker, CombatUnit target)
        {
            int poise = attacker.GetStatus(StatusId.Poise);
            bool critical = _rng.RollPercent(attacker.CritChancePercent + poise * _rules.poiseCritPerStack);
            if (critical && poise > 0) attacker.SetStatus(StatusId.Poise, poise - 1);

            int damage = critical ? attacker.AttackDamage * _rules.critDamagePercent / 100 : attacker.AttackDamage;
            attacker.AttackCooldown = attacker.AttackIntervalTicks;

            DealDamage(attacker, target, damage, (int)attacker.AttackType, critical, CombatEventType.Attack, (int)attacker.AttackType);

            GainMana(attacker, _rules.manaPerAttack);
            if (target.IsAlive) GainMana(target, _rules.manaPerHitTaken);

            RunTriggers(attacker, EffectTrigger.OnAttack, target);
            if (target.IsAlive && attacker.IsAlive) RunTriggers(target, EffectTrigger.OnHit, attacker);

            // 출혈: 공격한 쪽이 피해를 받는다.
            int bleed = attacker.GetStatus(StatusId.Bleed);
            if (bleed > 0 && attacker.IsAlive)
            {
                attacker.SetStatus(StatusId.Bleed, bleed - 1);
                DealDamage(null, attacker, bleed * _rules.bleedDamagePerStack, NoAttackType, false, CombatEventType.StatusDamage, (int)StatusId.Bleed);
            }
        }

        private void TickBurn(CombatUnit unit)
        {
            int burn = unit.GetStatus(StatusId.Burn);
            if (burn <= 0) return;

            unit.SetStatus(StatusId.Burn, burn - 1);
            DealDamage(null, unit, burn * _rules.burnDamagePerStack, NoAttackType, false, CombatEventType.StatusDamage, (int)StatusId.Burn);
        }

        private static bool IsReadyToCast(CombatUnit unit)
        {
            return unit.MaxMana > 0 && unit.Mana >= unit.MaxMana && unit.Skill != null && unit.Skill.effects != null && unit.Skill.effects.Count > 0;
        }

        // 적 하나를 겨냥하는 효과가 있으면 대상이 사거리 안에 있어야 시전한다.
        private static bool SkillNeedsTarget(SkillData skill)
        {
            for (int i = 0; i < skill.effects.Count; i++)
            {
                EffectTarget target = skill.effects[i].target;
                if (target == EffectTarget.CurrentTarget || target == EffectTarget.EnemiesAroundTarget) return true;
            }
            return false;
        }

        private void Cast(CombatUnit caster, CombatUnit target)
        {
            caster.Mana = 0;
            _events.Add(new CombatEvent(Tick, CombatEventType.Cast, caster.Id, target.Id, 0, false, caster.Position, target.Position));

            List<EffectData> effects = caster.Skill.effects;
            for (int i = 0; i < effects.Count; i++)
            {
                if (!caster.IsAlive) break;
                ApplyEffect(caster, effects[i], target);
            }
        }

        private void GainMana(CombatUnit unit, int amount)
        {
            if (unit.MaxMana <= 0 || amount <= 0) return;
            unit.Mana = Math.Min(unit.MaxMana, unit.Mana + amount);
        }

        private void RunTriggers(CombatUnit owner, EffectTrigger trigger, CombatUnit other)
        {
            IReadOnlyList<EffectData> passives = owner.Passives;
            for (int i = 0; i < passives.Count; i++)
            {
                if (!owner.IsAlive) return;
                EffectData effect = passives[i];
                if (effect != null && effect.trigger == trigger) ApplyEffect(owner, effect, other);
            }
        }

        private const int NoAttackType = -1;

        /// <summary>
        /// 피해를 준다. attackType이 NoAttackType이면 내성을 보지 않는다(상태 이상 피해).
        /// source는 없을 수 있다. 대상이 죽으면 칸을 비우고 처치 효과를 발동한다.
        /// </summary>
        private int DealDamage(CombatUnit source, CombatUnit target, int rawAmount, int attackType, bool critical, CombatEventType eventType, int detail)
        {
            if (!target.IsAlive || rawAmount <= 0) return 0;

            int amount = rawAmount;
            if (attackType != NoAttackType)
            {
                Resistance resistance = target.GetResistance((AttackType)attackType);
                if (resistance == Resistance.Fatal) amount = amount * _rules.fatalDamagePercent / 100;
                else if (resistance == Resistance.Ineffective) amount = amount * _rules.ineffectiveDamagePercent / 100;
            }
            amount = amount * target.DamageTakenPercent / 100;
            if (amount < 1) amount = 1;

            target.Health = Math.Max(0, target.Health - amount);
            int sourceId = source != null ? source.Id : CombatEvent.NoUnit;
            HexCoord from = source != null ? source.Position : target.Position;
            _events.Add(new CombatEvent(Tick, eventType, sourceId, target.Id, amount, critical, from, target.Position, detail));

            if (!target.IsAlive)
            {
                _occupant[_board.IndexOf(target.Position)] = NoUnit;
                _events.Add(new CombatEvent(Tick, CombatEventType.Death, target.Id, sourceId, 0, false, target.Position, target.Position));
                if (source != null && source != target && source.IsAlive) RunTriggers(source, EffectTrigger.OnKill, target);
            }

            return amount;
        }

        private void ApplyEffect(CombatUnit source, EffectData effect, CombatUnit other)
        {
            if (effect == null) return;
            if (!_rng.RollPercent(effect.chancePercent)) return;

            // 효과가 효과를 부르는 경우(처치 효과 등)에 대비해 깊이마다 다른 버퍼를 쓴다.
            if (_effectDepth >= _targetBuffers.Count) _targetBuffers.Add(new List<CombatUnit>());
            List<CombatUnit> targets = _targetBuffers[_effectDepth];
            targets.Clear();
            CollectTargets(source, effect.target, other, targets);

            _effectDepth++;
            for (int i = 0; i < targets.Count; i++)
            {
                CombatUnit target = targets[i];
                if (!target.IsAlive) continue;
                ApplyAction(source, effect, target);
            }
            _effectDepth--;
        }

        private void CollectTargets(CombatUnit source, EffectTarget kind, CombatUnit other, List<CombatUnit> result)
        {
            switch (kind)
            {
                case EffectTarget.Self:
                    result.Add(source);
                    break;

                case EffectTarget.CurrentTarget:
                    if (other != null) result.Add(other);
                    break;

                case EffectTarget.AllAllies:
                    for (int i = 0; i < _units.Count; i++)
                    {
                        if (_units[i].IsAlive && _units[i].Team == source.Team) result.Add(_units[i]);
                    }
                    break;

                case EffectTarget.AllEnemies:
                    for (int i = 0; i < _units.Count; i++)
                    {
                        if (_units[i].IsAlive && _units[i].Team != source.Team) result.Add(_units[i]);
                    }
                    break;

                case EffectTarget.EnemiesAroundTarget:
                    if (other == null) break;
                    for (int i = 0; i < _units.Count; i++)
                    {
                        CombatUnit unit = _units[i];
                        if (!unit.IsAlive || unit.Team == source.Team) continue;
                        if (HexCoord.Distance(unit.Position, other.Position) <= 1) result.Add(unit);
                    }
                    break;

                case EffectTarget.LowestHealthAlly:
                    CombatUnit lowest = null;
                    for (int i = 0; i < _units.Count; i++)
                    {
                        CombatUnit unit = _units[i];
                        if (!unit.IsAlive || unit.Team != source.Team) continue;
                        // 체력 비율 비교를 나눗셈 없이 한다. 같으면 Id가 작은 쪽.
                        if (lowest == null || (long)unit.Health * lowest.MaxHealth < (long)lowest.Health * unit.MaxHealth) lowest = unit;
                    }
                    if (lowest != null) result.Add(lowest);
                    break;
            }
        }

        private void ApplyAction(CombatUnit source, EffectData effect, CombatUnit target)
        {
            switch (effect.action)
            {
                case EffectAction.ModifyStat:
                    ModifyStat(target, effect);
                    break;

                case EffectAction.ApplyStatus:
                {
                    if (effect.amount <= 0) break;
                    int stacks = Math.Min(_rules.maxStatusStacks, target.GetStatus(effect.status) + effect.amount);
                    target.SetStatus(effect.status, stacks);
                    _events.Add(new CombatEvent(Tick, CombatEventType.StatusApplied, source.Id, target.Id, effect.amount, false, source.Position, target.Position, (int)effect.status));
                    break;
                }

                case EffectAction.Damage:
                {
                    int raw = effect.amount + source.AttackDamage * effect.percent / 100;
                    DealDamage(source, target, raw, (int)effect.attackType, false, CombatEventType.EffectDamage, (int)effect.attackType);
                    break;
                }

                case EffectAction.Heal:
                {
                    int heal = effect.amount + target.MaxHealth * effect.percent / 100;
                    int before = target.Health;
                    target.Health = Math.Min(target.MaxHealth, target.Health + Math.Max(0, heal));
                    if (target.Health > before)
                        _events.Add(new CombatEvent(Tick, CombatEventType.Heal, source.Id, target.Id, target.Health - before, false, source.Position, target.Position));
                    break;
                }

                case EffectAction.TremorBurst:
                {
                    int tremor = target.GetStatus(StatusId.Tremor);
                    if (tremor <= 0) break;
                    int stun = Math.Min(_rules.tremorMaxStunTicks, tremor * Math.Max(0, effect.amount));
                    target.SetStatus(StatusId.Tremor, 0);
                    if (stun > target.StunTicks) target.StunTicks = stun;
                    _events.Add(new CombatEvent(Tick, CombatEventType.Stun, source.Id, target.Id, stun, false, source.Position, target.Position, (int)StatusId.Tremor));
                    break;
                }

                case EffectAction.GainMana:
                    GainMana(target, effect.amount);
                    break;
            }
        }

        private static void ModifyStat(CombatUnit target, EffectData effect)
        {
            switch (effect.stat)
            {
                case StatId.MaxHealth:
                {
                    int delta = effect.amount + target.MaxHealth * effect.percent / 100;
                    target.MaxHealth = Math.Max(1, target.MaxHealth + delta);
                    if (delta > 0) target.Health += delta;
                    if (target.Health > target.MaxHealth) target.Health = target.MaxHealth;
                    break;
                }
                case StatId.AttackDamage:
                    target.AttackDamage = Math.Max(0, target.AttackDamage + effect.amount + target.BaseAttackDamage * effect.percent / 100);
                    break;
                case StatId.AttackSpeedPercent:
                    target.AttackSpeedPercent += effect.amount;
                    break;
                case StatId.CritChancePercent:
                    target.CritChancePercent += effect.amount;
                    break;
                case StatId.DamageTakenPercent:
                    target.DamageTakenPercent = Math.Max(10, target.DamageTakenPercent + effect.amount);
                    break;
            }
        }

        // 너비 우선 탐색으로 대상을 사거리 안에 둘 수 있는 가장 가까운 빈 칸을 찾고, 그쪽으로 한 칸 움직인다.
        // 길이 막혀 있으면 제자리에 있는다.
        private void MoveToward(CombatUnit unit, CombatUnit target)
        {
            _stamp++;
            _frontier.Clear();

            int start = _board.IndexOf(unit.Position);
            _visitStamp[start] = _stamp;

            for (int direction = 0; direction < HexCoord.DirectionCount; direction++)
            {
                HexCoord next = unit.Position.Neighbor(direction);
                if (!IsFree(next)) continue;

                int cell = _board.IndexOf(next);
                _visitStamp[cell] = _stamp;
                _firstStep[cell] = cell;
                _frontier.Enqueue(cell);
            }

            while (_frontier.Count > 0)
            {
                int cell = _frontier.Dequeue();
                HexCoord hex = _board.CellAt(cell);

                if (HexCoord.Distance(hex, target.Position) <= unit.AttackRange)
                {
                    HexCoord destination = _board.CellAt(_firstStep[cell]);
                    HexCoord from = unit.Position;

                    _occupant[start] = NoUnit;
                    _occupant[_firstStep[cell]] = unit.Id;
                    unit.Position = destination;
                    unit.MoveCooldown = unit.MoveIntervalTicks;
                    _events.Add(new CombatEvent(Tick, CombatEventType.Move, unit.Id, target.Id, 0, false, from, destination));
                    return;
                }

                for (int direction = 0; direction < HexCoord.DirectionCount; direction++)
                {
                    HexCoord next = hex.Neighbor(direction);
                    if (!IsFree(next)) continue;

                    int nextCell = _board.IndexOf(next);
                    if (_visitStamp[nextCell] == _stamp) continue;

                    _visitStamp[nextCell] = _stamp;
                    _firstStep[nextCell] = _firstStep[cell];
                    _frontier.Enqueue(nextCell);
                }
            }
        }

        private bool IsFree(HexCoord hex)
        {
            return _board.Contains(hex) && _occupant[_board.IndexOf(hex)] == NoUnit;
        }

        private void EvaluateOutcome()
        {
            int players = CountAlive(TeamId.Player);
            int enemies = CountAlive(TeamId.Enemy);

            if (players == 0 && enemies == 0) Outcome = CombatOutcome.Draw;
            else if (enemies == 0) Outcome = CombatOutcome.PlayerWin;
            else if (players == 0) Outcome = CombatOutcome.EnemyWin;
            else if (Tick >= _maxTicks) Outcome = CombatOutcome.Draw;
        }
    }
}
