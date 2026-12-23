using LCBChess.Core.Data;
using UnityEngine;

namespace LCBChess.Game.View
{
    /// <summary>아트와 에셋이 없을 때 쓰는 기본 색과 이름 표기.</summary>
    public static class VisualDefaults
    {
        public static readonly Color PlayerRing = new Color(0.35f, 0.7f, 1f);
        public static readonly Color EnemyRing = new Color(1f, 0.35f, 0.35f);

        public static Color SynergyColor(string synergyId)
        {
            switch (synergyId)
            {
                case DefaultContent.Pequod: return new Color(0.25f, 0.65f, 0.7f);
                case DefaultContent.Wedge: return new Color(0.85f, 0.7f, 0.3f);
                case DefaultContent.Dawn: return new Color(0.95f, 0.5f, 0.3f);
                case DefaultContent.Fixer: return new Color(0.7f, 0.7f, 0.8f);
                case DefaultContent.Burn: return new Color(1f, 0.45f, 0.2f);
                case DefaultContent.Bleed: return new Color(0.85f, 0.2f, 0.25f);
                case DefaultContent.Tremor: return new Color(0.95f, 0.85f, 0.4f);
                case DefaultContent.Poise: return new Color(0.6f, 0.85f, 1f);
                default: return new Color(0.75f, 0.75f, 0.75f);
            }
        }

        public static Color UnitColor(UnitData unit)
        {
            if (unit == null || unit.synergyIds.Count == 0) return Color.gray;
            return SynergyColor(unit.synergyIds[0]);
        }

        public static Color CostColor(int cost)
        {
            switch (cost)
            {
                case 1: return new Color(0.42f, 0.45f, 0.5f);
                case 2: return new Color(0.25f, 0.55f, 0.35f);
                case 3: return new Color(0.25f, 0.45f, 0.75f);
                case 4: return new Color(0.6f, 0.3f, 0.75f);
                default: return new Color(0.85f, 0.65f, 0.2f);
            }
        }

        /// <summary>보드 위에 띄울 짧은 이름. 표시 이름의 마지막 단어(수감자 이름)를 쓴다.</summary>
        public static string ShortName(UnitData unit)
        {
            if (unit == null || string.IsNullOrEmpty(unit.displayName)) return "?";
            int space = unit.displayName.LastIndexOf(' ');
            return space >= 0 ? unit.displayName.Substring(space + 1) : unit.displayName;
        }

        public static string Stars(int star)
        {
            return star <= 1 ? "★" : star == 2 ? "★★" : "★★★";
        }

        public static string StatusShort(StatusId status)
        {
            switch (status)
            {
                case StatusId.Burn: return "화";
                case StatusId.Bleed: return "출";
                case StatusId.Tremor: return "진";
                case StatusId.Rupture: return "파";
                case StatusId.Sinking: return "침";
                case StatusId.Poise: return "호";
                default: return "충";
            }
        }

        public static string StatusName(StatusId status)
        {
            switch (status)
            {
                case StatusId.Burn: return "화상";
                case StatusId.Bleed: return "출혈";
                case StatusId.Tremor: return "진동";
                case StatusId.Rupture: return "파열";
                case StatusId.Sinking: return "침잠";
                case StatusId.Poise: return "호흡";
                default: return "충전";
            }
        }

        public static string AttackTypeName(AttackType type)
        {
            return type == AttackType.Slash ? "참격" : type == AttackType.Pierce ? "관통" : "타격";
        }

        public static string ResistanceName(Resistance resistance)
        {
            return resistance == Resistance.Fatal ? "취약" : resistance == Resistance.Ineffective ? "내성" : "보통";
        }
    }
}
