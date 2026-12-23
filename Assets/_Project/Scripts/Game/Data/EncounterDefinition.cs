using LCBChess.Core.Data;
using UnityEngine;

namespace LCBChess.Game
{
    /// <summary>손으로 짠 적 편성 하나. 어느 층의 몇 번째 전투에 나오는지와 유닛 배치를 담는다.</summary>
    [CreateAssetMenu(menuName = "LCB Chess/Encounter Definition", fileName = "Encounter_New")]
    public sealed class EncounterDefinition : ScriptableObject
    {
        public EncounterData data = new EncounterData();
    }
}
