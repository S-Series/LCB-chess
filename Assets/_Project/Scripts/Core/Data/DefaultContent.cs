using System.Collections.Generic;

namespace LCBChess.Core.Data
{
    /// <summary>
    /// 첫 목표 지점용 임시 콘텐츠. 인격 9종, 시너지 8종, 3층짜리 적 편성.
    /// 수치는 전부 임시값이다. 유니티에서는 메뉴 LCB Chess > Create Default Content Assets로
    /// 이 내용을 ScriptableObject 에셋으로 뽑아서 인스펙터에서 고친다.
    /// 테스트와 서버는 이 코드를 그대로 쓴다.
    /// </summary>
    public static class DefaultContent
    {
        public const string Pequod = "pequod";
        public const string Wedge = "wedge_office";
        public const string Dawn = "dawn_office";
        public const string Fixer = "fixer";
        public const string Burn = "burn";
        public const string Bleed = "bleed";
        public const string Tremor = "tremor";
        public const string Poise = "poise";

        public static GameContent Create()
        {
            return new GameContent(new CombatRules(), CreateEconomy(), new RunConfig(), CreateUnits(), CreateSynergies(), CreateEncounters());
        }

        public static EconomyConfig CreateEconomy()
        {
            var economy = new EconomyConfig();
            // 지금은 코스트 3까지만 있다. 4, 5코스트 칸은 유닛이 생기면 채운다.
            economy.shopOdds.Add(new ShopOddsRow { playerLevel = 1, costWeights = new[] { 100, 0, 0, 0, 0 } });
            economy.shopOdds.Add(new ShopOddsRow { playerLevel = 2, costWeights = new[] { 80, 20, 0, 0, 0 } });
            economy.shopOdds.Add(new ShopOddsRow { playerLevel = 3, costWeights = new[] { 65, 30, 5, 0, 0 } });
            economy.shopOdds.Add(new ShopOddsRow { playerLevel = 4, costWeights = new[] { 50, 35, 15, 0, 0 } });
            economy.shopOdds.Add(new ShopOddsRow { playerLevel = 5, costWeights = new[] { 35, 40, 25, 0, 0 } });
            economy.shopOdds.Add(new ShopOddsRow { playerLevel = 6, costWeights = new[] { 25, 40, 35, 0, 0 } });
            return economy;
        }

        // ---------------------------------------------------------------- 효과를 짧게 쓰기 위한 도우미

        private static EffectData Stat(EffectTrigger trigger, EffectTarget target, StatId stat, int amount, int percent = 0)
        {
            return new EffectData { trigger = trigger, target = target, action = EffectAction.ModifyStat, stat = stat, amount = amount, percent = percent };
        }

        private static EffectData Status(EffectTrigger trigger, EffectTarget target, StatusId status, int stacks, int chance = 100)
        {
            return new EffectData { trigger = trigger, target = target, action = EffectAction.ApplyStatus, status = status, amount = stacks, chancePercent = chance };
        }

        private static EffectData Damage(EffectTarget target, AttackType type, int percent, int flat = 0)
        {
            return new EffectData { trigger = EffectTrigger.OnCast, target = target, action = EffectAction.Damage, attackType = type, percent = percent, amount = flat };
        }

        private static EffectData Burst(EffectTrigger trigger, EffectTarget target, int ticksPerStack, int chance = 100)
        {
            return new EffectData { trigger = trigger, target = target, action = EffectAction.TremorBurst, amount = ticksPerStack, chancePercent = chance };
        }

        private static SkillData Skill(string name, string description, params EffectData[] effects)
        {
            return new SkillData { displayName = name, description = description, effects = new List<EffectData>(effects) };
        }

        private static SynergyTierData Tier(int count, string description, params EffectData[] effects)
        {
            return new SynergyTierData { requiredCount = count, description = description, effects = new List<EffectData>(effects) };
        }

        // ---------------------------------------------------------------- 유닛

