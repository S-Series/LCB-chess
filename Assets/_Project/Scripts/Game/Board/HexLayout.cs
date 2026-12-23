using System;
using LCBChess.Core;
using UnityEngine;

namespace LCBChess.Game
{
    /// <summary>
    /// 헥스 좌표와 화면(월드) 좌표 사이의 변환. 뾰족한 꼭짓점이 위로 가는 배치다.
    /// verticalScale을 1보다 작게 두면 보드가 위아래로 눌려서 비스듬히 내려다보는 2.5D 느낌이 난다.
    /// 전투 로직은 이 클래스를 쓰지 않는다. 화면 표시와 입력에만 쓴다.
    /// </summary>
    [Serializable]
    public sealed class HexLayout
    {
        private const float Sqrt3 = 1.7320508f;

        [Min(0.01f), Tooltip("헥스 중심에서 꼭짓점까지의 거리(월드 단위).")] public float hexSize = 1f;
        [Range(0.3f, 1f), Tooltip("세로 압축 비율. 1이면 정육각형, 작을수록 바닥이 많이 기울어 보인다.")]
        public float verticalScale = 0.75f;
        public Vector2 origin;

        public Vector2 HexToLocal(HexCoord hex)
        {
            float x = hexSize * Sqrt3 * (hex.Q + hex.R * 0.5f);
            float y = hexSize * 1.5f * hex.R * verticalScale;
            return origin + new Vector2(x, y);
        }

        public HexCoord LocalToHex(Vector2 local)
        {
            Vector2 p = local - origin;
            double r = p.y / (hexSize * 1.5 * verticalScale);
            double q = p.x / (hexSize * Sqrt3) - r * 0.5;
            return HexCoord.Round(q, r);
        }

        /// <summary>헥스 중심 기준 꼭짓점 위치. index는 0부터 5.</summary>
        public Vector2 CornerOffset(int index)
        {
            float angle = Mathf.Deg2Rad * (60f * index - 30f);
            return new Vector2(hexSize * Mathf.Cos(angle), hexSize * Mathf.Sin(angle) * verticalScale);
        }
    }
}
