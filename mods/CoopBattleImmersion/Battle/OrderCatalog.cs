using System;
using System.Collections.Generic;
using System.Text;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace CoopBattleImmersion
{
    internal enum OrderKind
    {
        None = 0,
        Charge,
        Move,
        Advance,
        FallBack,
        Follow,
        Stand,
        Retreat,
        Arrange,
        Fire,
        HoldFire,
        Mount,
        Dismount,
        AiOn,
        AiOff,
        Face
    }

    /// <summary>原版 sound_event_data.gen.xml 只有 7 个 vanilla 号角事件。</summary>
    internal static class OrderCatalog
    {
        public const string PlayerHornAttack = "event:/ui/mission/horns/attack";
        public const string PlayerHornMove = "event:/ui/mission/horns/move";
        public const string PlayerHornRetreat = "event:/ui/mission/horns/retreat";
        public const string EnemyHornAttack = "event:/alerts/horns/attack";
        public const string EnemyHornMove = "event:/alerts/horns/move";
        public const string EnemyHornRetreat = "event:/alerts/horns/retreat";

        public static OrderKind Classify(OrderType orderType)
        {
            switch (orderType)
            {
                case OrderType.Charge:
                case OrderType.ChargeWithTarget:
                    return OrderKind.Charge;
                case OrderType.Move:
                case OrderType.MoveToLineSegment:
                case OrderType.MoveToLineSegmentWithHorizontalLayout:
                    return OrderKind.Move;
                case OrderType.Advance:
                case OrderType.AdvanceTenPaces:
                    return OrderKind.Advance;
                case OrderType.FallBack:
                case OrderType.FallBackTenPaces:
                    return OrderKind.FallBack;
                case OrderType.FollowMe:
                    return OrderKind.Follow;
                case OrderType.StandYourGround:
                    return OrderKind.Stand;
                case OrderType.Retreat:
                    return OrderKind.Retreat;
                case OrderType.ArrangementLine:
                case OrderType.ArrangementCloseOrder:
                case OrderType.ArrangementLoose:
                case OrderType.ArrangementCircular:
                case OrderType.ArrangementSchiltron:
                case OrderType.ArrangementVee:
                case OrderType.ArrangementColumn:
                case OrderType.ArrangementScatter:
                    return OrderKind.Arrange;
                case OrderType.FireAtWill:
                    return OrderKind.Fire;
                case OrderType.HoldFire:
                    return OrderKind.HoldFire;
                case OrderType.Mount:
                    return OrderKind.Mount;
                case OrderType.Dismount:
                    return OrderKind.Dismount;
                case OrderType.AIControlOn:
                    return OrderKind.AiOn;
                case OrderType.AIControlOff:
                    return OrderKind.AiOff;
                case OrderType.LookAtEnemy:
                case OrderType.LookAtDirection:
                    return OrderKind.Face;
                default:
                    return OrderKind.None;
            }
        }

        public static OrderKind FromMovementOrder(MovementOrder.MovementOrderEnum movementOrder)
        {
            switch (movementOrder)
            {
                case MovementOrder.MovementOrderEnum.Charge:
                case MovementOrder.MovementOrderEnum.ChargeToTarget:
                case MovementOrder.MovementOrderEnum.AttackEntity:
                    return OrderKind.Charge;
                case MovementOrder.MovementOrderEnum.Move:
                    return OrderKind.Move;
                case MovementOrder.MovementOrderEnum.Advance:
                    return OrderKind.Advance;
                case MovementOrder.MovementOrderEnum.FallBack:
                    return OrderKind.FallBack;
                case MovementOrder.MovementOrderEnum.Follow:
                case MovementOrder.MovementOrderEnum.FollowEntity:
                    return OrderKind.Follow;
                case MovementOrder.MovementOrderEnum.Stop:
                    return OrderKind.Stand;
                case MovementOrder.MovementOrderEnum.Retreat:
                    return OrderKind.Retreat;
                default:
                    return OrderKind.None;
            }
        }

        public static string PlayerHornPath(OrderKind kind, int units, Config cfg)
        {
            if (cfg == null || kind == OrderKind.None || kind == OrderKind.Face
                || kind == OrderKind.AiOn || kind == OrderKind.AiOff)
            {
                return null;
            }

            if (kind == OrderKind.Retreat)
            {
                return PlayerHornRetreat;
            }

            if (units < cfg.PlayerHornSmall)
            {
                return null;
            }

            if (kind == OrderKind.Charge)
            {
                return units >= cfg.PlayerHornLarge ? PlayerHornAttack : PlayerHornMove;
            }

            return PlayerHornMove;
        }

        public static string EnemyHornPath(OrderKind kind, int units, Config cfg)
        {
            if (cfg == null || kind == OrderKind.None || kind == OrderKind.Face)
            {
                return null;
            }

            if (kind == OrderKind.Retreat)
            {
                return EnemyHornRetreat;
            }

            if (units < cfg.EnemyHornSmall)
            {
                return null;
            }

            if (kind == OrderKind.Charge || units >= cfg.EnemyHornLarge)
            {
                return EnemyHornAttack;
            }

            return EnemyHornMove;
        }

        public static string FormationSubject(MBReadOnlyList<Formation> formations)
        {
            if (formations == null || formations.Count != 1 || formations[0] == null)
            {
                return "全军";
            }

            return FormationClassText(formations[0].LogicalClass);
        }

        public static string FormationClassText(FormationClass formationClass)
        {
            switch (formationClass)
            {
                case FormationClass.Infantry:
                    return "步兵";
                case FormationClass.Ranged:
                    return "弓兵";
                case FormationClass.Cavalry:
                    return "骑兵";
                case FormationClass.HorseArcher:
                    return "弓骑兵";
                case FormationClass.Skirmisher:
                    return "散兵";
                case FormationClass.HeavyInfantry:
                    return "重步兵";
                case FormationClass.LightCavalry:
                    return "轻骑兵";
                case FormationClass.HeavyCavalry:
                    return "重骑兵";
                default:
                    return "全军";
            }
        }

        public static string VoiceText(OrderKind kind, string subject)
        {
            string s = string.IsNullOrEmpty(subject) ? "全军" : subject;
            switch (kind)
            {
                case OrderKind.Charge:
                    return s + "，冲锋！";
                case OrderKind.Move:
                    return s + "，前进！";
                case OrderKind.Advance:
                    return s + "，压上！";
                case OrderKind.FallBack:
                    return s + "，后撤！";
                case OrderKind.Follow:
                    return s + "，跟我来！";
                case OrderKind.Stand:
                    return s + "，原地固守！";
                case OrderKind.Retreat:
                    return "全军撤退！";
                case OrderKind.Arrange:
                    return s + "，变阵！";
                case OrderKind.Fire:
                    return s + "，自由射击！";
                case OrderKind.HoldFire:
                    return s + "，停火！";
                case OrderKind.Mount:
                    return s + "，上马！";
                case OrderKind.Dismount:
                    return s + "，下马！";
                case OrderKind.AiOn:
                    return s + "，交给 AI 指挥！";
                case OrderKind.AiOff:
                    return s + "，我亲自指挥！";
                default:
                    return null;
            }
        }

        public static string StartHornPath(bool enemy)
        {
            return enemy ? EnemyHornAttack : PlayerHornAttack;
        }

        /// <summary>AI 会反复重下 Move/Follow/Stand；这些重复命令不得配音。</summary>
        public static bool IsAiHornWorthy(OrderKind kind)
        {
            return kind == OrderKind.Charge || kind == OrderKind.Retreat || kind == OrderKind.Arrange;
        }

        public static bool IsRangedOrHorseArcher(FormationClass formationClass)
        {
            return formationClass == FormationClass.Ranged || formationClass == FormationClass.HorseArcher;
        }

        public static int TotalUnits(MBReadOnlyList<Formation> formations)
        {
            if (formations == null)
            {
                return 0;
            }

            int total = 0;
            for (int i = 0; i < formations.Count; i++)
            {
                Formation formation = formations[i];
                if (formation != null)
                {
                    total += formation.CountOfUnits;
                }
            }
            return total;
        }

        public static string Describe(OrderKind kind, int units, Config cfg)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append(kind).Append(' ').Append(units).Append("人");
            sb.Append(" | 我方=").Append(PlayerHornPath(kind, units, cfg) ?? "(静音)");
            sb.Append(" | 敌方=").Append(EnemyHornPath(kind, units, cfg) ?? "(静音)");
            sb.Append(" | 台词=").Append(VoiceText(kind, "步兵") ?? "(无)");
            return sb.ToString();
        }
    }
}
