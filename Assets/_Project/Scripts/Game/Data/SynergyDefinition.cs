using LCBChess.Core.Data;
using UnityEngine;

namespace LCBChess.Game
{
    /// <summary>시너지(소속 또는 키워드) 하나.</summary>
    [CreateAssetMenu(menuName = "LCB Chess/Synergy Definition", fileName = "Synergy_New")]
    public sealed class SynergyDefinition : ScriptableObject
    {
        public SynergyData data = new SynergyData();

        [Header("표시")]
        public Color color = Color.white;
        public Sprite icon;
    }
}
