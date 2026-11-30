using System;
using System.Reflection;
using Helpers;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Localization;

namespace LivingCharacters
{
    /// <summary>
    /// 让原版那句「我为什么恨他」用上我们的记忆层（**客户端**；对话是在本机跑的）。
    ///
    /// 原版机制（`LordConversationsCampaignBehavior.GetReasonForEnmity(lord1, lord2, talkTroop)`）：
    /// 遍历 `Campaign.Current.LogEntryHistory.GameActionLogs`，取第一条
    /// `AsReasonForEnmity(lord1, lord2) > 0` 的日志，返回它的「历史评论」；一条都没有就返回
    /// `{=GbOj39KC}I'm not sure why`。而全游戏只有两个日志类实现了 `AsReasonForEnmity`：
    /// `CharacterKilledLogEntry`（被杀/被处决）和 `CharacterInsultedLogEntry`（侮辱/争吵）。
    /// 也就是说**原版有恩怨记录，但来源只有这两类，而且只用在对话里**。
    ///
    /// 我们补的是第三条来源：记忆层的积怨（输仗、丢城、村子被烧、亲属被处决……）。
    /// **只在原版只能给「不知道」时**才替换，原版自己的理由优先。
    /// </summary>
    internal static class EnmityDialoguePatch
    {
        private const string HarmonyId = "LivingCharacters.EnmityDialogue";

        private const string BehaviorTypeName =
            "TaleWorlds.CampaignSystem.CampaignBehaviors.LordConversationsCampaignBehavior";

        private const string MethodName = "GetReasonForEnmity";

        /// <summary>原版「不知道」那句话的本地化 id。</summary>
        private const string NoIdeaTextId = "GbOj39KC";

        /// <summary>积怨到多少才值得说出来（和立誓阈值一致）。</summary>
        private const float MinHarm = 0.35f;

        private static bool _installed;
        private static bool _failed;
        private static TextObject _noIdea;

        public static string LastError = string.Empty;

        public static bool Installed
        {
            get { return _installed; }
        }

        public static bool TryInstall()
        {
            if (Env.IsServer)
            {
                // 双端同一份 DLL（运行时按端分流）：专用服务器不加载 Gauntlet，
                // 客户端 UI 补丁一律不装，避免在服务器上白跑反射。
                return false;
            }
            if (_installed)
            {
                return true;
            }
            if (_failed)
            {
                return false;
            }

            try
            {
                Type behavior = FindType(BehaviorTypeName);
                if (behavior == null)
                {
                    LastError = BehaviorTypeName + " 未加载";
                    return false; // 战役还没起来，下次再试
                }

                MethodInfo target = behavior.GetMethod(MethodName,
                    BindingFlags.Instance | BindingFlags.Public, null,
                    new[] { typeof(Hero), typeof(Hero), typeof(Hero) }, null);
                if (target == null)
                {
                    LastError = MethodName + " 形状对不上";
                    _failed = true;
                    Log.Warn("[ai] 恩怨对话：" + LastError);
                    return false;
                }

                MethodInfo postfix = typeof(EnmityDialoguePatch).GetMethod(
                    nameof(Postfix), BindingFlags.Static | BindingFlags.NonPublic);
                HarmonyHandle harmony = HarmonyHost.Create(HarmonyId);
                if (harmony == null || postfix == null)
                {
                    LastError = "harmony/postfix 未就绪";
                    return false;
                }
                if (!harmony.Patch(target, null, postfix, null))
                {
                    LastError = "补丁挂载失败";
                    _failed = true;
                    Log.Warn("[ai] 恩怨对话：" + LastError);
                    return false;
                }

                _installed = true;
                LastError = string.Empty;
                Log.Info("[ai] 已挂 恩怨对话 -> LordConversationsCampaignBehavior.GetReasonForEnmity");
                return true;
            }
            catch (Exception e)
            {
                LastError = e.GetType().Name + ": " + e.Message;
                Log.Error("[ai] 恩怨对话安装失败", e);
                _failed = true;
                return false;
            }
        }

        private static void Postfix(Hero lord1, Hero lord2, Hero talkTroop, ref TextObject __result)
        {
            try
            {
                if (!Config.Current.Enable || !Config.Current.MemoryEnable || !Config.Current.RevengeOath)
                {
                    return;
                }
                if (lord1 == null || lord2 == null || lord1 == lord2)
                {
                    return;
                }
                if (!IsNoIdea(__result))
                {
                    return; // 原版自己有理由（被杀/被侮辱），优先
                }

                bool aHatesB;
                float harm = MemoryStore.Instance.GetStrongerHarm(lord1, lord2, out aHatesB);
                if (harm < MinHarm)
                {
                    return;
                }

                Hero hater = aHatesB ? lord1 : lord2;
                Hero target = aHatesB ? lord2 : lord1;
                if (hater.CharacterObject == null || target.CharacterObject == null)
                {
                    return;
                }

                TextObject text = new TextObject("{=!}{A.LINK}对{B.LINK}怀恨在心。");
                StringHelpers.SetCharacterProperties("A", hater.CharacterObject, text);
                StringHelpers.SetCharacterProperties("B", target.CharacterObject, text);
                __result = text;

                Log.Info("[ai] 恩怨对话 " + Name(hater) + " → " + Name(target)
                    + "（积怨=" + harm.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + "）");
            }
            catch (Exception e)
            {
                Log.Error("[ai] 恩怨对话后置失败", e);
            }
        }

        /// <summary>原版是不是给了「不知道」那句。</summary>
        private static bool IsNoIdea(TextObject result)
        {
            try
            {
                if (result == null)
                {
                    return true;
                }
                if (_noIdea == null)
                {
                    _noIdea = new TextObject("{=" + NoIdeaTextId + "}I'm not sure why");
                }
                string value = result.ToString();
                if (string.IsNullOrEmpty(value))
                {
                    return true;
                }
                return string.Equals(value, _noIdea.ToString(), StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }

        private static Type FindType(string fullName)
        {
            Type direct = Type.GetType(fullName + ", TaleWorlds.CampaignSystem", false);
            if (direct != null)
            {
                return direct;
            }
            Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < assemblies.Length; i++)
            {
                try
                {
                    Type t = assemblies[i].GetType(fullName, false);
                    if (t != null)
                    {
                        return t;
                    }
                }
                catch
                {
                    // ignore
                }
            }
            return null;
        }

        private static string Name(Hero hero)
        {
            try
            {
                return hero == null ? "?" : (hero.Name == null ? hero.StringId : hero.Name.ToString());
            }
            catch
            {
                return "?";
            }
        }
    }
}
