using System;
using System.Collections.Generic;

namespace LCBChess.Core
{
    /// <summary>
    /// 열과 행으로 크기를 정하는 직사각형 헥스 보드. 아래쪽 절반이 플레이어, 위쪽 절반이 적 진영이다.
    /// </summary>
    public sealed class HexBoard
    {
        public int Columns { get; }
        public int Rows { get; }
        public int CellCount => Columns * Rows;

        public HexBoard(int columns, int rows)
        {
            if (columns <= 0) throw new ArgumentOutOfRangeException(nameof(columns));
            if (rows <= 0) throw new ArgumentOutOfRangeException(nameof(rows));
            Columns = columns;
            Rows = rows;
        }

        public bool Contains(HexCoord hex)
        {
            int column = hex.OffsetColumn;
            int row = hex.OffsetRow;
            return column >= 0 && column < Columns && row >= 0 && row < Rows;
        }

        /// <summary>칸마다 고유한 0 이상의 번호. 배열 인덱스로 쓴다.</summary>
        public int IndexOf(HexCoord hex)
        {
            return hex.OffsetRow * Columns + hex.OffsetColumn;
        }

        public HexCoord CellAt(int index)
        {
            return HexCoord.FromOffset(index % Columns, index / Columns);
        }

        public IEnumerable<HexCoord> AllCells()
        {
            for (int row = 0; row < Rows; row++)
            {
                for (int column = 0; column < Columns; column++)
                {
                    yield return HexCoord.FromOffset(column, row);
                }
            }
        }

        public bool IsPlayerSide(HexCoord hex)
        {
            return Contains(hex) && hex.OffsetRow < Rows / 2;
        }

        /// <summary>보드를 180도 돌린 위치. 상대 플레이어의 배치를 적 진영으로 옮길 때 쓴다.</summary>
        public HexCoord Mirror(HexCoord hex)
        {
            return HexCoord.FromOffset(Columns - 1 - hex.OffsetColumn, Rows - 1 - hex.OffsetRow);
        }
    }
}
