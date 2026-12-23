using System.Collections.Generic;
using LCBChess.Core;
using LCBChess.Core.Run;
using LCBChess.Game.View;
using UnityEngine;

namespace LCBChess.Game
{
    /// <summary>
    /// 보드와 벤치를 씬에 놓는 컴포넌트. 칸의 월드 위치를 알려 주고, 월드 위치가 어느 칸인지 찾아 준다.
    /// 아트가 없는 동안에는 칸을 도형 스프라이트로 그린다. 실제 바닥 그림은 이 오브젝트 아래에 따로 깔면 된다.
    /// </summary>
    public sealed class BoardView : MonoBehaviour
    {
        [SerializeField] private HexLayout layout = new HexLayout();
        [SerializeField, Min(1), Tooltip("씬 뷰 미리보기용. 실행 중에는 게임 설정의 값을 쓴다.")] private int previewColumns = 7;
        [SerializeField, Min(2)] private int previewRows = 8;
        [SerializeField] private Color playerSideColor = new Color(0.22f, 0.36f, 0.5f, 1f);
        [SerializeField] private Color enemySideColor = new Color(0.45f, 0.25f, 0.27f, 1f);
        [SerializeField] private Color benchColor = new Color(0.25f, 0.27f, 0.32f, 1f);
        [SerializeField, Tooltip("칸을 도형으로 그린다. 바닥 아트를 깔았으면 끈다.")] private bool drawPlaceholderCells = true;
        [SerializeField, Min(0.1f)] private float benchSpacing = 1.45f;
        [SerializeField, Tooltip("보드 맨 아랫줄 중심에서 벤치까지의 거리.")] private float benchGap = 1.5f;

        private readonly List<GameObject> _spawned = new List<GameObject>();
        private HexBoard _board;
        private int _benchSize;
        private float _benchY;

        public HexLayout Layout => layout;
        public HexBoard Board => _board;
        public int BenchSize => _benchSize;

        /// <summary>실행 중에 보드 크기와 벤치 칸 수를 정하고 칸을 그린다.</summary>
        public void Configure(HexBoard board, int benchSize)
        {
            _board = board;
            _benchSize = benchSize;
            CenterLayout(board);

            _benchY = float.MaxValue;
            foreach (HexCoord hex in board.AllCells()) _benchY = Mathf.Min(_benchY, layout.HexToLocal(hex).y);
            _benchY -= benchGap;

            RebuildCells();
        }

        public Vector3 HexToWorld(HexCoord hex)
        {
            return transform.TransformPoint(layout.HexToLocal(hex));
        }

        public HexCoord WorldToHex(Vector3 world)
        {
            return layout.LocalToHex(transform.InverseTransformPoint(world));
        }

        public Vector3 BenchToWorld(int index)
        {
            float x = (index - (_benchSize - 1) * 0.5f) * benchSpacing;
            return transform.TransformPoint(new Vector3(x, _benchY, 0f));
        }

        public Vector3 SlotToWorld(SlotRef slot)
        {
            return slot.OnBoard ? HexToWorld(_board.CellAt(slot.Index)) : BenchToWorld(slot.Index);
        }

        /// <summary>월드 위치에 있는 칸. 보드 칸이면 보드, 벤치 칸 근처면 벤치. 아무 칸도 아니면 false.</summary>
        public bool TryGetSlotAt(Vector3 world, out SlotRef slot)
        {
            slot = default;
            if (_board == null) return false;

            HexCoord hex = WorldToHex(world);
            if (_board.Contains(hex))
            {
                slot = SlotRef.Board(_board.IndexOf(hex));
                return true;
            }

            Vector3 local = transform.InverseTransformPoint(world);
            if (Mathf.Abs(local.y - _benchY) > benchSpacing * 0.5f) return false;

            int index = Mathf.RoundToInt(local.x / benchSpacing + (_benchSize - 1) * 0.5f);
            if (index < 0 || index >= _benchSize) return false;

            slot = SlotRef.Bench(index);
            return true;
        }

        // 보드 한가운데가 이 오브젝트의 위치에 오도록 origin을 맞춘다.
        private void CenterLayout(HexBoard board)
        {
            layout.origin = Vector2.zero;
            Vector2 min = new Vector2(float.MaxValue, float.MaxValue);
            Vector2 max = new Vector2(float.MinValue, float.MinValue);
            foreach (HexCoord hex in board.AllCells())
            {
                Vector2 p = layout.HexToLocal(hex);
                min = Vector2.Min(min, p);
                max = Vector2.Max(max, p);
            }
            layout.origin = -(min + max) * 0.5f;
        }

        private void RebuildCells()
        {
            for (int i = 0; i < _spawned.Count; i++)
            {
                if (_spawned[i] != null) Destroy(_spawned[i]);
            }
            _spawned.Clear();
            if (!drawPlaceholderCells) return;

            Sprite hexSprite = ShapeSprites.Hex(layout.verticalScale);
            float hexScale = layout.hexSize * 2f * 0.94f;
            foreach (HexCoord hex in _board.AllCells())
            {
                Color color = _board.IsPlayerSide(hex) ? playerSideColor : enemySideColor;
                SpawnCell("Cell " + hex.OffsetColumn + "," + hex.OffsetRow, hexSprite, layout.HexToLocal(hex), new Vector3(hexScale, hexScale, 1f), color);
            }

            float benchScale = benchSpacing * 0.9f;
            for (int i = 0; i < _benchSize; i++)
            {
                Vector3 local = transform.InverseTransformPoint(BenchToWorld(i));
                SpawnCell("Bench " + i, ShapeSprites.Square, local, new Vector3(benchScale, benchScale * 0.8f, 1f), benchColor);
            }
        }

        private void SpawnCell(string cellName, Sprite sprite, Vector3 localPosition, Vector3 scale, Color color)
        {
            var cell = new GameObject(cellName);
            cell.transform.SetParent(transform, false);
            cell.transform.localPosition = localPosition;
            cell.transform.localScale = scale;

            var renderer = cell.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.color = color;
            renderer.sortingOrder = -10;
            _spawned.Add(cell);
        }

        private void OnDrawGizmos()
        {
            if (Application.isPlaying) return;

            var board = new HexBoard(previewColumns, previewRows);
            CenterLayout(board);
            foreach (HexCoord hex in board.AllCells())
            {
                Gizmos.color = board.IsPlayerSide(hex) ? playerSideColor : enemySideColor;
                Vector2 center = layout.HexToLocal(hex);
                for (int i = 0; i < HexCoord.DirectionCount; i++)
                {
                    Vector3 a = transform.TransformPoint(center + layout.CornerOffset(i));
                    Vector3 b = transform.TransformPoint(center + layout.CornerOffset(i + 1));
                    Gizmos.DrawLine(a, b);
                }
            }
        }
    }
}
