using System;
using System.Collections.Generic;
using LCBChess.Core.Data;

namespace LCBChess.Core.Combat
{
    public enum TeamId : byte
    {
        Player = 0,
        Enemy = 1,
    }

    public enum CombatOutcome
    {
        InProgress,
        PlayerWin,
        EnemyWin,
        Draw,
    }

    /// <summary>
    /// 전투에 들어가는 유닛 한 기의 초기값. 시간은 전부 틱 단위의 정수이고 소수는 쓰지 않는다.
    /// </summary>
    [Serializable]
    public struct CombatUnitSpec
    {
        public string DefinitionId;
        public TeamId Team;
        public HexCoord Position;
        public int Star;
        public int MaxHealth;
        public int AttackDamage;
        public int AttackRange;
        public int AttackIntervalTicks;
        public int MoveIntervalTicks;
        public int CritChancePercent;

        public AttackType AttackType;
        public Resistance SlashResistance;
        public Resistance PierceResistance;
        public Resistance BluntResistance;

        /// <summary>0이면 스킬을 쓰지 않는다.</summary>
        public int MaxMana;
        public int StartingMana;
        public SkillData Skill;
        /// <summary>시너지 등에서 붙은, 조건이 맞을 때 발동하는 효과.</summary>
        public List<EffectData> Passives;
    }

    /// <summary>전투 중인 유닛의 현재 상태.</summary>
    public sealed class CombatUnit
    {
        private readonly int[] _status = new int[StatusIds.Count];
        private readonly Resistance[] _resistances = new Resistance[3];

        public int Id { get; }
        public string DefinitionId { get; }
        public TeamId Team { get; }
        public int Star { get; }
        public int AttackRange { get; }
        public int MoveIntervalTicks { get; }
        public AttackType AttackType { get; }
        public int MaxMana { get; }
        public SkillData Skill { get; }
        public IReadOnlyList<EffectData> Passives { get; }

        /// <summary>보정이 붙기 전의 공격력. 퍼센트 보정의 기준이다.</summary>
        public int BaseAttackDamage { get; }
        public int BaseAttackIntervalTicks { get; }

        public int MaxHealth { get; internal set; }
        public int AttackDamage { get; internal set; }
        public int AttackSpeedPercent { get; internal set; }
        public int CritChancePercent { get; internal set; }
        /// <summary>받는 피해 비율(%). 기본 100.</summary>
        public int DamageTakenPercent { get; internal set; } = 100;

        public int Health { get; internal set; }
        public int Mana { get; internal set; }
        public HexCoord Position { get; internal set; }
        public int AttackCooldown { get; internal set; }
        public int MoveCooldown { get; internal set; }
        /// <summary>행동할 수 없는 남은 틱 수.</summary>
        public int StunTicks { get; internal set; }

        public bool IsAlive => Health > 0;

        public int AttackIntervalTicks => Math.Max(1, BaseAttackIntervalTicks * 100 / Math.Max(10, 100 + AttackSpeedPercent));

        internal CombatUnit(int id, CombatUnitSpec spec)
        {
            Id = id;
            DefinitionId = spec.DefinitionId;
            Team = spec.Team;
            Star = Math.Max(1, spec.Star);
            MaxHealth = Math.Max(1, spec.MaxHealth);
            BaseAttackDamage = Math.Max(0, spec.AttackDamage);
            AttackDamage = BaseAttackDamage;
            AttackRange = Math.Max(1, spec.AttackRange);
            BaseAttackIntervalTicks = Math.Max(1, spec.AttackIntervalTicks);
            MoveIntervalTicks = Math.Max(1, spec.MoveIntervalTicks);
            CritChancePercent = spec.CritChancePercent;
            AttackType = spec.AttackType;
            _resistances[(int)AttackType.Slash] = spec.SlashResistance;
            _resistances[(int)AttackType.Pierce] = spec.PierceResistance;
            _resistances[(int)AttackType.Blunt] = spec.BluntResistance;
            MaxMana = Math.Max(0, spec.MaxMana);
            Mana = Math.Min(MaxMana, Math.Max(0, spec.StartingMana));
            Skill = spec.Skill;
            Passives = spec.Passives ?? (IReadOnlyList<EffectData>)Array.Empty<EffectData>();
            Health = MaxHealth;
            Position = spec.Position;
        }

        public int GetStatus(StatusId status)
        {
            return _status[(int)status];
        }

        internal void SetStatus(StatusId status, int stacks)
        {
            _status[(int)status] = Math.Max(0, stacks);
        }

        public Resistance GetResistance(AttackType type)
        {
            return _resistances[(int)type];
        }
    }

    public enum CombatEventType
    {
        Move,
        /// <summary>기본 공격. Value는 피해, Detail은 AttackType.</summary>
        Attack,
        Death,
        /// <summary>스킬 시전. TargetId는 대상(없으면 -1).</summary>
        Cast,
        /// <summary>스킬이나 효과로 들어간 피해. Value는 피해, Detail은 AttackType.</summary>
        EffectDamage,
        /// <summary>상태 이상으로 들어간 피해. Value는 피해, Detail은 StatusId.</summary>
        StatusDamage,
        /// <summary>상태 이상 부여. Value는 중첩 수, Detail은 StatusId.</summary>
        StatusApplied,
        Heal,
        /// <summary>행동 불가. Value는 틱 수.</summary>
        Stun,
    }

    /// <summary>
    /// 시뮬레이션이 남기는 기록. 화면 연출(애니메이션, 이펙트)은 이 기록을 읽어서 재생한다.
    /// </summary>
    public readonly struct CombatEvent
    {
        public const int NoUnit = -1;

        public readonly int Tick;
        public readonly CombatEventType Type;
        public readonly int SourceId;
        public readonly int TargetId;
        public readonly int Value;
        public readonly bool IsCritical;
        public readonly HexCoord From;
        public readonly HexCoord To;
        public readonly int Detail;

        public CombatEvent(int tick, CombatEventType type, int sourceId, int targetId, int value, bool isCritical, HexCoord from, HexCoord to, int detail = 0)
        {
            Tick = tick;
            Type = type;
            SourceId = sourceId;
            TargetId = targetId;
            Value = value;
            IsCritical = isCritical;
            From = from;
            To = to;
            Detail = detail;
        }
    }
}
