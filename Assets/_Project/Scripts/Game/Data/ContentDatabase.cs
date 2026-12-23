using System.Collections.Generic;
using LCBChess.Core.Data;
using UnityEngine;

namespace LCBChess.Game
{
    /// <summary>
    /// 게임에 들어가는 데이터 에셋의 목록. GameFlowController에 이것 하나를 연결한다.
    /// 목록의 순서가 상점 뽑기 결과에 영향을 주므로, 재현이 필요하면 순서를 바꾸지 않는다.
    /// </summary>
    [CreateAssetMenu(menuName = "LCB Chess/Content Database", fileName = "ContentDatabase")]
    public sealed class ContentDatabase : ScriptableObject
    {
        public GameConfig config;
        public List<UnitDefinition> units = new List<UnitDefinition>();
        public List<SynergyDefinition> synergies = new List<SynergyDefinition>();
        public List<EncounterDefinition> encounters = new List<EncounterDefinition>();

        /// <summary>게임 규칙 쪽(Core)이 쓰는 형태로 바꾼다.</summary>
        public GameContent BuildContent()
        {
            var unitData = new List<UnitData>();
            for (int i = 0; i < units.Count; i++)
            {
                if (units[i] != null) unitData.Add(units[i].data);
            }

            var synergyData = new List<SynergyData>();
            for (int i = 0; i < synergies.Count; i++)
            {
                if (synergies[i] != null) synergyData.Add(synergies[i].data);
            }

            var encounterData = new List<EncounterData>();
            for (int i = 0; i < encounters.Count; i++)
            {
                if (encounters[i] != null) encounterData.Add(encounters[i].data);
            }

            CombatRules rules = config != null ? config.rules : new CombatRules();
            EconomyConfig economy = config != null ? config.economy : DefaultContent.CreateEconomy();
            RunConfig run = config != null ? config.run : new RunConfig();
            return new GameContent(rules, economy, run, unitData, synergyData, encounterData);
        }

        public UnitDefinition FindUnit(string id)
        {
            for (int i = 0; i < units.Count; i++)
            {
                if (units[i] != null && units[i].data.id == id) return units[i];
            }
            return null;
        }

        public SynergyDefinition FindSynergy(string id)
        {
            for (int i = 0; i < synergies.Count; i++)
            {
                if (synergies[i] != null && synergies[i].data.id == id) return synergies[i];
            }
            return null;
        }
    }
}
