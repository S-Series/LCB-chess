using UnityEngine;

namespace LCBChess.Game.View
{
    /// <summary>
    /// 아트가 들어오기 전까지 쓰는 흰색 도형 스프라이트. 실행 중에 한 번 만들어 두고 색만 바꿔 쓴다.
    /// </summary>
    public static class ShapeSprites
    {
        private const int Size = 128;
        private const float PixelsPerUnit = 128f;

        private static Sprite _circle;
        private static Sprite _square;
        private static Sprite _hex;
        private static float _hexVerticalScale;

        /// <summary>지름 1짜리 원.</summary>
        public static Sprite Circle
        {
            get
            {
                if (_circle == null) _circle = Create((x, y) => Mathf.Clamp01((0.5f - Mathf.Sqrt(x * x + y * y)) * Size * 0.5f + 0.5f));
                return _circle;
            }
        }

        /// <summary>한 변 1짜리 정사각형.</summary>
        public static Sprite Square
        {
            get
            {
                if (_square == null) _square = Create((x, y) => 1f);
                return _square;
            }
        }

        /// <summary>
        /// 꼭짓점이 위를 향한 육각형. 중심에서 꼭짓점까지가 0.5이고, verticalScale만큼 위아래로 눌려 있다.
        /// 크기가 hexSize인 칸에 쓰려면 2 * hexSize배로 키운다.
        /// </summary>
        public static Sprite Hex(float verticalScale)
        {
            if (_hex != null && Mathf.Approximately(_hexVerticalScale, verticalScale)) return _hex;

            _hexVerticalScale = verticalScale;
            _hex = Create((x, y) =>
            {
                float ax = Mathf.Abs(x);
                float ay = Mathf.Abs(y) / verticalScale;
                // 꼭짓점이 위인 정육각형(외접원 반지름 0.5)의 안쪽 조건
                float edge = Mathf.Max(ax / 0.4330127f, (ax * 0.5f + ay * 0.8660254f) / 0.4330127f);
                return Mathf.Clamp01((1f - edge) * Size * 0.25f + 0.5f);
            });
            return _hex;
        }

        private static Sprite Create(System.Func<float, float, float> alphaAt)
        {
            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            texture.hideFlags = HideFlags.HideAndDontSave;

            var pixels = new Color32[Size * Size];
            for (int py = 0; py < Size; py++)
            {
                for (int px = 0; px < Size; px++)
                {
                    float x = (px + 0.5f) / Size - 0.5f;
                    float y = (py + 0.5f) / Size - 0.5f;
                    byte alpha = (byte)Mathf.RoundToInt(Mathf.Clamp01(alphaAt(x, y)) * 255f);
                    pixels[py * Size + px] = new Color32(255, 255, 255, alpha);
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);

            Sprite sprite = Sprite.Create(texture, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f), PixelsPerUnit);
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }
    }
}
