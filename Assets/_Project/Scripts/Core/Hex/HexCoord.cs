using System;
using System.Collections.Generic;

namespace LCBChess.Core
{
    /// <summary>
    /// 헥스 좌표. 축(axial) 좌표 Q, R을 저장하고 큐브 좌표의 S는 -Q-R로 계산한다.
    /// 뾰족한 꼭짓점이 위로 가는(pointy-top) 배치를 기준으로 한다.
    /// </summary>
    public readonly struct HexCoord : IEquatable<HexCoord>
    {
        public readonly int Q;
        public readonly int R;

        public int S => -Q - R;

        public HexCoord(int q, int r)
        {
            Q = q;
            R = r;
        }

        public static readonly HexCoord Zero = new HexCoord(0, 0);

        public const int DirectionCount = 6;

        // 동쪽부터 반시계 방향. 순서가 시뮬레이션의 동률 처리에 쓰이므로 바꾸면 전투 결과가 달라진다.
        private static readonly HexCoord[] Directions =
        {
            new HexCoord(1, 0),
            new HexCoord(1, -1),
            new HexCoord(0, -1),
            new HexCoord(-1, 0),
            new HexCoord(-1, 1),
            new HexCoord(0, 1),
        };

        public static HexCoord Direction(int index)
        {
            return Directions[((index % DirectionCount) + DirectionCount) % DirectionCount];
        }

        public HexCoord Neighbor(int direction)
        {
            return this + Direction(direction);
        }

        public int Length => (Math.Abs(Q) + Math.Abs(R) + Math.Abs(S)) / 2;

        public static int Distance(HexCoord a, HexCoord b)
        {
            return (a - b).Length;
        }

        public int DistanceTo(HexCoord other)
        {
            return Distance(this, other);
        }

        /// <summary>중심에서 정확히 radius만큼 떨어진 칸들.</summary>
        public IEnumerable<HexCoord> Ring(int radius)
        {
            if (radius < 0) throw new ArgumentOutOfRangeException(nameof(radius));
            if (radius == 0)
            {
                yield return this;
                yield break;
            }

            HexCoord current = this + Direction(4) * radius;
            for (int side = 0; side < DirectionCount; side++)
            {
                for (int step = 0; step < radius; step++)
                {
                    yield return current;
                    current = current.Neighbor(side);
                }
            }
        }

        /// <summary>중심을 포함해 radius 이내의 모든 칸.</summary>
        public IEnumerable<HexCoord> Range(int radius)
        {
            if (radius < 0) throw new ArgumentOutOfRangeException(nameof(radius));
            for (int dq = -radius; dq <= radius; dq++)
            {
                int rMin = Math.Max(-radius, -dq - radius);
                int rMax = Math.Min(radius, -dq + radius);
                for (int dr = rMin; dr <= rMax; dr++)
                {
                    yield return new HexCoord(Q + dq, R + dr);
                }
            }
        }

        /// <summary>소수 축 좌표를 가장 가까운 칸으로 반올림한다. 화면 좌표를 칸으로 바꿀 때 쓴다.</summary>
        public static HexCoord Round(double q, double r)
        {
            double s = -q - r;
            double rq = Math.Round(q);
            double rr = Math.Round(r);
            double rs = Math.Round(s);

            double dq = Math.Abs(rq - q);
            double dr = Math.Abs(rr - r);
            double ds = Math.Abs(rs - s);

            if (dq > dr && dq > ds) rq = -rr - rs;
            else if (dr > ds) rr = -rq - rs;

            return new HexCoord((int)rq, (int)rr);
        }

        /// <summary>
        /// 오프셋 좌표(열, 행)를 헥스 좌표로 바꾼다. 홀수 행이 오른쪽으로 반 칸 밀리는 odd-r 방식이다.
        /// </summary>
        public static HexCoord FromOffset(int column, int row)
        {
            return new HexCoord(column - (row - (row & 1)) / 2, row);
        }

        public int OffsetColumn => Q + (R - (R & 1)) / 2;
        public int OffsetRow => R;

        public static HexCoord operator +(HexCoord a, HexCoord b) => new HexCoord(a.Q + b.Q, a.R + b.R);
        public static HexCoord operator -(HexCoord a, HexCoord b) => new HexCoord(a.Q - b.Q, a.R - b.R);
        public static HexCoord operator *(HexCoord a, int k) => new HexCoord(a.Q * k, a.R * k);
        public static bool operator ==(HexCoord a, HexCoord b) => a.Q == b.Q && a.R == b.R;
        public static bool operator !=(HexCoord a, HexCoord b) => !(a == b);

        public bool Equals(HexCoord other) => this == other;
        public override bool Equals(object obj) => obj is HexCoord other && this == other;
        public override int GetHashCode() => unchecked(Q * 397 ^ R);
        public override string ToString() => "(" + Q + ", " + R + ", " + S + ")";
    }
}
