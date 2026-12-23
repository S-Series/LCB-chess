using System.Collections.Generic;
using LCBChess.Core;
using LCBChess.Core.Combat;
using NUnit.Framework;

namespace LCBChess.Tests
{
    public sealed class CombatSimulationTests
    {
        private static CombatUnitSpec Unit(TeamId team, int column, int row, int health = 500, int damage = 50, int range = 1)
        {
            return new CombatUnitSpec
            {
                DefinitionId = "test",
                Team = team,
                Position = HexCoord.FromOffset(column, row),
                MaxHealth = health,
                AttackDamage = damage,
                AttackRange = range,
                AttackIntervalTicks = 20,
                MoveIntervalTicks = 8,
                CritChancePercent = 25,
            };
        }

        private static List<CombatUnitSpec> MixedArmies()
        {
            return new List<CombatUnitSpec>
            {
                Unit(TeamId.Player, 1, 0, range: 3),
                Unit(TeamId.Player, 3, 1),
                Unit(TeamId.Player, 5, 2),
                Unit(TeamId.Enemy, 1, 7, range: 3),
                Unit(TeamId.Enemy, 3, 6),
                Unit(TeamId.Enemy, 5, 5),
            };
        }

        [Test]
        public void SameSeed_GivesIdenticalResult()
        {
            var board = new HexBoard(7, 8);
            var a = new CombatSimulation(board, MixedArmies(), 12345u, 1200);
            var b = new CombatSimulation(board, MixedArmies(), 12345u, 1200);

            while (!a.IsFinished)
            {
                a.Step();
                b.Step();
                Assert.AreEqual(a.ComputeChecksum(), b.ComputeChecksum(), "틱 " + a.Tick + "에서 어긋남");
            }

            Assert.IsTrue(b.IsFinished);
            Assert.AreEqual(a.Outcome, b.Outcome);
            Assert.AreEqual(a.Events.Count, b.Events.Count);
        }

        [Test]
        public void Combat_AlwaysEnds_WithinMaxTicks()
        {
            var board = new HexBoard(7, 8);
            for (uint seed = 1; seed <= 50; seed++)
            {
                var combat = new CombatSimulation(board, MixedArmies(), seed, 1200);
                combat.RunToEnd();
                Assert.LessOrEqual(combat.Tick, 1200);
                Assert.AreNotEqual(CombatOutcome.InProgress, combat.Outcome);
            }
        }

        [Test]
        public void StrongerSide_Wins()
        {
            var board = new HexBoard(7, 8);
            var specs = new List<CombatUnitSpec>
            {
                Unit(TeamId.Player, 3, 0, health: 5000, damage: 500),
                Unit(TeamId.Enemy, 3, 7, health: 100, damage: 1),
            };

            var combat = new CombatSimulation(board, specs, 7u, 1200);
            Assert.AreEqual(CombatOutcome.PlayerWin, combat.RunToEnd());
            Assert.AreEqual(1, combat.CountAlive(TeamId.Player));
            Assert.AreEqual(0, combat.CountAlive(TeamId.Enemy));
        }

        [Test]
        public void Units_NeverShareACell()
        {
            var board = new HexBoard(7, 8);
            var combat = new CombatSimulation(board, MixedArmies(), 99u, 1200);
            while (!combat.IsFinished)
            {
                combat.Step();
                var seen = new HashSet<HexCoord>();
                foreach (CombatUnit unit in combat.Units)
                {
                    if (!unit.IsAlive) continue;
                    Assert.IsTrue(board.Contains(unit.Position));
                    Assert.IsTrue(seen.Add(unit.Position), "틱 " + combat.Tick + "에 칸이 겹침");
                }
            }
        }

        [Test]
        public void EmptyTeam_EndsImmediately()
        {
            var board = new HexBoard(7, 8);
            var combat = new CombatSimulation(board, new List<CombatUnitSpec> { Unit(TeamId.Player, 0, 0) }, 1u, 1200);
            Assert.AreEqual(CombatOutcome.PlayerWin, combat.Outcome);
        }

        [Test]
        public void Rng_IsReproducible_AndInRange()
        {
            var a = new DeterministicRng(42u);
            var b = new DeterministicRng(42u);
            for (int i = 0; i < 1000; i++)
            {
                int value = a.NextInt(3, 10);
                Assert.AreEqual(value, b.NextInt(3, 10));
                Assert.GreaterOrEqual(value, 3);
                Assert.Less(value, 10);
            }
        }
    }
}
