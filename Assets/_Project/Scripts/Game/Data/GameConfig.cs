using LCBChess.Core.Data;
using UnityEngine;

namespace LCBChess.Game
{
    /// <summary>전투 규칙, 경제, 런 구성 수치. 인스펙터에서 고친다.</summary>
    [CreateAssetMenu(menuName = "LCB Chess/Game Config", fileName = "GameConfig")]
    public sealed class GameConfig : ScriptableObject
    {
        public CombatRules rules = new CombatRules();
        public EconomyConfig economy = new EconomyConfig();
        public RunConfig run = new RunConfig();
    }
}