        // 내성은 원작 위키 값(취약 / 내성)을 그대로 옮겼다. 나머지 수치는 임시값.
        public static List<UnitData> CreateUnits()
        {
            const EffectTrigger Cast = EffectTrigger.OnCast;
            var units = new List<UnitData>();

            units.Add(new UnitData
            {
                id = "pequod_first_mate_yi_sang", displayName = "피쿼드호 일등 항해사 이상", sinnerId = "yi_sang", cost = 1,
                synergyIds = { Pequod, Bleed, Poise },
                attackType = AttackType.Pierce, sin = SinAffinity.Pride,
                slashResistance = Resistance.Fatal, pierceResistance = Resistance.Ineffective, bluntResistance = Resistance.Normal,
                maxHealth = 550, attackDamage = 45, attackRange = 1, attackIntervalTicks = 18, maxMana = 60,
                skill = Skill("갈고리 찌르기", "대상에게 공격력의 200% 관통 피해를 주고 출혈 3을 부여한다. 자신은 호흡 3을 얻는다.",
                    Damage(EffectTarget.CurrentTarget, AttackType.Pierce, 200),
                    Status(Cast, EffectTarget.CurrentTarget, StatusId.Bleed, 3),
                    Status(Cast, EffectTarget.Self, StatusId.Poise, 3)),
            });

            units.Add(new UnitData
            {
                id = "pequod_harpooneer_heathcliff", displayName = "피쿼드호 작살잡이 히스클리프", sinnerId = "heathcliff", cost = 2,
                synergyIds = { Pequod, Bleed, Poise },
                attackType = AttackType.Pierce, sin = SinAffinity.Envy,
                slashResistance = Resistance.Fatal, pierceResistance = Resistance.Ineffective, bluntResistance = Resistance.Normal,
                maxHealth = 650, attackDamage = 60, attackRange = 2, attackIntervalTicks = 20, maxMana = 70,
                skill = Skill("작살 투척", "대상에게 공격력의 250% 관통 피해를 주고 출혈 5를 부여한다.",
                    Damage(EffectTarget.CurrentTarget, AttackType.Pierce, 250),
                    Status(Cast, EffectTarget.CurrentTarget, StatusId.Bleed, 5)),
            });

            units.Add(new UnitData
            {
                id = "pequod_captain_ishmael", displayName = "피쿼드호 선장 이스마엘", sinnerId = "ishmael", cost = 3,
                synergyIds = { Pequod, Bleed, Poise },
                attackType = AttackType.Pierce, sin = SinAffinity.Pride,
                slashResistance = Resistance.Normal, pierceResistance = Resistance.Ineffective, bluntResistance = Resistance.Fatal,
                maxHealth = 800, attackDamage = 70, attackRange = 1, attackIntervalTicks = 18, maxMana = 90,
                skill = Skill("선장의 명령", "대상과 주변 적에게 공격력의 180% 관통 피해를 주고 출혈 4를 부여한다. 아군 전체가 호흡 4를 얻고 공격 속도가 15% 오른다.",
                    Damage(EffectTarget.EnemiesAroundTarget, AttackType.Pierce, 180),
                    Status(Cast, EffectTarget.EnemiesAroundTarget, StatusId.Bleed, 4),
                    Status(Cast, EffectTarget.AllAllies, StatusId.Poise, 4),
                    Stat(Cast, EffectTarget.AllAllies, StatId.AttackSpeedPercent, 15)),
            });

            units.Add(new UnitData
            {
                id = "wedge_office_fixer_sinclair", displayName = "쐐기 사무소 해결사 싱클레어", sinnerId = "sinclair", cost = 1,
                synergyIds = { Wedge, Fixer, Tremor, Poise },
                attackType = AttackType.Pierce, sin = SinAffinity.Pride,
                slashResistance = Resistance.Normal, pierceResistance = Resistance.Ineffective, bluntResistance = Resistance.Fatal,
                maxHealth = 600, attackDamage = 40, attackRange = 1, attackIntervalTicks = 20, maxMana = 60,
                skill = Skill("쐐기 박기", "대상에게 공격력의 180% 관통 피해를 주고 진동 4를 부여한다. 자신은 호흡 2를 얻는다.",
                    Damage(EffectTarget.CurrentTarget, AttackType.Pierce, 180),
                    Status(Cast, EffectTarget.CurrentTarget, StatusId.Tremor, 4),
                    Status(Cast, EffectTarget.Self, StatusId.Poise, 2)),
            });

            units.Add(new UnitData
            {
                id = "wedge_office_fixer_don_quixote", displayName = "쐐기 사무소 해결사 돈키호테", sinnerId = "don_quixote", cost = 2,
                synergyIds = { Wedge, Fixer, Tremor, Poise },
                attackType = AttackType.Pierce, sin = SinAffinity.Pride,
                slashResistance = Resistance.Normal, pierceResistance = Resistance.Ineffective, bluntResistance = Resistance.Fatal,
                maxHealth = 700, attackDamage = 55, attackRange = 1, attackIntervalTicks = 18, maxMana = 70,
                skill = Skill("돌격 창", "대상에게 공격력의 220% 관통 피해를 주고 진동 4를 부여한 뒤 진동 폭발을 일으킨다.",
                    Damage(EffectTarget.CurrentTarget, AttackType.Pierce, 220),
                    Status(Cast, EffectTarget.CurrentTarget, StatusId.Tremor, 4),
                    Burst(Cast, EffectTarget.CurrentTarget, 4)),
            });

            units.Add(new UnitData
            {
                id = "wedge_office_rep_outis", displayName = "쐐기 사무소 대표 오티스", sinnerId = "outis", cost = 3,
                synergyIds = { Wedge, Fixer, Tremor, Poise },
                attackType = AttackType.Pierce, sin = SinAffinity.Pride,
                slashResistance = Resistance.Normal, pierceResistance = Resistance.Ineffective, bluntResistance = Resistance.Fatal,
                maxHealth = 900, attackDamage = 65, attackRange = 1, attackIntervalTicks = 20, maxMana = 100,
                skill = Skill("대표의 지휘", "대상과 주변 적에게 공격력의 150% 관통 피해를 주고 진동 5를 부여한 뒤 진동 폭발을 일으킨다. 아군 전체가 호흡 3을 얻는다.",
                    Damage(EffectTarget.EnemiesAroundTarget, AttackType.Pierce, 150),
                    Status(Cast, EffectTarget.EnemiesAroundTarget, StatusId.Tremor, 5),
                    Burst(Cast, EffectTarget.EnemiesAroundTarget, 4),
                    Status(Cast, EffectTarget.AllAllies, StatusId.Poise, 3)),
            });

            units.Add(new UnitData
            {
                id = "dawn_office_fixer_sinclair", displayName = "새벽 사무소 해결사 싱클레어", sinnerId = "sinclair", cost = 1,
                synergyIds = { Dawn, Fixer, Burn },
                attackType = AttackType.Slash, sin = SinAffinity.Wrath,
                slashResistance = Resistance.Ineffective, pierceResistance = Resistance.Normal, bluntResistance = Resistance.Fatal,
                maxHealth = 520, attackDamage = 50, attackRange = 1, attackIntervalTicks = 18, maxMana = 60,
                skill = Skill("불씨 베기", "대상에게 공격력의 200% 참격 피해를 주고 화상 5를 부여한다.",
                    Damage(EffectTarget.CurrentTarget, AttackType.Slash, 200),
                    Status(Cast, EffectTarget.CurrentTarget, StatusId.Burn, 5)),
            });

            units.Add(new UnitData
            {
                id = "dawn_office_fixer_faust", displayName = "새벽 사무소 해결사 파우스트", sinnerId = "faust", cost = 2,
                synergyIds = { Dawn, Fixer, Burn, Tremor },
                attackType = AttackType.Slash, sin = SinAffinity.Wrath,
                slashResistance = Resistance.Ineffective, pierceResistance = Resistance.Fatal, bluntResistance = Resistance.Normal,
                maxHealth = 620, attackDamage = 60, attackRange = 1, attackIntervalTicks = 18, maxMana = 80,
                skill = Skill("나비 베기", "대상과 주변 적에게 공격력의 160% 참격 피해를 주고 화상 4와 진동 2를 부여한다.",
                    Damage(EffectTarget.EnemiesAroundTarget, AttackType.Slash, 160),
                    Status(Cast, EffectTarget.EnemiesAroundTarget, StatusId.Burn, 4),
                    Status(Cast, EffectTarget.EnemiesAroundTarget, StatusId.Tremor, 2)),
            });

            units.Add(new UnitData
            {
                id = "dawn_office_rep_gregor", displayName = "새벽 사무소 대표 그레고르", sinnerId = "gregor", cost = 3,
                synergyIds = { Dawn, Fixer, Burn, Tremor },
                attackType = AttackType.Slash, sin = SinAffinity.Wrath,
                slashResistance = Resistance.Ineffective, pierceResistance = Resistance.Normal, bluntResistance = Resistance.Fatal,
                maxHealth = 950, attackDamage = 70, attackRange = 1, attackIntervalTicks = 20, maxMana = 100,
                skill = Skill("새벽의 불길", "적 전체에 화상 4를 부여한다. 대상에게 공격력의 250% 참격 피해를 주고 진동 폭발을 일으킨다.",
                    Status(Cast, EffectTarget.AllEnemies, StatusId.Burn, 4),
                    Damage(EffectTarget.CurrentTarget, AttackType.Slash, 250),
                    Burst(Cast, EffectTarget.CurrentTarget, 4)),
            });

            return units;
        }

