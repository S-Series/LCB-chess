using System.Collections.Generic;
using LCBChess.Core;
using LCBChess.Core.Combat;
using LCBChess.Core.Data;
using LCBChess.Core.Run;
using NUnit.Framework;

namespace LCBChess.Tests
{
    public sealed class RunSessionTests
    {
        private const string YiSang = "pequod_first_mate_yi_sang";
        private const string WedgeSinclair = "wedge_office_fixer_sinclair";
        private const string DawnSinclair = "dawn_office_fixer_sinclair";

        // 상점에 원하는 유닛만 나오게, 유닛을 하나만 남긴 콘텐츠.
        private static GameContent SingleUnitContent(string unitId, int startingGold = 100)
        {
            GameContent full = DefaultContent.Create();
            EconomyConfig economy = DefaultContent.CreateEconomy();
            economy.startingGold = startingGold;
            var units = new List<UnitData> { full.GetUnit(unitId) };

            // 적 편성도 남긴 유닛만 쓰도록 바꾼다.
            List<EncounterData> encounters = DefaultContent.CreateEncounters();
            foreach (EncounterData encounter in encounters)
            {
                foreach (EncounterUnit enemy in encounter.units) enemy.unitId = unitId;
            }
            return new GameContent(full.Rules, economy, full.Run, units, full.Synergies, encounters);
        }

        private static RunSession StartInPrep(GameContent content, uint seed = 1u)
        {
            var run = new RunSession(content, seed);
            Assert.AreEqual(RunPhase.MapSelect, run.Phase);
            Assert.AreEqual(ActionResult.Ok, run.ChooseNode(0));
            Assert.AreEqual(RunPhase.Prep, run.Phase);
            return run;
        }

        private static int Cell(RunSession run, int column, int row)
        {
            return run.Board.IndexOf(HexCoord.FromOffset(column, row));
        }

        private static int BuyAny(RunSession run)
        {
            for (int slot = 0; slot < run.Player.ShopSlotCount; slot++)
            {
                if (run.Player.GetShop(slot) != null && run.BuyFromShop(slot) == ActionResult.Ok) return slot;
            }
            return -1;
        }

        [Test]
        public void NewRun_StartsWithConfiguredValues_AndAFullShop()
        {
            GameContent content = DefaultContent.Create();
            var run = new RunSession(content, 7u);

            Assert.AreEqual(content.Economy.startingHealth, run.Player.Health);
            Assert.AreEqual(content.Economy.startingGold, run.Player.Gold);
            Assert.AreEqual(content.Economy.startingLevel, run.Player.Level);
            Assert.AreEqual(content.Run.fightsPerFloor + 1, run.FloorMap.Count, "일반 전투 뒤에 보스 한 칸");
            Assert.GreaterOrEqual(run.NodeChoices.Count, content.Run.minNodeChoices);
            Assert.LessOrEqual(run.NodeChoices.Count, content.Run.maxNodeChoices);
            for (int slot = 0; slot < run.Player.ShopSlotCount; slot++) Assert.IsNotNull(run.Player.GetShop(slot));
        }

        [Test]
        public void Buying_CostsGold_AndGoesToBench()
        {
            RunSession run = StartInPrep(SingleUnitContent(YiSang, startingGold: 5));
            Assert.AreEqual(ActionResult.Ok, run.BuyFromShop(0));
            Assert.AreEqual(4, run.Player.Gold);
            Assert.AreEqual(YiSang, run.Player.GetBench(0).UnitId);
            Assert.IsNull(run.Player.GetShop(0));
            Assert.AreEqual(ActionResult.NothingThere, run.BuyFromShop(0));
        }

        [Test]
        public void Buying_FailsWithoutGold()
        {
            RunSession run = StartInPrep(SingleUnitContent(YiSang, startingGold: 0));
            Assert.AreEqual(ActionResult.NotEnoughGold, run.BuyFromShop(0));
            Assert.AreEqual(ActionResult.NotEnoughGold, run.Reroll());
            Assert.AreEqual(ActionResult.NotEnoughGold, run.BuyXp());
        }

