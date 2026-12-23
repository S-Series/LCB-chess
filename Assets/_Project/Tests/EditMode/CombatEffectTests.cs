using System.Collections.Generic;
using LCBChess.Core;
using LCBChess.Core.Combat;
using LCBChess.Core.Data;
using NUnit.Framework;

namespace LCBChess.Tests
{
    public sealed class CombatEffectTests
    {
        private static CombatUnitSpec Unit(TeamId team, int column, int row, int health = 1000, int damage = 50)
        {
            return new CombatUnitSpec
            {
                DefinitionId = "test",
                Team = team,
                Position = HexCoord.FromOffset(column, row),
                Star = 1,
                MaxHealth = health,
                AttackDamage = damage,
                AttackRange = 1,
                AttackIntervalTicks = 20,
                MoveIntervalTicks = 8,
                CritChancePercent = 0,
            };
        }

        private static EffectData Effect(EffectTrigger trigger, EffectTarget target, EffectAction action, int amount = 0, int percent = 0)
        {
            return new EffectData { trigger = trigger, target = target, action = action, amount = amount, percent = percent };
        }

        // 서로 붙어 있는 1대1. 플레이어가 Id 0이라 먼저 행동한다.
        private static CombatSimulation Duel(CombatUnitSpec player, CombatUnitSpec enemy, CombatRules rules = null)
        {
            player.Position = HexCoord.FromOffset(3, 3);
            enemy.Position = HexCoord.FromOffset(3, 4);
            return new CombatSimulation(new HexBoard(7, 8), new List<CombatUnitSpec> { player, enemy }, 1u, 2000, rules);
        }

        private static int FirstAttackDamage(CombatSimulation combat, int attackerId)
        {
            foreach (CombatEvent e in combat.Events)
            {
                if (e.Type == CombatEventType.Attack && e.SourceId == attackerId) return e.Value;
            }
            return -1;
        }

        [Test]
        public void Resistance_ScalesDamage()
        {
            CombatUnitSpec attacker = Unit(TeamId.Player, 0, 0, damage: 100);
            attacker.AttackType = AttackType.Slash;

            CombatUnitSpec normal = Unit(TeamId.Enemy, 0, 0, damage: 0);
            CombatUnitSpec fatal = normal;
            fatal.SlashResistance = Resistance.Fatal;
            CombatUnitSpec ineffective = normal;
            ineffective.SlashResistance = Resistance.Ineffective;

            CombatSimulation a = Duel(attacker, normal);
            CombatSimulation b = Duel(attacker, fatal);
            CombatSimulation c = Duel(attacker, ineffective);
            a.Step();
            b.Step();
            c.Step();

            Assert.AreEqual(100, FirstAttackDamage(a, 0));
            Assert.AreEqual(150, FirstAttackDamage(b, 0));
            Assert.AreEqual(50, FirstAttackDamage(c, 0));
        }

        [Test]
        public void Mana_FillsFromAttacks_ThenSkillCasts()
        {
            CombatUnitSpec caster = Unit(TeamId.Player, 0, 0, damage: 10);
            caster.MaxMana = 30;
            caster.Skill = new SkillData
            {
                effects = { new EffectData { target = EffectTarget.CurrentTarget, action = EffectAction.Damage, attackType = AttackType.Blunt, amount = 300 } },
            };
            CombatUnitSpec dummy = Unit(TeamId.Enemy, 0, 0, health: 5000, damage: 0);

            // 맞아서 차는 마나를 꺼서 공격으로 차는 양만 본다.
            CombatSimulation combat = Duel(caster, dummy, new CombatRules { manaPerHitTaken = 0 });
            for (int i = 0; i < 100; i++) combat.Step();

            int attacksBeforeCast = 0;
            bool cast = false;
            foreach (CombatEvent e in combat.Events)
            {
                if (e.Type == CombatEventType.Cast) { cast = true; break; }
                if (e.Type == CombatEventType.Attack && e.SourceId == 0) attacksBeforeCast++;
            }

            Assert.IsTrue(cast, "스킬을 한 번도 쓰지 않음");
            Assert.AreEqual(3, attacksBeforeCast, "마나 30은 공격 3번으로 차야 한다");

            bool sawSkillDamage = false;
            foreach (CombatEvent e in combat.Events)
            {
                if (e.Type == CombatEventType.EffectDamage && e.Value == 300) sawSkillDamage = true;
            }
            Assert.IsTrue(sawSkillDamage);
        }

        [Test]
        public void Burn_DealsDamageEachInterval_AndDecays()
        {
            CombatUnitSpec source = Unit(TeamId.Player, 0, 0, damage: 0);
            source.Passives = new List<EffectData>
            {
                new EffectData { trigger = EffectTrigger.CombatStart, target = EffectTarget.AllEnemies, action = EffectAction.ApplyStatus, status = StatusId.Burn, amount = 3 },
            };
            CombatUnitSpec victim = Unit(TeamId.Enemy, 0, 0, health: 1000, damage: 0);

            var rules = new CombatRules();
            CombatSimulation combat = Duel(source, victim, rules);
            Assert.AreEqual(3, combat.Units[1].GetStatus(StatusId.Burn));

            for (int i = 0; i < rules.burnIntervalTicks * 4; i++) combat.Step();

            // 3 + 2 + 1 중첩만큼 피해를 받고 사라진다.
            Assert.AreEqual(0, combat.Units[1].GetStatus(StatusId.Burn));
            Assert.AreEqual(1000 - 6 * rules.burnDamagePerStack, combat.Units[1].Health);
        }

