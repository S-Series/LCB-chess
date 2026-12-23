using LCBChess.Core.Data;
using UnityEngine;

namespace LCBChess.Game
{
    /// <summary>유닛(인격) 하나. data가 게임 규칙에 쓰이는 수치이고, 나머지는 화면 표시용이다.</summary>
    [CreateAssetMenu(menuName = "LCB Chess/Unit Definition", fileName = "Unit_New")]
    public sealed class UnitDefinition : ScriptableObject
    {
        public UnitData data = new UnitData();

        [Header("표시")]
        [Tooltip("아트가 없을 때 유닛을 그리는 색.")] public Color color = Color.white;
        public Sprite icon;
        [Tooltip("보드에 세울 프리팹. PSB에서 만든 본 계층에 Animator와 Sorting Group을 붙인 것. 비워 두면 색깔 도형으로 그린다.")]
        public GameObject viewPrefab;
    }
}