        [Test]
        public void ThreeCopies_MergeIntoTwoStar_AndNineIntoThreeStar()
        {
            RunSession run = StartInPrep(SingleUnitContent(YiSang));

            for (int i = 0; i < 3; i++) Assert.AreNotEqual(-1, BuyAny(run));
            Assert.AreEqual(1, run.Player.BenchCount);
            Assert.AreEqual(2, run.Player.GetBench(0).Star);

            int bought = 3;
            while (bought < 9)
            {
                if (BuyAny(run) >= 0) bought++;
                else Assert.AreEqual(ActionResult.Ok, run.Reroll());
            }

            Assert.AreEqual(1, run.Player.BenchCount);
            Assert.AreEqual(3, run.Player.GetBench(0).Star);
        }

        [Test]
        public void Merge_KeepsTheUnitOnTheBoard()
        {
            RunSession run = StartInPrep(SingleUnitContent(YiSang));
            BuyAny(run);
            int cell = Cell(run, 3, 1);
            Assert.AreEqual(ActionResult.Ok, run.Move(SlotRef.Bench(0), SlotRef.Board(cell)));

            BuyAny(run);
            BuyAny(run);

            Assert.AreEqual(0, run.Player.BenchCount);
            Assert.AreEqual(2, run.Player.GetBoard(cell).Star);
        }

        [Test]
        public void FullBench_StillAllowsAPurchaseThatMerges()
        {
            GameContent content = SingleUnitContent(YiSang, startingGold: 500);
            content.Economy.benchSize = 2;
            RunSession run = StartInPrep(content);

            Assert.AreNotEqual(-1, BuyAny(run));
            Assert.AreNotEqual(-1, BuyAny(run));
            Assert.AreEqual(2, run.Player.BenchCount);

            // 벤치 2칸이 꽉 찼지만 세 번째 장은 합성되므로 살 수 있다.
            Assert.AreNotEqual(-1, BuyAny(run));
            Assert.AreEqual(1, run.Player.BenchCount);
            Assert.AreEqual(2, run.Player.GetBench(0).Star);

            // 2성 하나와 1성 하나로 꽉 채우면 더는 못 산다.
            Assert.AreNotEqual(-1, BuyAny(run));
            int slot = -1;
            for (int i = 0; i < run.Player.ShopSlotCount; i++)
            {
                if (run.Player.GetShop(i) != null) slot = i;
            }
            Assert.AreNotEqual(-1, slot);
            Assert.AreEqual(ActionResult.BenchFull, run.BuyFromShop(slot));
        }

        [Test]
        public void Selling_RefundsGold_AndReturnsCopiesToThePool()
        {
            RunSession run = StartInPrep(SingleUnitContent(YiSang));
            // 상점에 깔린 장은 이미 풀에서 빠져 있으므로, 사는 것만으로는 풀이 변하지 않는다.
            int poolAtStart = run.GetPoolRemaining(YiSang);

            for (int i = 0; i < 3; i++) BuyAny(run);
            int gold = run.Player.Gold;
            Assert.AreEqual(poolAtStart, run.GetPoolRemaining(YiSang));

            // 1코스트 2성은 3골드.
            Assert.AreEqual(3, run.GetSellValue(run.Player.GetBench(0)));
            Assert.AreEqual(ActionResult.Ok, run.Sell(SlotRef.Bench(0)));
            Assert.AreEqual(gold + 3, run.Player.Gold);
            Assert.AreEqual(poolAtStart + 3, run.GetPoolRemaining(YiSang));
            Assert.AreEqual(ActionResult.NothingThere, run.Sell(SlotRef.Bench(0)));
        }