        // ---------------------------------------------------------------- 시너지

        // 소속 셋은 지금 인격이 3종씩뿐이라 단계를 2기와 3기로 잡았다. 인격이 늘면 4기 단계로 바꾼다.
        public static List<SynergyData> CreateSynergies()
        {
            const EffectTrigger Start = EffectTrigger.CombatStart;
            const EffectTrigger OnAttack = EffectTrigger.OnAttack;
            const EffectTarget Self = EffectTarget.Self;
            const EffectTarget Hit = EffectTarget.CurrentTarget;

            return new List<SynergyData>
            {
                new SynergyData
                {
                    id = Pequod, displayName = "피쿼드호", kind = SynergyKind.Affiliation,
                    tiers =
                    {
                        Tier(2, "공격력 +15%", Stat(Start, Self, StatId.AttackDamage, 0, 15)),
                        Tier(3, "공격력 +35%. 적을 처치하면 호흡 3", Stat(Start, Self, StatId.AttackDamage, 0, 35), Status(EffectTrigger.OnKill, Self, StatusId.Poise, 3)),
                    },
                },
                new SynergyData
                {
                    id = Wedge, displayName = "쐐기 사무소", kind = SynergyKind.Affiliation,
                    tiers =
                    {
                        Tier(2, "최대 체력 +15%", Stat(Start, Self, StatId.MaxHealth, 0, 15)),
                        Tier(3, "최대 체력 +30%, 받는 피해 -10%", Stat(Start, Self, StatId.MaxHealth, 0, 30), Stat(Start, Self, StatId.DamageTakenPercent, -10)),
                    },
                },
                new SynergyData
                {
                    id = Dawn, displayName = "새벽 사무소", kind = SynergyKind.Affiliation,
                    tiers =
                    {
                        Tier(2, "공격 속도 +15%", Stat(Start, Self, StatId.AttackSpeedPercent, 15)),
                        Tier(3, "공격 속도 +35%", Stat(Start, Self, StatId.AttackSpeedPercent, 35)),
                    },
                },
                new SynergyData
                {
                    id = Fixer, displayName = "해결사", kind = SynergyKind.Affiliation,
                    tiers =
                    {
                        Tier(2, "치명타 확률 +10%", Stat(Start, Self, StatId.CritChancePercent, 10)),
                        Tier(4, "치명타 확률 +20%", Stat(Start, Self, StatId.CritChancePercent, 20)),
                        Tier(6, "치명타 확률 +35%, 공격력 +20%", Stat(Start, Self, StatId.CritChancePercent, 35), Stat(Start, Self, StatId.AttackDamage, 0, 20)),
                    },
                },
                new SynergyData
                {
                    id = Burn, displayName = "화상", kind = SynergyKind.Keyword,
                    tiers =
                    {
                        Tier(2, "공격할 때 화상 1 부여", Status(OnAttack, Hit, StatusId.Burn, 1)),
                        Tier(3, "공격할 때 화상 2 부여", Status(OnAttack, Hit, StatusId.Burn, 2)),
                    },
                },
                new SynergyData
                {
                    id = Bleed, displayName = "출혈", kind = SynergyKind.Keyword,
                    tiers =
                    {
                        Tier(2, "공격할 때 출혈 1 부여", Status(OnAttack, Hit, StatusId.Bleed, 1)),
                        Tier(3, "공격할 때 출혈 2 부여", Status(OnAttack, Hit, StatusId.Bleed, 2)),
                    },
                },
                new SynergyData
                {
                    id = Tremor, displayName = "진동", kind = SynergyKind.Keyword,
                    tiers =
                    {
                        Tier(2, "공격할 때 진동 1 부여", Status(OnAttack, Hit, StatusId.Tremor, 1)),
                        Tier(4, "공격할 때 진동 2 부여. 15% 확률로 진동 폭발", Status(OnAttack, Hit, StatusId.Tremor, 2), Burst(OnAttack, Hit, 3, 15)),
                    },
                },
                new SynergyData
                {
                    id = Poise, displayName = "호흡", kind = SynergyKind.Keyword,
                    tiers =
                    {
                        Tier(2, "전투 시작 시 호흡 4", Status(Start, Self, StatusId.Poise, 4)),
                        Tier(4, "전투 시작 시 호흡 8. 적을 처치하면 호흡 3", Status(Start, Self, StatusId.Poise, 8), Status(EffectTrigger.OnKill, Self, StatusId.Poise, 3)),
                    },
                },
            };
        }

