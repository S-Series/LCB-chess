using System;
using System.Collections.Generic;

namespace LCBChess.Core.Data
{
    // 이 파일의 타입은 전부 "데이터"다. 유니티 인스펙터에서 그대로 편집할 수 있게
    // [Serializable] 클래스에 public 필드만 쓴다. 로직은 넣지 않는다.
    // enum 값은 에셋에 숫자로 저장되므로, 중간에 끼워 넣지 말고 항상 뒤에 추가한다.

    public enum AttackType
    {
        Slash = 0,
        Pierce = 1,
        Blunt = 2,
    }

    public enum Resistance
    {
        Normal = 0,
        /// <summary>취약. 피해를 더 받는다.</summary>
        Fatal = 1,
        /// <summary>내성. 피해를 덜 받는다.</summary>
        Ineffective = 2,
    }

    /// <summary>죄악 속성. 지금은 계산에 쓰지 않고 나중을 위해 칸만 둔다.</summary>
    public enum SinAffinity
    {
        None = 0,
        Wrath = 1,
        Lust = 2,
        Sloth = 3,
        Gluttony = 4,
        Gloom = 5,
        Pride = 6,
        Envy = 7,
    }

    public enum StatusId
    {
        /// <summary>화상. 일정 틱마다 중첩에 비례한 피해를 받고 1 줄어든다.</summary>
        Burn = 0,
        /// <summary>출혈. 공격할 때마다 중첩에 비례한 피해를 받고 1 줄어든다.</summary>
        Bleed = 1,
        /// <summary>진동. 쌓여 있다가 진동 폭발을 맞으면 중첩에 비례해 행동이 멈춘다.</summary>
        Tremor = 2,
        /// <summary>파열. 아직 효과 없음(중첩만 쌓인다).</summary>
        Rupture = 3,
        /// <summary>침잠. 아직 효과 없음(중첩만 쌓인다).</summary>
        Sinking = 4,
        /// <summary>호흡. 중첩당 치명타 확률이 오르고, 치명타가 터지면 1 줄어든다.</summary>
        Poise = 5,
        /// <summary>충전. 아직 효과 없음(중첩만 쌓인다).</summary>
        Charge = 6,
    }

    public static class StatusIds
    {
        public const int Count = 7;
    }

    public enum SynergyKind
    {
        Affiliation = 0,
        Keyword = 1,
    }

    /// <summary>효과가 "언제" 발동하는가.</summary>
    public enum EffectTrigger
    {
        /// <summary>스킬을 시전할 때. 스킬에 들어 있는 효과는 이 값과 상관없이 시전 시 발동한다.</summary>
        OnCast = 0,
        CombatStart = 1,
        /// <summary>기본 공격이 적중했을 때. CurrentTarget은 맞은 유닛.</summary>
        OnAttack = 2,
        /// <summary>기본 공격에 맞았을 때. CurrentTarget은 때린 유닛.</summary>
        OnHit = 3,
        /// <summary>적을 처치했을 때.</summary>
        OnKill = 4,
    }

    /// <summary>효과가 "누구에게" 들어가는가. 효과를 가진 유닛 기준이다.</summary>
    public enum EffectTarget
    {
        Self = 0,
        CurrentTarget = 1,
        AllAllies = 2,
        AllEnemies = 3,
        /// <summary>CurrentTarget과 그 주변 1칸의 적.</summary>
        EnemiesAroundTarget = 4,
        LowestHealthAlly = 5,
    }

    /// <summary>효과가 "무엇을" 하는가.</summary>
    public enum EffectAction
    {
        /// <summary>stat을 amount(고정값)와 percent(기본값 대비 %)만큼 바꾼다. 전투가 끝날 때까지 유지.</summary>
        ModifyStat = 0,
        /// <summary>status를 amount 중첩만큼 부여한다.</summary>
        ApplyStatus = 1,
        /// <summary>amount + 시전자 공격력의 percent% 피해를 attackType으로 준다.</summary>
        Damage = 2,
        /// <summary>amount + 대상 최대 체력의 percent%만큼 회복한다.</summary>
        Heal = 3,
        /// <summary>대상의 진동을 전부 터뜨려 중첩당 amount틱 동안 행동을 멈춘다.</summary>
        TremorBurst = 4,
        GainMana = 5,
    }

    public enum StatId
    {
        MaxHealth = 0,
        AttackDamage = 1,
        /// <summary>공격 속도 보정(%). +25면 공격 간격이 100/125로 줄어든다.</summary>
        AttackSpeedPercent = 2,
        CritChancePercent = 3,
        /// <summary>받는 피해 보정(%p). -10이면 10% 덜 받는다.</summary>
        DamageTakenPercent = 4,
    }