        [Test]
        public void Pool_IsConserved_AcrossRerolls()
        {
            GameContent content = DefaultContent.Create();
            content.Economy.startingGold = 1000;
            RunSession run = StartInPrep(content);

            for (int i = 0; i < 100; i++)
            {
                if (i % 3 == 0) BuyAny(run);
                Assert.AreEqual(ActionResult.Ok, run.Reroll());

                foreach (UnitData unit in content.Units)
                {
                    int owned = 0;
                    for (int b = 0; b < run.Player.BenchSize; b++)
                    {
                        UnitInstance instance = run.Player.GetBench(b);
                        if (instance != null && instance.UnitId == unit.id) owned += instance.Star == 1 ? 1 : instance.Star == 2 ? 3 : 9;
                    }
                    int inShop = 0;
                    for (int s = 0; s < run.Player.ShopSlotCount; s++)
                    {
                        if (run.Player.GetShop(s) == unit.id) inShop++;
                    }
                    Assert.AreEqual(content.Economy.GetPoolSize(unit.cost), run.GetPoolRemaining(unit.id) + owned + inShop, unit.id);
                }
            }
        }

        [Test]
        public void Board_IsLimitedByLevel_AndToPlayerSide()
        {
            GameContent content = SingleUnitContent(YiSang);
            content.Economy.startingLevel = 1;
            RunSession run = StartInPrep(content);
            BuyAny(run);
            BuyAny(run);

            Assert.AreEqual(ActionResult.InvalidTarget, run.Move(SlotRef.Bench(0), SlotRef.Board(Cell(run, 3, 5))), "적 진영에는 못 놓는다");
            Assert.AreEqual(ActionResult.Ok, run.Move(SlotRef.Bench(0), SlotRef.Board(Cell(run, 3, 1))));
            // 같은 인격 두 번째는 수감자가 겹쳐서도 막히지만, 여기서는 레벨 제한이 먼저다.
            Assert.AreEqual(ActionResult.BoardFull, run.Move(SlotRef.Bench(1), SlotRef.Board(Cell(run, 4, 1))));
        }

        [Test]
        public void SameSinner_CannotShareTheBoard_ButCanSwap()
        {
            GameContent full = DefaultContent.Create();
            EconomyConfig economy = DefaultContent.CreateEconomy();
            economy.startingGold = 500;
            economy.startingLevel = 6;
            var units = new List<UnitData> { full.GetUnit(WedgeSinclair), full.GetUnit(DawnSinclair) };
            var content = new GameContent(full.Rules, economy, full.Run, units, full.Synergies, full.Encounters);
            RunSession run = StartInPrep(content);

            // 두 싱클레어를 한 장씩 벤치에 모은다.
            int wedgeSlot = -1;
            int dawnSlot = -1;
            for (int guard = 0; guard < 200 && (wedgeSlot < 0 || dawnSlot < 0); guard++)
            {
                for (int slot = 0; slot < run.Player.ShopSlotCount; slot++)
                {
                    string offer = run.Player.GetShop(slot);
                    if (offer == WedgeSinclair && wedgeSlot < 0)
                    {
                        run.BuyFromShop(slot);
                        wedgeSlot = FindBench(run, WedgeSinclair);
                    }
                    else if (offer == DawnSinclair && dawnSlot < 0)
                    {
                        run.BuyFromShop(slot);
                        dawnSlot = FindBench(run, DawnSinclair);
                    }
                }
                if (wedgeSlot < 0 || dawnSlot < 0) run.Reroll();
            }
            Assert.GreaterOrEqual(wedgeSlot, 0);
            Assert.GreaterOrEqual(dawnSlot, 0);

            int cellA = Cell(run, 2, 1);
            int cellB = Cell(run, 4, 1);
            Assert.AreEqual(ActionResult.Ok, run.Move(SlotRef.Bench(wedgeSlot), SlotRef.Board(cellA)));
            Assert.AreEqual(ActionResult.DuplicateSinner, run.Move(SlotRef.Bench(dawnSlot), SlotRef.Board(cellB)));

            // 같은 칸에 놓아 서로 바꾸는 것은 된다.
            Assert.AreEqual(ActionResult.Ok, run.Move(SlotRef.Bench(dawnSlot), SlotRef.Board(cellA)));
            Assert.AreEqual(DawnSinclair, run.Player.GetBoard(cellA).UnitId);
            Assert.AreEqual(WedgeSinclair, run.Player.GetBench(dawnSlot).UnitId);
        }

