using TMPro;
using UnityEngine;

namespace LCBChess.Game.View
{
    /// <summary>
    /// 유닛 한 기의 화면 표시. 아트가 없으면 색깔 원으로 그리고, 프리팹이 있으면 그걸 세운다.
    /// 체력과 마나 막대는 월드에, 이름표는 HUD 캔버스에 그린다.
    /// 로직은 없다. 누가 어디에 있고 체력이 얼마인지는 바깥에서 넣어 준다.
    /// </summary>
    public sealed class UnitView : MonoBehaviour
    {
        private const float BarWidth = 1.1f;
        private const float BarHeight = 0.13f;
        private static readonly Vector3 LabelOffset = new Vector3(0f, -0.78f, 0f);

        private SpriteRenderer _ring;
        private SpriteRenderer _body;
        private Transform _visualRoot;
        private Transform _healthFill;
        private Transform _manaFill;
        private GameObject _bars;
        private TextMeshProUGUI _label;
        private Camera _camera;
        private Color _bodyColor;
        private float _flash;
        private Vector3 _punch;

        public string UnitId { get; private set; }
        public int Star { get; private set; }
        public string BaseLabel { get; private set; }
        /// <summary>true면 TargetPosition을 향해 부드럽게 움직인다.</summary>
        public bool SmoothMove { get; set; }
        public Vector3 TargetPosition { get; set; }
        public float MoveSpeed { get; set; } = 6f;

        public void Build(string unitId, int star, string shortName, Color bodyColor, Color ringColor, GameObject viewPrefab, TextMeshProUGUI label, Camera worldCamera)
        {
            UnitId = unitId;
            Star = star;
            BaseLabel = shortName + " " + VisualDefaults.Stars(star);
            _bodyColor = bodyColor;
            _label = label;
            _camera = worldCamera;

            _visualRoot = new GameObject("Visual").transform;
            _visualRoot.SetParent(transform, false);

            _ring = CreateSprite("Ring", _visualRoot, ShapeSprites.Circle, ringColor, 0, new Vector3(1.12f, 1.12f, 1f), Vector3.zero);
            if (viewPrefab != null)
            {
                Instantiate(viewPrefab, _visualRoot);
                _ring.transform.localScale = new Vector3(1.2f, 0.5f, 1f);
                _ring.transform.localPosition = Vector3.zero;
            }
            else
            {
                float size = 0.82f + 0.1f * star;
                _ring.transform.localScale = new Vector3(size + 0.14f, size + 0.14f, 1f);
                _body = CreateSprite("Body", _visualRoot, ShapeSprites.Circle, bodyColor, 1, new Vector3(size, size, 1f), Vector3.zero);
            }

            _bars = new GameObject("Bars");
            _bars.transform.SetParent(transform, false);
            _bars.transform.localPosition = new Vector3(0f, 0.72f, 0f);
            CreateSprite("Health Back", _bars.transform, ShapeSprites.Square, new Color(0f, 0f, 0f, 0.75f), 20, new Vector3(BarWidth + 0.06f, BarHeight * 2f + 0.09f, 1f), new Vector3(0f, -BarHeight * 0.5f - 0.015f, 0f));
            _healthFill = CreateSprite("Health", _bars.transform, ShapeSprites.Square, new Color(0.35f, 0.85f, 0.4f), 21, new Vector3(BarWidth, BarHeight, 1f), Vector3.zero).transform;
            _manaFill = CreateSprite("Mana", _bars.transform, ShapeSprites.Square, new Color(0.35f, 0.6f, 1f), 21, new Vector3(BarWidth, BarHeight, 1f), new Vector3(0f, -BarHeight - 0.03f, 0f)).transform;

            SetHealth(1f);
            SetMana(0f);
            SetLabel(BaseLabel);
            TargetPosition = transform.position;
        }

        private static SpriteRenderer CreateSprite(string objectName, Transform parent, Sprite sprite, Color color, int order, Vector3 scale, Vector3 localPosition)
        {
            var child = new GameObject(objectName);
            child.transform.SetParent(parent, false);
            child.transform.localPosition = localPosition;
            child.transform.localScale = scale;
            var renderer = child.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.color = color;
            renderer.sortingOrder = order;
            return renderer;
        }

        public void SetBarsVisible(bool visible)
        {
            if (_bars != null) _bars.SetActive(visible);
        }

        public void SetHealth(float ratio)
        {
            SetFill(_healthFill, ratio, 0f);
        }

        public void SetMana(float ratio)
        {
            SetFill(_manaFill, ratio, -BarHeight - 0.03f);
        }

        // 막대를 왼쪽 끝에 붙인 채로 길이만 바꾼다.
        private static void SetFill(Transform fill, float ratio, float y)
        {
            if (fill == null) return;
            ratio = Mathf.Clamp01(ratio);
            fill.localScale = new Vector3(BarWidth * ratio, BarHeight, 1f);
            fill.localPosition = new Vector3(-BarWidth * (1f - ratio) * 0.5f, y, 0f);
        }

        public void SetLabel(string text)
        {
            if (_label != null && _label.text != text) _label.text = text;
        }

        /// <summary>그리는 순서를 통째로 올리거나 내린다. 끌고 있는 유닛을 맨 위에 그릴 때 쓴다.</summary>
        public void SetSortingBase(int order)
        {
            if (_ring != null) _ring.sortingOrder = order;
            if (_body != null) _body.sortingOrder = order + 1;
        }

        /// <summary>맞았을 때 잠깐 하얗게 번쩍인다.</summary>
        public void Flash()
        {
            _flash = 1f;
        }

        /// <summary>공격할 때 대상 쪽으로 살짝 튀어나갔다 돌아온다.</summary>
        public void Punch(Vector3 worldDirection)
        {
            _punch = worldDirection.normalized * 0.3f;
        }

        public void SetVisible(bool visible)
        {
            if (gameObject.activeSelf != visible) gameObject.SetActive(visible);
            if (_label != null && _label.gameObject.activeSelf != visible) _label.gameObject.SetActive(visible);
        }

        private void Update()
        {
            if (SmoothMove) transform.position = Vector3.MoveTowards(transform.position, TargetPosition, MoveSpeed * Time.deltaTime);

            if (_punch.sqrMagnitude > 0.0001f) _punch = Vector3.Lerp(_punch, Vector3.zero, 12f * Time.deltaTime);
            else _punch = Vector3.zero;
            if (_visualRoot != null) _visualRoot.localPosition = _punch;

            if (_flash > 0f)
            {
                _flash = Mathf.Max(0f, _flash - 6f * Time.deltaTime);
                if (_body != null) _body.color = Color.Lerp(_bodyColor, Color.white, _flash);
            }
        }

        private void LateUpdate()
        {
            // 화면을 덮는 캔버스에서는 위치가 곧 화면 픽셀 좌표다.
            if (_label == null || _camera == null) return;
            Vector3 screen = _camera.WorldToScreenPoint(transform.position + LabelOffset);
            screen.z = 0f;
            _label.rectTransform.position = screen;
        }

        private void OnDestroy()
        {
            if (_label != null) Destroy(_label.gameObject);
        }
    }
}