    /// <summary>
    /// 효과 하나. "언제 + 누구에게 + 무엇을"의 조합이다.
    /// 스킬과 시너지가 같은 틀을 쓰고, 나중에 아이템과 E.G.O 기프트도 이 틀에 얹는다.
    /// </summary>
    [Serializable]
    public sealed class EffectData
    {
        public EffectTrigger trigger;
        public EffectTarget target;
        public EffectAction action;
        public StatId stat;
        public StatusId status;
        public AttackType attackType;
        public SinAffinity sin;
        public int amount;
        public int percent;
        /// <summary>발동 확률(%). 100이면 항상 발동.</summary>
        public int chancePercent = 100;
    }

    [Serializable]
    public sealed class SkillData
    {
        public string displayName;
        public string description;
        public List<EffectData> effects = new List<EffectData>();
    }

    [Serializable]
    public sealed class UnitData
    {
        /// <summary>저장과 네트워크에 쓰는 고유 ID. 한번 정하면 바꾸지 않는다.</summary>
        public string id;
        public string displayName;
        /// <summary>수감자 ID. 같은 수감자의 인격은 보드에 동시에 올릴 수 없다.</summary>
        public string sinnerId;
        public int cost = 1;
        /// <summary>소속과 키워드 시너지의 ID. 소속은 여러 개일 수 있다.</summary>
        public List<string> synergyIds = new List<string>();

        public AttackType attackType;
        public SinAffinity sin;
        public Resistance slashResistance;
        public Resistance pierceResistance;
        public Resistance bluntResistance;

        public int maxHealth = 500;
        public int attackDamage = 50;
        /// <summary>공격 사거리(칸). 근접은 1.</summary>
        public int attackRange = 1;
        /// <summary>공격 사이의 틱 수.</summary>
        public int attackIntervalTicks = 20;
        /// <summary>한 칸 이동하는 데 걸리는 틱 수.</summary>
        public int moveIntervalTicks = 8;
        public int critChancePercent = 10;

        /// <summary>스킬 시전에 필요한 마나. 0이면 스킬을 쓰지 않는다.</summary>
        public int maxMana = 60;
        public int startingMana;
        public SkillData skill = new SkillData();

        /// <summary>성급별 체력과 공격력 배율(%). 1성, 2성, 3성 순서.</summary>
        public int[] starScalePercent = { 100, 180, 324 };

        public const int MaxStar = 3;

        public int GetStarScalePercent(int star)
        {
            if (starScalePercent == null || starScalePercent.Length == 0) return 100;
            int index = Math.Min(Math.Max(star, 1), starScalePercent.Length) - 1;
            return starScalePercent[index];
        }

        public Resistance GetResistance(AttackType type)
        {
            switch (type)
            {
                case AttackType.Slash: return slashResistance;
                case AttackType.Pierce: return pierceResistance;
                default: return bluntResistance;
            }
        }
    }

    [Serializable]
    public sealed class SynergyTierData
    {
        /// <summary>이 단계가 켜지는 데 필요한 유닛 수.</summary>
        public int requiredCount = 2;
        public string description;
        /// <summary>이 단계가 켜졌을 때 시너지를 가진 유닛 각자에게 붙는 효과. 가장 높은 단계 하나만 적용된다.</summary>
        public List<EffectData> effects = new List<EffectData>();
    }

    [Serializable]
    public sealed class SynergyData
    {
        public string id;
        public string displayName;
        public SynergyKind kind;
        /// <summary>필요 수가 적은 단계부터 순서대로.</summary>
        public List<SynergyTierData> tiers = new List<SynergyTierData>();

        /// <summary>유닛 수에 해당하는 단계의 인덱스. 아무 단계도 켜지지 않으면 -1.</summary>
        public int GetActiveTierIndex(int unitCount)
        {
            int active = -1;
            for (int i = 0; i < tiers.Count; i++)
            {
                if (unitCount >= tiers[i].requiredCount) active = i;
            }
            return active;
        }
    }

    /// <summary>전투 규칙 수치. 시간은 전부 틱 단위다.</summary>
    [Serializable]
    public sealed class CombatRules
    {
        public int boardColumns = 7;
        /// <summary>전체 행 수. 아래쪽 절반이 플레이어 진영이다.</summary>
        public int boardRows = 8;
        public int ticksPerSecond = 20;
        /// <summary>이 시간이 지나도 전투가 안 끝나면 무승부.</summary>
        public int combatMaxSeconds = 45;

        public int critDamagePercent = 150;
        /// <summary>취약일 때 받는 피해(%).</summary>
        public int fatalDamagePercent = 150;
        /// <summary>내성일 때 받는 피해(%).</summary>
        public int ineffectiveDamagePercent = 50;

        public int manaPerAttack = 10;
        public int manaPerHitTaken = 5;

