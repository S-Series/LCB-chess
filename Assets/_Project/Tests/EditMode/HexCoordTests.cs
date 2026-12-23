using System.Linq;
using LCBChess.Core;
using NUnit.Framework;

namespace LCBChess.Tests
{
    public sealed class HexCoordTests
    {
        [Test]
        public void Distance_MatchesCubeDistance()
        {
            Assert.AreEqual(0, HexCoord.Distance(HexCoord.Zero, HexCoord.Zero));
            Assert.AreEqual(3, HexCoord.Distance(HexCoord.Zero, new HexCoord(3, -3)));
            Assert.AreEqual(4, HexCoord.Distance(new HexCoord(-1, -1), new HexCoord(1, 1)));
            for (int direction = 0; direction < HexCoord.DirectionCount; direction++)
            {
                Assert.AreEqual(1, HexCoord.Distance(HexCoord.Zero, HexCoord.Zero.Neighbor(direction)));
            }
        }

        [Test]
        public void Offset_RoundTrips()
        {
            for (int row = -3; row < 9; row++)
            {
                for (int column = -3; column < 9; column++)
                {
                    HexCoord hex = HexCoord.FromOffset(column, row);
                    Assert.AreEqual(column, hex.OffsetColumn);
                    Assert.AreEqual(row, hex.OffsetRow);
                }
            }
        }

        [Test]
        public void OffsetNeighbors_InSameRow_AreAdjacent()
        {
            for (int row = 0; row < 8; row++)
            {
                Assert.AreEqual(1, HexCoord.Distance(HexCoord.FromOffset(2, row), HexCoord.FromOffset(3, row)));
                Assert.AreEqual(1, HexCoord.Distance(HexCoord.FromOffset(2, row), HexCoord.FromOffset(2, row + 1)));
            }
        }

        [Test]
        public void Ring_And_Range_HaveExpectedSizes()
        {
            var center = new HexCoord(2, -1);
            Assert.AreEqual(1, center.Ring(0).Count());
            Assert.AreEqual(12, center.Ring(2).Distinct().Count());
            Assert.IsTrue(center.Ring(2).All(hex => HexCoord.Distance(center, hex) == 2));
            Assert.AreEqual(19, center.Range(2).Distinct().Count());
        }

        [Test]
        public void Round_PicksNearestHex()
        {
            Assert.AreEqual(new HexCoord(1, 2), HexCoord.Round(1.2, 1.9));
            Assert.AreEqual(new HexCoord(-1, 0), HexCoord.Round(-0.9, 0.1));
        }

        [Test]
        public void Board_ContainsAndMirror()
        {
            var board = new HexBoard(7, 8);
            Assert.AreEqual(56, board.AllCells().Distinct().Count());
            Assert.IsTrue(board.AllCells().All(board.Contains));
            Assert.IsFalse(board.Contains(HexCoord.FromOffset(7, 0)));
            Assert.IsFalse(board.Contains(HexCoord.FromOffset(0, -1)));
            Assert.AreEqual(HexCoord.FromOffset(6, 7), board.Mirror(HexCoord.FromOffset(0, 0)));
            foreach (HexCoord hex in board.AllCells())
            {
                Assert.AreEqual(hex, board.CellAt(board.IndexOf(hex)));
                Assert.AreNotEqual(board.IsPlayerSide(hex), board.IsPlayerSide(board.Mirror(hex)));
            }
        }
    }
}