        private static int FindBench(RunSession run, string unitId)
        {
            for (int i = 0; i < run.Player.BenchSize; i++)
            {
                UnitInstance unit = run.Player.GetBench(i);
                if (unit != null && unit.UnitId == unitId) return i;
            }
            return -1;
        }

        [Test]
        public void BuyingXp_LevelsUp()
        {
            GameContent content = SingleUnitContent(YiSang, startingGold: 100);
            content.Economy.startingLevel = 1;
            RunSession run = StartInPrep(content);

            // 1레벨에서 2레벨은 2, 2에서 3은 4. 경험치 4를 한 번 사면 2레벨에 2가 남는다.
            Assert.AreEqual(ActionResult.Ok, run.BuyXp());
            Assert.AreEqual(2, run.Player.Level);
            Assert.AreEqual(2, run.Player.Xp);
            Assert.AreEqual(4, run.GetXpToNextLevel());

            for (int i = 0; i < 40 && run.Player.Level < content.Economy.maxLevel; i++) run.BuyXp();
            Assert.AreEqual(content.Economy.maxLevel, run.Player.Level);
            Assert.AreEqual(ActionResult.MaxLevel, run.BuyXp());
        }

        [Test]
        public void Income_AddsInterestAndStreaks()
        {
            var economy = new EconomyConfig();
            Assert.AreEqual(0, economy.GetInterest(9));
            Assert.AreEqual(2, economy.GetInterest(29));
            Assert.AreEqual(economy.maxInterest, economy.GetInterest(500));
            Assert.AreEqual(0, economy.GetStreakBonus(1));
            Assert.AreEqual(1, economy.GetStreakBonus(2));
            Assert.AreEqual(1, economy.GetStreakBonus(3));
            Assert.AreEqual(2, economy.GetStreakBonus(4));
            Assert.AreEqual(3, economy.GetStreakBonus(9));
        }

        [Test]
        public void LosingWithAnEmptyBoard_CostsHealth_AndStillPaysIncome()
        {
            GameContent content = SingleUnitContent(YiSang, startingGold: 20);
            RunSession run = StartInPrep(content);
            int enemies = run.CurrentEncounter.units.Count;

            Assert.AreEqual(ActionResult.Ok, run.StartCombat());
            Assert.AreEqual(RunPhase.Combat, run.Phase);
            Assert.AreEqual(CombatOutcome.EnemyWin, run.Combat.Outcome);
            Assert.AreEqual(ActionResult.Ok, run.FinishCombat());

            EconomyConfig economy = content.Economy;
            int damage = economy.baseLossDamage + economy.lossDamagePerSurvivor * enemies;
            Assert.AreEqual(economy.startingHealth - damage, run.Player.Health);
            Assert.AreEqual(damage, run.LastResult.DamageTaken);
            // 기본 수입 5 + 이자 2(20골드). 첫 패배라 연패 보너스는 없다.
            Assert.AreEqual(20 + economy.baseIncome + 2, run.Player.Gold);
            Assert.AreEqual(RunPhase.MapSelect, run.Phase);
            Assert.AreEqual(2, run.Step);
        }

        [Test]
        public void HealthReachingZero_EndsTheRun()
        {
            GameContent content = SingleUnitContent(YiSang);
            content.Economy.startingHealth = 1;
            RunSession run = StartInPrep(content);
            run.StartCombat();
            run.FinishCombat();

            Assert.AreEqual(RunPhase.Defeat, run.Phase);
            Assert.IsTrue(run.IsOver);
            Assert.AreEqual(ActionResult.WrongPhase, run.Reroll());
        }

        [Test]
        public void FinishCombat_RefusesWhileTheFightIsRunning()
        {
            GameContent content = SingleUnitContent(YiSang);
            RunSession run = StartInPrep(content);
            BuyAny(run);
            run.Move(SlotRef.Bench(0), SlotRef.Board(Cell(run, 3, 3)));
            run.StartCombat();

            Assert.AreEqual(ActionResult.CombatNotFinished, run.FinishCombat());
            Assert.AreEqual(ActionResult.WrongPhase, run.BuyFromShop(0));
            run.Combat.RunToEnd();
            Assert.AreEqual(ActionResult.Ok, run.FinishCombat());
        }

