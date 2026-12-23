using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;

namespace LCBChess.Game.UI
{
    /// <summary>코드로 uGUI 요소를 만드는 도우미. 프리팹과 아트가 들어오기 전까지 HUD를 이걸로 짠다.</summary>
    public static class UiFactory
    {
        /// <summary>모든 글자에 쓸 폰트. 비어 있으면 TextMeshPro 기본 폰트를 쓴다(한글이 안 나올 수 있다).</summary>
        public static TMP_FontAsset Font { get; private set; }

        /// <summary>
        /// Resources/Fonts에 있는 한글 폰트로 실행 중에 TextMeshPro 폰트를 만든다.
        /// 글자는 쓰이는 순간에 아틀라스에 올라가므로 한글 전체를 미리 구워 둘 필요가 없다.
        /// </summary>
        public static void LoadFont(string resourcePath)
        {
            if (Font != null) return;

            Font source = Resources.Load<Font>(resourcePath);
            if (source == null)
            {
                Debug.LogWarning("[LCB Chess] Resources/" + resourcePath + " 폰트를 찾지 못했습니다. 한글이 네모로 나올 수 있습니다.");
                return;
            }

            Font = TMP_FontAsset.CreateFontAsset(source, 48, 5, GlyphRenderMode.SDFAA, 1024, 1024);
            if (Font == null) Debug.LogWarning("[LCB Chess] TextMeshPro 폰트를 만들지 못했습니다. Window > TextMeshPro > Import TMP Essential Resources를 실행했는지 확인하세요.");
        }

        public static RectTransform Rect(Transform parent, string name)
        {
            var gameObject = new GameObject(name, typeof(RectTransform));
            gameObject.transform.SetParent(parent, false);
            return (RectTransform)gameObject.transform;
        }

        public static Image Panel(Transform parent, string name, Color color, bool blocksPointer = true)
        {
            RectTransform rect = Rect(parent, name);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = blocksPointer;
            return image;
        }

        public static TextMeshProUGUI Text(Transform parent, string name, string text, float size, TextAlignmentOptions alignment, Color color)
        {
            RectTransform rect = Rect(parent, name);
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            if (Font != null) label.font = Font;
            label.fontSize = size;
            label.alignment = alignment;
            label.color = color;
            label.richText = true;
            label.raycastTarget = false;
            label.text = text;
            return label;
        }

        public static Button Button(Transform parent, string name, string text, float fontSize, Color background, UnityAction onClick, out TextMeshProUGUI label)
        {
            Image image = Panel(parent, name, background);
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;

            ColorBlock colors = button.colors;
            // 색조는 곱해지는 값이라 1을 넘길 수 없다. 평소를 살짝 어둡게 두고 올렸을 때 원래 색이 되게 한다.
            colors.normalColor = new Color(0.86f, 0.86f, 0.86f, 1f);
            colors.highlightedColor = Color.white;
            colors.selectedColor = new Color(0.86f, 0.86f, 0.86f, 1f);
            colors.pressedColor = new Color(0.65f, 0.65f, 0.65f, 1f);
            colors.disabledColor = new Color(0.45f, 0.45f, 0.45f, 0.6f);
            button.colors = colors;

            if (onClick != null) button.onClick.AddListener(onClick);

            label = Text(image.transform, "Label", text, fontSize, TextAlignmentOptions.Center, Color.white);
            Stretch(label.rectTransform, 8f);
            return button;
        }

        /// <summary>부모를 꽉 채운다. padding만큼 안쪽으로 들인다.</summary>
        public static void Stretch(RectTransform rect, float padding = 0f)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(padding, padding);
            rect.offsetMax = new Vector2(-padding, -padding);
        }

        /// <summary>앵커를 한 점에 두고 위치와 크기를 픽셀로 정한다.</summary>
        public static void Place(RectTransform rect, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
        {
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        /// <summary>앵커 영역을 비율로 정하고 가장자리 여백을 픽셀로 준다.</summary>
        public static void Anchor(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
        }
    }
}
