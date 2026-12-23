using System;

namespace LCBChess.Core
{
    /// <summary>
    /// 시드가 같으면 어느 기기에서나 같은 수열을 내는 난수 생성기(PCG32).
    /// 전투와 상점처럼 재현되어야 하는 로직은 UnityEngine.Random이나 System.Random 대신 이것을 쓴다.
    /// </summary>
    public sealed class DeterministicRng
    {
        private const ulong Multiplier = 6364136223846793005UL;
        private const ulong Increment = 1442695040888963407UL;

        private ulong _state;

        public DeterministicRng(uint seed)
        {
            _state = 0;
            NextUInt();
            _state += seed;
            NextUInt();
        }

        /// <summary>저장하고 불러올 때 쓰는 내부 상태.</summary>
        public ulong State
        {
            get => _state;
            set => _state = value;
        }

        public uint NextUInt()
        {
            ulong old = _state;
            _state = unchecked(old * Multiplier + Increment);
            uint xorShifted = (uint)(((old >> 18) ^ old) >> 27);
            int rotation = (int)(old >> 59);
            return (xorShifted >> rotation) | (xorShifted << ((-rotation) & 31));
        }

        /// <summary>0 이상 maxExclusive 미만의 정수.</summary>
        public int NextInt(int maxExclusive)
        {
            if (maxExclusive <= 0) throw new ArgumentOutOfRangeException(nameof(maxExclusive));
            return (int)(((ulong)NextUInt() * (ulong)maxExclusive) >> 32);
        }

        /// <summary>minInclusive 이상 maxExclusive 미만의 정수.</summary>
        public int NextInt(int minInclusive, int maxExclusive)
        {
            if (maxExclusive <= minInclusive) throw new ArgumentOutOfRangeException(nameof(maxExclusive));
            return minInclusive + NextInt(maxExclusive - minInclusive);
        }

        /// <summary>percent% 확률로 true. 0 이하면 항상 false, 100 이상이면 항상 true.</summary>
        public bool RollPercent(int percent)
        {
            if (percent <= 0) return false;
            if (percent >= 100) return true;
            return NextInt(100) < percent;
        }
    }
}