        public int maxStatusStacks = 99;
        public int burnIntervalTicks = 20;
        public int burnDamagePerStack = 4;
        public int bleedDamagePerStack = 4;
        public int poiseCritPerStack = 5;
        public int tremorMaxStunTicks = 40;

        public int CombatMaxTicks => Math.Max(1, combatMaxSeconds * ticksPerSecond);
    }

    [Serializable]
    public sealed class ShopOddsRow
    {
        public int playerLevel = 1;
        /// <summary>코스트 1부터 순서대로의 가중치. 합이 100일 필요는 없다.</summary>
        public int[] costWeights = new int[EconomyConfig.MaxCost];
    }

    [Serializable]
    public sealed class EconomyConfig
    {
        public const int MaxCost = 5;

        public int startingHealth = 40;
        public int startingGold = 6;
        public int startingLevel = 2;
        public int maxLevel = 6;
        /// <summary>현재 레벨에서 다음 레벨로 가는 데 필요한 경험치. 0번이 1레벨에서 2레벨.</summary>
        public int[] xpToNextLevel = { 2, 4, 8, 14, 24 };
        public int xpPerRound = 2;
        public int buyXpCost = 4;
        public int buyXpAmount = 4;

        public int baseIncome = 5;
        public int winBonus = 1;
        public int interestPerGold = 10;
        public int maxInterest = 5;
        /// <summary>연승이나 연패가 이 횟수 이상일 때 받는 보너스. 같은 인덱스끼리 짝이다.</summary>
        public int[] streakThresholds = { 2, 4, 5 };
        public int[] streakBonuses = { 1, 2, 3 };

        public int rerollCost = 2;
        public int shopSlotCount = 5;
        public int benchSize = 9;
        /// <summary>코스트별로 유닛 한 종류가 공용 풀에 몇 장 있는지.</summary>
        public int[] poolSizePerCost = { 30, 25, 18, 10, 9 };
        public List<ShopOddsRow> shopOdds = new List<ShopOddsRow>();

        /// <summary>전투에서 졌을 때 기본으로 받는 피해.</summary>
        public int baseLossDamage = 3;
        /// <summary>살아남은 적 유닛 하나당 추가 피해.</summary>
        public int lossDamagePerSurvivor = 1;

        public int GetPoolSize(int cost)
        {
            if (poolSizePerCost == null || poolSizePerCost.Length == 0) return 0;
            int index = Math.Min(Math.Max(cost, 1), poolSizePerCost.Length) - 1;
            return poolSizePerCost[index];
        }

        /// <summary>플레이어 레벨 이하에서 가장 높은 레벨의 행을 쓴다.</summary>
        public ShopOddsRow GetOdds(int playerLevel)
        {
            ShopOddsRow best = null;
            for (int i = 0; i < shopOdds.Count; i++)
            {
                ShopOddsRow row = shopOdds[i];
                if (row.playerLevel <= playerLevel && (best == null || row.playerLevel > best.playerLevel)) best = row;
            }
            return best;
        }

        public int GetStreakBonus(int streak)
        {
            int bonus = 0;
            int count = Math.Min(streakThresholds.Length, streakBonuses.Length);
            for (int i = 0; i < count; i++)
            {
                if (streak >= streakThresholds[i]) bonus = streakBonuses[i];
            }
            return bonus;
        }

        public int GetInterest(int gold)
        {
            if (interestPerGold <= 0) return 0;
            return Math.Min(maxInterest, Math.Max(0, gold) / interestPerGold);
        }
    }

    public enum NodeKind
    {
        Normal = 0,
        Elite = 1,
        Event = 2,
        Boss = 3,
    }

    [Serializable]
    public sealed class EncounterUnit
    {
        public string unitId;
        public int star = 1;
        /// <summary>보드 칸. 적 진영은 위쪽 절반(7x8이면 4행부터 7행)이다.</summary>
        public int column;
        public int row;
    }

    /// <summary>손으로 짠 적 편성 하나.</summary>
    [Serializable]
    public sealed class EncounterData
    {
        public string id;
        public string displayName;
        public NodeKind kind;
        /// <summary>몇 층에서 나오는가. 1부터.</summary>
        public int floor = 1;
        /// <summary>그 층의 몇 번째 전투에서 나오는가. 1부터. 보스는 무시한다.</summary>
        public int step = 1;
        public List<EncounterUnit> units = new List<EncounterUnit>();
    }

    [Serializable]
    public sealed class RunConfig
    {
        public int floors = 3;
        /// <summary>층마다 보스 전에 치르는 일반 전투 수.</summary>
        public int fightsPerFloor = 4;
        public int minNodeChoices = 2;
        public int maxNodeChoices = 3;

        public int rewardGoldBase = 8;
        public int rewardGoldPerFloor = 4;
        public int rewardXpBase = 6;
        public int rewardXpPerFloor = 4;
    }
}