        [Test]
        public void Bleed_HurtsTheAttacker_WhenItAttacks()
        {
            CombatUnitSpec source = Unit(TeamId.Player, 0, 0, damage: 0);
            source.Passives = new List<EffectData>
            {
                new EffectData { trigger = EffectTrigger.CombatStart, target = EffectTarget.AllEnemies, action = EffectAction.ApplyStatus, status = StatusId.Bleed, amount = 2 },
            };
            CombatUnitSpec bleeder = Unit(TeamId.Enemy, 0, 0, health: 1000, damage: 1);

            var rules = new CombatRules();
            CombatSimulation combat = Duel(source, bleeder, rules);
            combat.Step();

            Assert.AreEqual(1, combat.Units[1].GetStatus(StatusId.Bleed));
            Assert.AreEqual(1000 - 2 * rules.bleedDamagePerStack, combat.Units[1].Health);
        }

        [Test]
        public void TremorBurst_StunsInProportionToStacks()
        {
            CombatUnitSpec source = Unit(TeamId.Player, 0, 0, damage: 0);
            source.Passives = new List<EffectData>
            {
                new EffectData { trigger = EffectTrigger.CombatStart, target = EffectTarget.AllEnemies, action = EffectAction.ApplyStatus, status = StatusId.Tremor, amount = 5 },
                new EffectData { trigger = EffectTrigger.CombatStart, target = EffectTarget.AllEnemies, action = EffectAction.TremorBurst, amount = 4 },
            };
            CombatUnitSpec victim = Unit(TeamId.Enemy, 0, 0, health: 1000, damage: 10);

            CombatSimulation combat = Duel(source, victim);
            Assert.AreEqual(20, combat.Units[1].StunTicks);
            Assert.AreEqual(0, combat.Units[1].GetStatus(StatusId.Tremor));

            for (int i = 0; i < 20; i++) combat.Step();
            Assert.AreEqual(1000, combat.Units[0].Health, "멈춰 있는 동안에는 공격하지 못한다");

            combat.Step();
            Assert.Less(combat.Units[0].Health, 1000, "풀리면 바로 공격한다");
        }

        [Test]
        public void Poise_RaisesCritChance_AndIsSpentOnCrit()
        {
            CombatUnitSpec attacker = Unit(TeamId.Player, 0, 0, damage: 100);
            attacker.Passives = new List<EffectData>
            {
                // 호흡 20이면 치명타 확률이 100%가 된다.
                new EffectData { trigger = EffectTrigger.CombatStart, target = EffectTarget.Self, action = EffectAction.ApplyStatus, status = StatusId.Poise, amount = 20 },
            };
            CombatUnitSpec dummy = Unit(TeamId.Enemy, 0, 0, health: 5000, damage: 0);

            CombatSimulation combat = Duel(attacker, dummy);
            combat.Step();

            Assert.AreEqual(150, FirstAttackDamage(combat, 0));
            Assert.AreEqual(19, combat.Units[0].GetStatus(StatusId.Poise));
        }

        [Test]
        public void ModifyStat_AppliesAtCombatStart()
        {
            CombatUnitSpec unit = Unit(TeamId.Player, 0, 0, health: 1000, damage: 100);
            unit.Passives = new List<EffectData>
            {
                new EffectData { trigger = EffectTrigger.CombatStart, target = EffectTarget.Self, action = EffectAction.ModifyStat, stat = StatId.MaxHealth, percent = 30 },
                new EffectData { trigger = EffectTrigger.CombatStart, target = EffectTarget.Self, action = EffectAction.ModifyStat, stat = StatId.AttackDamage, percent = 35 },
                new EffectData { trigger = EffectTrigger.CombatStart, target = EffectTarget.Self, action = EffectAction.ModifyStat, stat = StatId.AttackSpeedPercent, amount = 100 },
                new EffectData { trigger = EffectTrigger.CombatStart, target = EffectTarget.Self, action = EffectAction.ModifyStat, stat = StatId.DamageTakenPercent, amount = -10 },
            };
            CombatUnitSpec dummy = Unit(TeamId.Enemy, 0, 0, health: 5000, damage: 100);

            CombatSimulation combat = Duel(unit, dummy);
            CombatUnit player = combat.Units[0];
            Assert.AreEqual(1300, player.MaxHealth);
            Assert.AreEqual(1300, player.Health);
            Assert.AreEqual(135, player.AttackDamage);
            Assert.AreEqual(10, player.AttackIntervalTicks);

            combat.Step();
            Assert.AreEqual(1300 - 90, player.Health, "받는 피해 -10%");
        }

