using System;
using LCBChess.Core.Combat;

namespace LCBChess.Core.Run
{
    /// <summary>플레이어가 가진 유닛 한 기.</summary>
    public sealed class UnitInstance
    {
        public int InstanceId { get; }
        public string UnitId { get; }
        public int Star { get; internal set; }

        internal UnitInstance(int instanceId, string unitId, int star)
        {
            InstanceId = instanceId;
            UnitId = unitId;
            Star = star;
        }
    }

    /// <summary>유닛이 놓이는 자리. 벤치의 몇 번 칸이거나 보드의 몇 번 칸(HexBoard.IndexOf)이다.</summary>
    public readonly struct SlotRef : IEquatable<SlotRef>
    {
        public readonly bool OnBoard;
        public readonly int Index;

        private SlotRef(bool onBoard, int index)
        {
            OnBoard = onBoard;
            Index = index;
        }

        public static SlotRef Bench(int index) => new SlotRef(false, index);
        public static SlotRef Board(int cellIndex) => new SlotRef(true, cellIndex);

        public bool Equals(SlotRef other) => OnBoard == other.OnBoard && Index == other.Index;
        public override bool Equals(object obj) => obj is SlotRef other && Equals(other);
        public override int GetHashCode() => Index * 2 + (OnBoard ? 1 : 0);
        public override string ToString() => (OnBoard ? "Board " : "Bench ") + Index;
    }

    /// <summary>플레이어 한 명의 상태. 값은 RunSession을 통해서만 바뀐다.</summary>
    public sealed class PlayerState
    {
        public int Health { get; internal set; }
        public int Gold { get; internal set; }
        public int Level { get; internal set; }
        public int Xp { get; internal set; }
        public int WinStreak { get; internal set; }
        public int LossStreak { get; internal set; }

        private readonly UnitInstance[] _bench;
        private readonly UnitInstance[] _board;
        private readonly string[] _shop;

        internal PlayerState(int benchSize, int boardCells, int shopSlots)
        {
            _bench = new UnitInstance[benchSize];
            _board = new UnitInstance[boardCells];
            _shop = new string[shopSlots];
        }

        public int BenchSize => _bench.Length;
        public int BoardCellCount => _board.Length;
        public int ShopSlotCount => _shop.Length;

        public UnitInstance GetBench(int index) => index >= 0 && index < _bench.Length ? _bench[index] : null;
        public UnitInstance GetBoard(int cellIndex) => cellIndex >= 0 && cellIndex < _board.Length ? _board[cellIndex] : null;
        /// <summary>상점 칸에 나온 유닛의 ID. 이미 샀거나 비어 있으면 null.</summary>
        public string GetShop(int slot) => slot >= 0 && slot < _shop.Length ? _shop[slot] : null;

        public UnitInstance Get(SlotRef slot) => slot.OnBoard ? GetBoard(slot.Index) : GetBench(slot.Index);

        internal void Set(SlotRef slot, UnitInstance unit)
        {
            if (slot.OnBoard) _board[slot.Index] = unit;
            else _bench[slot.Index] = unit;
        }

        internal void SetShop(int slot, string unitId) => _shop[slot] = unitId;

        public int BoardCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < _board.Length; i++)
                {
                    if (_board[i] != null) count++;
                }
                return count;
            }
        }

        public int BenchCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < _bench.Length; i++)
                {
                    if (_bench[i] != null) count++;
                }
                return count;
            }
        }

        public int FirstFreeBench()
        {
            for (int i = 0; i < _bench.Length; i++)
            {
                if (_bench[i] == null) return i;
            }
            return -1;
        }
    }

    public enum RunPhase
    {
        /// <summary>다음 전투 노드를 고른다.</summary>
        MapSelect,
        /// <summary>준비. 상점에서 사고 보드에 배치한다.</summary>
        Prep,
        /// <summary>전투. 시뮬레이션이 돌고 플레이어는 구경한다.</summary>
        Combat,
        /// <summary>보스를 잡고 보상을 고른다.</summary>
        Reward,
        Victory,
        Defeat,
    }

    /// <summary>플레이어 조작의 결과. 실패도 예외가 아니라 값으로 돌려준다.</summary>
    public enum ActionResult
    {
        Ok,
        WrongPhase,
        InvalidTarget,
        NothingThere,
        NotEnoughGold,
        BenchFull,
        BoardFull,
        /// <summary>같은 수감자의 인격이 이미 보드에 있다.</summary>
        DuplicateSinner,
        MaxLevel,
        CombatNotFinished,
    }

    public enum RewardKind
    {
        Gold,
        Unit,
        Xp,
    }

    public sealed class RewardOption
    {
        public RewardKind Kind { get; }
        public int Amount { get; }
        public string UnitId { get; }

        internal RewardOption(RewardKind kind, int amount, string unitId)
        {
            Kind = kind;
            Amount = amount;
            UnitId = unitId;
        }
    }

    public sealed class MapNode
    {
        public Data.NodeKind Kind { get; }
        public string EncounterId { get; }

        internal MapNode(Data.NodeKind kind, string encounterId)
        {
            Kind = kind;
            EncounterId = encounterId;
        }
    }

    /// <summary>직전 전투의 정산 내역. 화면에 보여 주는 용도다.</summary>
    public sealed class RoundResult
    {
        public CombatOutcome Outcome { get; internal set; }
        public bool Won => Outcome == CombatOutcome.PlayerWin;
        public bool WasBoss { get; internal set; }
        public int EnemySurvivors { get; internal set; }
        public int DamageTaken { get; internal set; }
        public int BaseIncome { get; internal set; }
        public int Interest { get; internal set; }
        public int StreakBonus { get; internal set; }
        public int WinBonus { get; internal set; }
        public int TotalIncome => BaseIncome + Interest + StreakBonus + WinBonus;
    }
}