        // ---------------------------------------------------------------- 적 편성

        private const string PYi = "pequod_first_mate_yi_sang";
        private const string PHeath = "pequod_harpooneer_heathcliff";
        private const string PIsh = "pequod_captain_ishmael";
        private const string WSin = "wedge_office_fixer_sinclair";
        private const string WDon = "wedge_office_fixer_don_quixote";
        private const string WOutis = "wedge_office_rep_outis";
        private const string DSin = "dawn_office_fixer_sinclair";
        private const string DFaust = "dawn_office_fixer_faust";
        private const string DGreg = "dawn_office_rep_gregor";

        private static EncounterUnit U(string unitId, int star, int column, int row)
        {
            return new EncounterUnit { unitId = unitId, star = star, column = column, row = row };
        }

        private static EncounterData E(string id, string name, int floor, int step, NodeKind kind, params EncounterUnit[] units)
        {
            return new EncounterData { id = id, displayName = name, floor = floor, step = step, kind = kind, units = new List<EncounterUnit>(units) };
        }

        // 적 진영은 4행(앞줄)부터 7행(뒷줄)까지다. 적은 같은 수감자 제한을 받지 않는다.
        public static List<EncounterData> CreateEncounters()
        {
            const NodeKind N = NodeKind.Normal;
            const NodeKind B = NodeKind.Boss;

            return new List<EncounterData>
            {
                // 1층
                E("f1_s1_a", "길 잃은 선원", 1, 1, N, U(PYi, 1, 3, 4)),
                E("f1_s1_b", "신입 해결사", 1, 1, N, U(WSin, 1, 3, 4)),
                E("f1_s1_c", "새벽의 견습", 1, 1, N, U(DSin, 1, 3, 4)),
                E("f1_s2_a", "갑판 순찰조", 1, 2, N, U(PYi, 1, 2, 4), U(PYi, 1, 4, 4)),
                E("f1_s2_b", "쐐기 2인조", 1, 2, N, U(WSin, 1, 2, 4), U(WSin, 1, 4, 4)),
                E("f1_s2_c", "새벽 2인조", 1, 2, N, U(DSin, 1, 2, 4), U(DSin, 1, 4, 4)),
                E("f1_s3_a", "작살 사냥조", 1, 3, N, U(PYi, 1, 2, 4), U(PYi, 1, 4, 4), U(PHeath, 1, 3, 5)),
                E("f1_s3_b", "쐐기 돌격조", 1, 3, N, U(WSin, 1, 2, 4), U(WDon, 1, 3, 4), U(WSin, 1, 4, 4)),
                E("f1_s3_c", "새벽 순찰조", 1, 3, N, U(DSin, 1, 2, 4), U(DFaust, 1, 3, 4), U(DSin, 1, 4, 4)),
                E("f1_s4_a", "피쿼드호 선원들", 1, 4, N, U(PYi, 2, 3, 4), U(PHeath, 1, 2, 5), U(PHeath, 1, 4, 5)),
                E("f1_s4_b", "쐐기 사무소 분대", 1, 4, N, U(WSin, 2, 3, 4), U(WDon, 1, 2, 4), U(WDon, 1, 4, 4)),
                E("f1_s4_c", "새벽 사무소 분대", 1, 4, N, U(DSin, 2, 3, 4), U(DFaust, 1, 2, 4), U(DFaust, 1, 4, 4)),
                E("f1_boss", "새벽 사무소 대표", 1, 0, B, U(DGreg, 1, 3, 4), U(DFaust, 1, 2, 4), U(DFaust, 1, 4, 4), U(DSin, 2, 3, 5)),

                // 2층
                E("f2_s1_a", "피쿼드호 추격대", 2, 1, N, U(PYi, 2, 2, 4), U(PYi, 2, 4, 4), U(PHeath, 2, 3, 5)),
                E("f2_s1_b", "쐐기 사무소 선발대", 2, 1, N, U(WSin, 2, 2, 4), U(WSin, 2, 4, 4), U(WDon, 2, 3, 4)),
                E("f2_s1_c", "새벽 사무소 선발대", 2, 1, N, U(DSin, 2, 2, 4), U(DSin, 2, 4, 4), U(DFaust, 2, 3, 4)),
                E("f2_s2_a", "해결사 연합", 2, 2, N, U(WSin, 2, 2, 4), U(WDon, 2, 3, 4), U(DSin, 2, 4, 4), U(DFaust, 1, 3, 5)),
                E("f2_s2_b", "작살과 불씨", 2, 2, N, U(PYi, 2, 2, 4), U(DSin, 2, 4, 4), U(PHeath, 2, 3, 5), U(DFaust, 1, 3, 4)),
                E("f2_s2_c", "쐐기 방진", 2, 2, N, U(WSin, 2, 2, 4), U(WDon, 2, 3, 4), U(WSin, 2, 4, 4), U(WOutis, 1, 3, 5)),
                E("f2_s3_a", "선장의 부하들", 2, 3, N, U(PYi, 2, 2, 4), U(PIsh, 1, 3, 4), U(PYi, 1, 4, 4), U(PHeath, 2, 2, 5), U(PHeath, 1, 4, 5)),
                E("f2_s3_b", "새벽의 불길", 2, 3, N, U(DSin, 1, 1, 4), U(DFaust, 2, 2, 4), U(DGreg, 1, 3, 4), U(DFaust, 1, 4, 4), U(DSin, 2, 5, 4)),
                E("f2_s3_c", "진동하는 창끝", 2, 3, N, U(WSin, 2, 1, 4), U(WDon, 1, 2, 4), U(WOutis, 1, 3, 4), U(WDon, 2, 4, 4), U(DFaust, 1, 3, 5)),
                E("f2_s4_a", "피쿼드호 정예", 2, 4, N, U(PYi, 2, 2, 4), U(PIsh, 2, 3, 4), U(PYi, 1, 4, 4), U(PHeath, 2, 2, 5), U(PHeath, 1, 4, 5)),
                E("f2_s4_b", "쐐기 사무소 정예", 2, 4, N, U(WSin, 1, 1, 4), U(WDon, 2, 2, 4), U(WOutis, 2, 3, 4), U(WDon, 1, 4, 4), U(WSin, 2, 5, 4)),
                E("f2_s4_c", "새벽 사무소 정예", 2, 4, N, U(DSin, 1, 1, 4), U(DFaust, 2, 2, 4), U(DGreg, 2, 3, 4), U(DFaust, 1, 4, 4), U(DSin, 2, 5, 4)),
                E("f2_boss", "쐐기 사무소 대표", 2, 0, B, U(WOutis, 2, 3, 4), U(WDon, 2, 2, 4), U(WDon, 1, 4, 4), U(WSin, 2, 1, 4), U(WSin, 1, 5, 4), U(DFaust, 1, 3, 5)),

                // 3층
                E("f3_s1_a", "피쿼드호 본대", 3, 1, N, U(PYi, 2, 1, 4), U(PIsh, 2, 3, 4), U(PYi, 2, 5, 4), U(PHeath, 2, 2, 5), U(PHeath, 2, 4, 5), U(DSin, 2, 3, 5)),
                E("f3_s1_b", "해결사 합동 작전", 3, 1, N, U(WSin, 2, 1, 4), U(WDon, 2, 2, 4), U(WOutis, 2, 3, 4), U(DFaust, 2, 4, 4), U(DSin, 2, 5, 4), U(DGreg, 1, 3, 5)),
                E("f3_s2_a", "불타는 갑판", 3, 2, N, U(DSin, 2, 1, 4), U(DFaust, 2, 2, 4), U(DGreg, 2, 3, 4), U(DFaust, 2, 4, 4), U(PHeath, 2, 2, 5), U(PHeath, 2, 4, 5)),
                E("f3_s2_b", "흔들리는 전열", 3, 2, N, U(WSin, 2, 1, 4), U(WDon, 2, 2, 4), U(WOutis, 2, 3, 4), U(WDon, 2, 4, 4), U(WSin, 2, 5, 4), U(PHeath, 2, 3, 5)),
                E("f3_s3_a", "선장의 사냥", 3, 3, N, U(PYi, 2, 2, 4), U(PIsh, 2, 3, 4), U(PYi, 2, 4, 4), U(PHeath, 2, 2, 5), U(PHeath, 2, 4, 5), U(WOutis, 2, 3, 5)),
                E("f3_s3_b", "새벽과 쐐기", 3, 3, N, U(WSin, 2, 1, 4), U(WDon, 2, 2, 4), U(DGreg, 2, 3, 4), U(WOutis, 2, 4, 4), U(DSin, 2, 5, 4), U(DFaust, 2, 3, 5)),
                E("f3_s4_a", "마지막 관문: 창", 3, 4, N, U(WSin, 3, 1, 4), U(WDon, 2, 2, 4), U(WOutis, 2, 3, 4), U(WDon, 2, 4, 4), U(WSin, 2, 5, 4), U(DGreg, 2, 3, 5)),
                E("f3_s4_b", "마지막 관문: 불", 3, 4, N, U(DSin, 3, 1, 4), U(DFaust, 2, 2, 4), U(DGreg, 2, 3, 4), U(DFaust, 2, 4, 4), U(DSin, 2, 5, 4), U(PIsh, 2, 3, 5)),
                E("f3_boss", "피쿼드호 선장", 3, 0, B, U(PIsh, 3, 3, 4), U(PYi, 2, 2, 4), U(PYi, 2, 4, 4), U(PHeath, 2, 2, 5), U(PHeath, 2, 4, 5), U(WOutis, 1, 1, 4), U(DGreg, 1, 5, 4)),
            };
        }
    }
}
