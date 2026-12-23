using System;
using System.Collections.Generic;

namespace LCBChess.Core.Data
{
    /// <summary>
    /// 한 판에 필요한 데이터 전부. 유니티 쪽은 ScriptableObject에서, 서버나 테스트는 코드에서 이걸 만들어 넘긴다.
    /// 목록의 순서가 상점 뽑기 결과에 영향을 주므로, 같은 판을 재현하려면 순서도 같아야 한다.
    /// </summary>
    public sealed class GameContent
    {
        private readonly Dictionary<string, UnitData> _unitsById = new Dictionary<string, UnitData>();
        private readonly Dictionary<string, SynergyData> _synergiesById = new Dictionary<string, SynergyData>();
        private readonly Dictionary<string, EncounterData> _encountersById = new Dictionary<string, EncounterData>();

        public CombatRules Rules { get; }
        public EconomyConfig Economy { get; }
        public RunConfig Run { get; }
        public IReadOnlyList<UnitData> Units { get; }
        public IReadOnlyList<SynergyData> Synergies { get; }
        public IReadOnlyList<EncounterData> Encounters { get; }

        public GameContent(CombatRules rules, EconomyConfig economy, RunConfig run,
            IReadOnlyList<UnitData> units, IReadOnlyList<SynergyData> synergies, IReadOnlyList<EncounterData> encounters)
        {
            Rules = rules ?? throw new ArgumentNullException(nameof(rules));
            Economy = economy ?? throw new ArgumentNullException(nameof(economy));
            Run = run ?? throw new ArgumentNullException(nameof(run));
            Units = units ?? throw new ArgumentNullException(nameof(units));
            Synergies = synergies ?? throw new ArgumentNullException(nameof(synergies));
            Encounters = encounters ?? throw new ArgumentNullException(nameof(encounters));

            for (int i = 0; i < units.Count; i++) _unitsById[units[i].id] = units[i];
            for (int i = 0; i < synergies.Count; i++) _synergiesById[synergies[i].id] = synergies[i];
            for (int i = 0; i < encounters.Count; i++) _encountersById[encounters[i].id] = encounters[i];
        }

        public UnitData GetUnit(string id)
        {
            return id != null && _unitsById.TryGetValue(id, out UnitData unit) ? unit : null;
        }

        public SynergyData GetSynergy(string id)
        {
            return id != null && _synergiesById.TryGetValue(id, out SynergyData synergy) ? synergy : null;
        }

        public EncounterData GetEncounter(string id)
        {
            return id != null && _encountersById.TryGetValue(id, out EncounterData encounter) ? encounter : null;
        }

        public HexBoard CreateBoard()
        {
            return new HexBoard(Rules.boardColumns, Rules.boardRows);
        }

        /// <summary>
        /// 데이터에 빠지거나 어긋난 곳이 있는지 검사한다. 문제를 사람이 읽을 문장으로 돌려준다. 비어 있으면 정상.
        /// </summary>
        public List<string> Validate()
        {
            var problems = new List<string>();
            var seen = new HashSet<string>();
            HexBoard board = CreateBoard();

            if (Units.Count == 0) problems.Add("유닛이 하나도 없습니다.");

            for (int i = 0; i < Units.Count; i++)
            {
                UnitData unit = Units[i];
                if (string.IsNullOrEmpty(unit.id)) { problems.Add("유닛 " + i + "번에 id가 없습니다."); continue; }
                if (!seen.Add("u:" + unit.id)) problems.Add("유닛 id가 겹칩니다: " + unit.id);
                if (string.IsNullOrEmpty(unit.sinnerId)) problems.Add(unit.id + ": sinnerId가 없습니다.");
                if (unit.cost < 1 || unit.cost > EconomyConfig.MaxCost) problems.Add(unit.id + ": cost는 1부터 " + EconomyConfig.MaxCost + "까지입니다.");
                for (int s = 0; s < unit.synergyIds.Count; s++)
                {
                    if (GetSynergy(unit.synergyIds[s]) == null) problems.Add(unit.id + ": 없는 시너지 " + unit.synergyIds[s]);
                }
            }

            for (int i = 0; i < Synergies.Count; i++)
            {
                SynergyData synergy = Synergies[i];
                if (string.IsNullOrEmpty(synergy.id)) { problems.Add("시너지 " + i + "번에 id가 없습니다."); continue; }
                if (!seen.Add("s:" + synergy.id)) problems.Add("시너지 id가 겹칩니다: " + synergy.id);
                for (int t = 1; t < synergy.tiers.Count; t++)
                {
                    if (synergy.tiers[t].requiredCount <= synergy.tiers[t - 1].requiredCount)
                        problems.Add(synergy.id + ": 단계는 필요 수가 적은 것부터 순서대로여야 합니다.");
                }
            }

            for (int i = 0; i < Encounters.Count; i++)
            {
                EncounterData encounter = Encounters[i];
                if (string.IsNullOrEmpty(encounter.id)) { problems.Add("적 편성 " + i + "번에 id가 없습니다."); continue; }
                if (!seen.Add("e:" + encounter.id)) problems.Add("적 편성 id가 겹칩니다: " + encounter.id);
                if (encounter.units.Count == 0) problems.Add(encounter.id + ": 유닛이 없습니다.");

                var cells = new HashSet<int>();
                for (int u = 0; u < encounter.units.Count; u++)
                {
                    EncounterUnit entry = encounter.units[u];
                    if (GetUnit(entry.unitId) == null) problems.Add(encounter.id + ": 없는 유닛 " + entry.unitId);
                    HexCoord hex = HexCoord.FromOffset(entry.column, entry.row);
                    if (!board.Contains(hex) || board.IsPlayerSide(hex)) problems.Add(encounter.id + ": (" + entry.column + ", " + entry.row + ")는 적 진영 칸이 아닙니다.");
                    else if (!cells.Add(board.IndexOf(hex))) problems.Add(encounter.id + ": (" + entry.column + ", " + entry.row + ") 칸이 겹칩니다.");
                }
            }

            for (int floor = 1; floor <= Run.floors; floor++)
            {
                if (FindEncounters(floor, 0, NodeKind.Boss).Count == 0) problems.Add(floor + "층에 보스 편성이 없습니다.");
                for (int step = 1; step <= Run.fightsPerFloor; step++)
                {
                    if (FindEncounters(floor, step, NodeKind.Normal).Count == 0) problems.Add(floor + "층 " + step + "번째 전투의 일반 편성이 없습니다.");
                }
            }

            if (Economy.shopOdds.Count == 0) problems.Add("상점 확률표가 비어 있습니다.");
            if (Economy.xpToNextLevel.Length < Economy.maxLevel - 1) problems.Add("xpToNextLevel의 칸이 maxLevel보다 모자랍니다.");

            return problems;
        }

        /// <summary>조건에 맞는 적 편성. 보스는 step을 보지 않는다. 결과 순서는 Encounters의 순서다.</summary>
        public List<EncounterData> FindEncounters(int floor, int step, NodeKind kind)
        {
            var result = new List<EncounterData>();
            for (int i = 0; i < Encounters.Count; i++)
            {
                EncounterData encounter = Encounters[i];
                if (encounter.kind != kind || encounter.floor != floor) continue;
                if (kind != NodeKind.Boss && encounter.step != step) continue;
                result.Add(encounter);
            }
            return result;
        }
    }
}
