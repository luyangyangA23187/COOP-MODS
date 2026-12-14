using System;
using System.Reflection;
using CoopBridge;
using TaleWorlds.CampaignSystem;

namespace MultipleFix
{
    /// <summary>家族成员同伴改名开关。</summary>
    internal sealed class CompanionRenameFeature : ModFeature
    {
        public override string Id
        {
            get { return "companion-rename"; }
        }

        public override bool IsEnabled(Config config)
        {
            return Env.IsClient && config != null && config.CompanionRenameEnable;
        }

        public override bool WaitsForLateAssembly
        {
            get { return true; }
        }

        public override bool TryEnable()
        {
            return CompanionRenamePatch.TryInstall();
        }
    }

    /// <summary>原版 ClanMembers.xml 仅靠 ClanLordItemVM.IsFamilyMember 显示改名按钮，
    /// 而构造函数只认 Clan.AliveLords、把 Clan.Companions 排除了。给同伴打开该属性，点击即走原版 Hero.SetName + Coop 同步。</summary>
    internal static class CompanionRenamePatch
    {
        private const string HarmonyId = "MultipleFix.CompanionRename";
        private const string ItemVmTypeName =
            "TaleWorlds.CampaignSystem.ViewModelCollection.ClanManagement.ClanLordItemVM, TaleWorlds.CampaignSystem.ViewModelCollection";

        private static bool _installed;
        private static bool _failed;
        private static bool _warned;

        private static PropertyInfo _isFamilyMemberProp;

        public static bool Installed
        {
            get { return _installed; }
        }

        public static bool TryInstall()
        {
            if (Env.IsServer)
            {
                return false;
            }
            if (_installed || _failed)
            {
                return _installed;
            }
            if (MultipleFixSubModule.Cfg == null || !MultipleFixSubModule.Cfg.CompanionRenameEnable)
            {
                _failed = true;
                return false;
            }

            try
            {
                Type vmType = Type.GetType(ItemVmTypeName, false);
                if (vmType == null)
                {
                    WarnOnce("[rename] ClanLordItemVM 还没就绪（程序集未加载），稍后重试");
                    return false;
                }

                ConstructorInfo ctor = FindConstructor(vmType);
                if (ctor == null)
                {
                    WarnOnce("[rename] ClanLordItemVM 构造函数没找到");
                    return false;
                }

                PropertyInfo prop = vmType.GetProperty(
                    "IsFamilyMember", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (prop == null || !prop.CanWrite)
                {
                    _failed = true;
                    Log.Error("[rename] ClanLordItemVM.IsFamilyMember 属性不可写", null);
                    return false;
                }
                _isFamilyMemberProp = prop;

                HarmonyHandle harmony = HarmonyHost.Create(HarmonyId);
                if (harmony == null)
                {
                    return false;
                }

                MethodInfo postfix = typeof(CompanionRenamePatch).GetMethod(
                    nameof(ClanLordItemCtorPostfix), BindingFlags.Static | BindingFlags.NonPublic);
                if (postfix == null || !harmony.Patch(ctor, null, postfix, null))
                {
                    _failed = true;
                    Log.Error("[rename] 同伴改名补丁装不上", null);
                    return false;
                }

                _installed = true;
                Log.Info("[rename] 同伴改名补丁已安装（ClanLordItemVM 构造函数后置）");
                return true;
            }
            catch (Exception e)
            {
                WarnOnce("[rename] 安装同伴改名补丁失败（稍后重试）：" + e.GetType().Name + ": " + e.Message);
                return false;
            }
        }

        private static ConstructorInfo FindConstructor(Type vmType)
        {
            ConstructorInfo[] ctors = vmType.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            for (int i = 0; i < ctors.Length; i++)
            {
                ParameterInfo[] ps = ctors[i].GetParameters();
                if (ps.Length >= 1 && ps[0].ParameterType == typeof(Hero))
                {
                    return ctors[i];
                }
            }
            return null;
        }

        private static void ClanLordItemCtorPostfix(object __instance, Hero hero)
        {
            if (__instance == null || hero == null || _isFamilyMemberProp == null)
            {
                return;
            }
            if (MultipleFixSubModule.Cfg == null || !MultipleFixSubModule.Cfg.CompanionRenameEnable)
            {
                return;
            }
            if (!IsPlayerClanCompanion(hero))
            {
                return;
            }

            try
            {
                _isFamilyMemberProp.SetValue(__instance, true, null);
            }
            catch (Exception e)
            {
                Log.Warn("[rename] 打开同伴改名按钮失败：" + e.Message);
            }
        }

        internal static bool IsPlayerClanCompanion(Hero hero)
        {
            if (hero == null)
            {
                return false;
            }
            try
            {
                Hero main = Hero.MainHero;
                Clan clan = main == null ? null : main.Clan;
                if (clan != null)
                {
                    if (ReferenceEquals(hero.CompanionOf, clan))
                    {
                        return true;
                    }
                    if (clan.Companions != null && clan.Companions.Contains(hero))
                    {
                        return true;
                    }
                }
                return hero.CompanionOf != null && hero.IsPlayerCompanion;
            }
            catch
            {
                return false;
            }
        }

        private static void WarnOnce(string message)
        {
            if (_warned)
            {
                return;
            }
            _warned = true;
            Log.Warn(message);
        }
    }
}