        [Test]
        public void OnKill_Trigger_Fires()
        {
            CombatUnitSpec killer = Unit(TeamId.Player, 0, 0, damage: 500);
            killer.Passives = new List<EffectData>
            {
                new EffectData { trigger = EffectTrigger.OnKill, target = EffectTarget.Self, action = EffectAction.ApplyStatus, status = StatusId.Charge, amount = 7 },
            };
            CombatUnitSpec weak = Unit(TeamId.Enemy, 0, 0, health: 100, damage: 0);

            CombatSimulation combat = Duel(killer, weak);
            combat.Step();

            Assert.AreEqual(CombatOutcome.PlayerWin, combat.Outcome);
            Assert.AreEqual(7, combat.Units[0].GetStatus(StatusId.Charge));
        }

        [Test]
        public void Synergy_CountsEachIdentityOnce_AndPicksHighestTier()
        {
            GameContent content = DefaultContent.Create();
            var ids = new List<string>
            {
                "wedge_office_fixer_sinclair",
                "wedge_office_fixer_don_quixote",
                "dawn_office_fixer_faust",
                "dawn_office_rep_gregor",
                "wedge_office_fixer_sinclair",
            };

            List<SynergyStatus> synergies = CombatSetup.ComputeSynergies(content, ids);
            SynergyStatus fixer = synergies.Find(s => s.Synergy.id == DefaultContent.Fixer);
            SynergyStatus wedge = synergies.Find(s => s.Synergy.id == DefaultContent.Wedge);
            SynergyStatus burn = synergies.Find(s => s.Synergy.id == DefaultContent.Burn);

            Assert.AreEqual(4, fixer.Count, "같은 인격은 한 번만 센다");
            Assert.AreEqual(1, fixer.TierIndex, "해결사 4기는 두 번째 단계");
            Assert.AreEqual(6, fixer.NextRequiredCount);
            Assert.AreEqual(2, wedge.Count);
            Assert.AreEqual(0, wedge.TierIndex);
            Assert.AreEqual(2, burn.Count);
            Assert.IsTrue(burn.IsActive);
        }

        [Test]
        public void Synergy_Effects_ReachTheSimulation()
        {
            GameContent content = DefaultContent.Create();
            var players = new List<Combatant>
            {
                new Combatant("wedge_office_fixer_sinclair", 1, HexCoord.FromOffset(2, 3)),
                new Combatant("wedge_office_fixer_don_quixote", 1, HexCoord.FromOffset(4, 3)),
            };
            var enemies = new List<Combatant> { new Combatant("dawn_office_fixer_sinclair", 1, HexCoord.FromOffset(3, 7)) };

            CombatSimulation combat = CombatSetup.Build(content, players, enemies, 5u);
            UnitData sinclair = content.GetUnit("wedge_office_fixer_sinclair");

            // 쐐기 사무소 2기: 최대 체력 +15%. 호흡 2기: 전투 시작 시 호흡 4.
            Assert.AreEqual(sinclair.maxHealth * 115 / 100, combat.Units[0].MaxHealth);
            Assert.AreEqual(4, combat.Units[0].GetStatus(StatusId.Poise));
            // 적은 혼자라 아무 시너지도 없다.
            Assert.AreEqual(content.GetUnit("dawn_office_fixer_sinclair").maxHealth, combat.Units[2].MaxHealth);
        }

        [Test]
        public void DefaultContent_IsValid()
        {
            List<string> problems = DefaultContent.Create().Validate();
            Assert.IsEmpty(problems, string.Join("\n", problems));
        }

        [Test]
        public void FullContentCombat_IsDeterministic()
        {
            GameContent content = DefaultContent.Create();
            EncounterData boss = content.GetEncounter("f3_boss");
            var enemies = new List<Combatant>();
            foreach (EncounterUnit unit in boss.units) enemies.Add(new Combatant(unit.unitId, unit.star, HexCoord.FromOffset(unit.column, unit.row)));

            var players = new List<Combatant>
            {
                new Combatant("dawn_office_rep_gregor", 2, HexCoord.FromOffset(3, 3)),
                new Combatant("dawn_office_fixer_faust", 2, HexCoord.FromOffset(2, 3)),
                new Combatant("wedge_office_rep_outis", 2, HexCoord.FromOffset(4, 3)),
                new Combatant("wedge_office_fixer_don_quixote", 2, HexCoord.FromOffset(1, 3)),
                new Combatant("pequod_harpooneer_heathcliff", 2, HexCoord.FromOffset(3, 2)),
                new Combatant("pequod_captain_ishmael", 2, HexCoord.FromOffset(5, 3)),
            };

            for (uint seed = 1; seed <= 20; seed++)
            {
                CombatSimulation a = CombatSetup.Build(content, players, enemies, seed);
                CombatSimulation b = CombatSetup.Build(content, players, enemies, seed);
                while (!a.IsFinished)
                {
                    a.Step();
                    b.Step();
                    Assert.AreEqual(a.ComputeChecksum(), b.ComputeChecksum(), "시드 " + seed + ", 틱 " + a.Tick);
                }
                Assert.AreNotEqual(CombatOutcome.InProgress, a.Outcome);
                Assert.LessOrEqual(a.Tick, content.Rules.CombatMaxTicks);
            }
        }
    }
}
