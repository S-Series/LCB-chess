using System.Collections.Generic;
using LCBChess.Core.Data;

namespace LCBChess.Core.Combat
{
    /// <summary>켜져 있거나 켜질 수 있는 시너지 하나의 현황.</summary>
    public readonly struct SynergyStatus
    {
        public readonly SynergyData Synergy;
        public readonly int Count;
        /// <summary>켜진 단계의 인덱스. 아무 단계도 안 켜졌으면 -1.</summary>
        public readonly int TierIndex;

        public SynergyStatus(SynergyData synergy, int count, int tierIndex)
        {
            Synergy = synergy;
            Count = count;
            TierIndex = tierIndex;
        }

        public bool IsActive => TierIndex >= 0;
        public SynergyTierData ActiveTier => TierIndex >= 0 ? Synergy.tiers[TierIndex] : null;

        /// <summary>다음 단계에 필요한 수. 더 올라갈 단계가 없으면 0.</summary>
        public int NextRequiredCount => TierIndex + 1 < Synergy.tiers.Count ? Synergy.tiers[TierIndex + 1].requiredCount : 0;
    }

    /// <summary>한 전투에 들어갈 유닛 하나. 어떤 유닛이 몇 성으로 어느 칸에 서는지.</summary>
    public readonly struct Combatant
    {
        public readonly string UnitId;
        public readonly int Star;
        public readonly HexCoord Position;

        public Combatant(string unitId, int star, HexCoord position)
        {
            UnitId = unitId;
            Star = star;
            Position = position;
        }
    }

    /// <summary>보드 배치를 전투 시뮬레이션의 입력으로 바꾼다. 시너지 계산도 여기서 한다.</summary>
    public static class CombatSetup
    {
        /// <summary>
        /// 한 팀의 시너지 현황. 같은 유닛(같은 인격)은 한 번만 센다.
        /// 결과 순서는 content.Synergies의 순서이고, 해당 유닛이 하나도 없는 시너지는 빠진다.
        /// </summary>
        public static List<SynergyStatus> ComputeSynergies(GameContent content, IReadOnlyList<string> unitIds)
        {
            var result = new List<SynergyStatus>();
            var counted = new HashSet<string>();
            var counts = new Dictionary<string, int>();

            for (int i = 0; i < unitIds.Count; i++)
            {
                UnitData unit = content.GetUnit(unitIds[i]);
                if (unit == null || !counted.Add(unit.id)) continue;

                for (int s = 0; s < unit.synergyIds.Count; s++)
                {
                    string synergyId = unit.synergyIds[s];
                    counts.TryGetValue(synergyId, out int current);
                    counts[synergyId] = current + 1;
                }
            }

            for (int i = 0; i < content.Synergies.Count; i++)
            {
                SynergyData synergy = content.Synergies[i];
                if (!counts.TryGetValue(synergy.id, out int count)) continue;
                result.Add(new SynergyStatus(synergy, count, synergy.GetActiveTierIndex(count)));
            }

            return result;
        }

        public static CombatSimulation Build(GameContent content, IReadOnlyList<Combatant> playerUnits, IReadOnlyList<Combatant> enemyUnits, uint seed)
        {
            var specs = new List<CombatUnitSpec>(playerUnits.Count + enemyUnits.Count);
            AddTeam(content, playerUnits, TeamId.Player, specs);
            AddTeam(content, enemyUnits, TeamId.Enemy, specs);
            return new CombatSimulation(content.CreateBoard(), specs, seed, content.Rules.CombatMaxTicks, content.Rules);
        }

        private static void AddTeam(GameContent content, IReadOnlyList<Combatant> team, TeamId teamId, List<CombatUnitSpec> specs)
        {
            var unitIds = new List<string>(team.Count);
            for (int i = 0; i < team.Count; i++) unitIds.Add(team[i].UnitId);
            List<SynergyStatus> synergies = ComputeSynergies(content, unitIds);

            for (int i = 0; i < team.Count; i++)
            {
                UnitData unit = content.GetUnit(team[i].UnitId);
                if (unit == null) continue;
                specs.Add(CreateSpec(unit, teamId, team[i].Position, team[i].Star, synergies));
            }
        }

        public static CombatUnitSpec CreateSpec(UnitData unit, TeamId team, HexCoord position, int star, IReadOnlyList<SynergyStatus> teamSynergies)
        {
            int scale = unit.GetStarScalePercent(star);

            List<EffectData> passives = null;
            if (teamSynergies != null)
            {
                for (int i = 0; i < teamSynergies.Count; i++)
                {
                    SynergyStatus status = teamSynergies[i];
                    if (!status.IsActive || !unit.synergyIds.Contains(status.Synergy.id)) continue;

                    List<EffectData> effects = status.ActiveTier.effects;
                    if (effects == null || effects.Count == 0) continue;
                    if (passives == null) passives = new List<EffectData>();
                    passives.AddRange(effects);
                }
            }

            return new CombatUnitSpec
            {
                DefinitionId = unit.id,
                Team = team,
                Position = position,
                Star = star,
                MaxHealth = unit.maxHealth * scale / 100,
                AttackDamage = unit.attackDamage * scale / 100,
                AttackRange = unit.attackRange,
                AttackIntervalTicks = unit.attackIntervalTicks,
                MoveIntervalTicks = unit.moveIntervalTicks,
                CritChancePercent = unit.critChancePercent,
                AttackType = unit.attackType,
                SlashResistance = unit.slashResistance,
                PierceResistance = unit.pierceResistance,
                BluntResistance = unit.bluntResistance,
                MaxMana = unit.maxMana,
                StartingMana = unit.startingMana,
                Skill = unit.skill,
                Passives = passives,
            };
        }
    }
}