        // 조작이 막히는 일 없이 런이 끝까지 가는지 보는, 단순한 자동 플레이어.
        private static void PlayOut(RunSession run, bool buyUnits)
        {
            int guard = 0;
            while (!run.IsOver)
            {
                Assert.Less(guard++, 2000, "런이 끝나지 않음");

                switch (run.Phase)
                {
                    case RunPhase.MapSelect:
                        Assert.AreEqual(ActionResult.Ok, run.ChooseNode(0));
                        break;

                    case RunPhase.Prep:
                        if (buyUnits) Shop(run);
                        Assert.AreEqual(ActionResult.Ok, run.StartCombat());
                        break;

                    case RunPhase.Combat:
                        run.Combat.RunToEnd();
                        Assert.AreEqual(ActionResult.Ok, run.FinishCombat());
                        break;

                    case RunPhase.Reward:
                        Assert.Greater(run.RewardOptions.Count, 0);
                        Assert.AreEqual(ActionResult.Ok, run.ChooseReward(0));
                        break;
                }
            }
        }

        // 살 수 있는 건 다 사고, 레벨만큼 앞줄부터 채우고, 남는 돈으로 경험치를 산다.
        private static void Shop(RunSession run)
        {
            for (int slot = 0; slot < run.Player.ShopSlotCount; slot++) run.BuyFromShop(slot);
            while (run.Player.Gold >= 14 && run.BuyXp() == ActionResult.Ok) { }
            while (run.Player.Gold >= 12 && run.Reroll() == ActionResult.Ok)
            {
                for (int slot = 0; slot < run.Player.ShopSlotCount; slot++) run.BuyFromShop(slot);
            }

            for (int bench = 0; bench < run.Player.BenchSize; bench++)
            {
                if (run.Player.GetBench(bench) == null) continue;

                for (int row = 3; row >= 0; row--)
                {
                    bool placed = false;
                    for (int column = 0; column < run.Board.Columns && !placed; column++)
                    {
                        int cell = Cell(run, column, row);
                        if (run.Player.GetBoard(cell) != null) continue;
                        ActionResult result = run.Move(SlotRef.Bench(bench), SlotRef.Board(cell));
                        if (result == ActionResult.Ok) placed = true;
                        else { row = -1; break; }
                    }
                    if (placed) break;
                }
            }
        }

        [Test]
        public void Run_WithoutBuyingAnything_EndsInDefeat()
        {
            var run = new RunSession(DefaultContent.Create(), 3u);
            PlayOut(run, buyUnits: false);
            Assert.AreEqual(RunPhase.Defeat, run.Phase);
        }

        [Test]
        public void Runs_AlwaysReachAnEnding_AndSomeAreWon()
        {
            int victories = 0;
            int defeats = 0;
            for (uint seed = 1; seed <= 40; seed++)
            {
                var run = new RunSession(DefaultContent.Create(), seed);
                PlayOut(run, buyUnits: true);
                if (run.Phase == RunPhase.Victory) victories++;
                else defeats++;

                Assert.LessOrEqual(run.Player.BoardCount, run.Player.Level);
            }

            TestContext.WriteLine("승리 " + victories + ", 패배 " + defeats);
            Assert.AreEqual(40, victories + defeats);
        }

        [Test]
        public void SameSeedAndSameActions_GiveTheSameRun()
        {
            var a = new RunSession(DefaultContent.Create(), 77u);
            var b = new RunSession(DefaultContent.Create(), 77u);
            PlayOut(a, buyUnits: true);
            PlayOut(b, buyUnits: true);

            Assert.AreEqual(a.Phase, b.Phase);
            Assert.AreEqual(a.Floor, b.Floor);
            Assert.AreEqual(a.Step, b.Step);
            Assert.AreEqual(a.Player.Health, b.Player.Health);
            Assert.AreEqual(a.Player.Gold, b.Player.Gold);
            Assert.AreEqual(a.Combat.ComputeChecksum(), b.Combat.ComputeChecksum());
        }
    }
}
