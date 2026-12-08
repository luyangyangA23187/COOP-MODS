using System;
using System.Collections.Generic;
using System.Reflection;
using TaleWorlds.MountAndBlade;

namespace CoopBridge
{
    /// <summary>
    /// 跨模组把手（源码级共享库，不新增程序集）：
    /// AffixLoot 把自己的「这个编队该用哪条旗词缀」挂到 Resolver 上，CoopBattleImmersion 造旗时取用。
    /// 两个模组互不引用，编译期也不需要知道对方存在。
    /// 一个编队只取一条 —— 光环天然不叠加。
    ///
    /// **静态字段不跨模组**（2026-12-06 17:39 实机教训）：CoopBridge 是源码级共享库，
    /// 每个模组 DLL 里各有一份 `BannerAffixBridge`，AffixLoot 设的是自己那份 `Resolver`，
    /// CoopBattleImmersion 读的是自己那份（永远 null）—— 造旗日志里一条「旗子带词缀」都没有。
    /// 所以除了本地 Resolver，还要按类型全名去别的模组 DLL 里找同名类型的 Resolver。
    /// </summary>
    public static class BannerAffixBridge
    {
        /// <summary>入参是编队，返回 ItemModifier.StringId（没有就返回 null/空）。</summary>
        public static Func<Formation, string> Resolver;

        private static readonly List<FieldInfo> Foreign = new List<FieldInfo>();
        private static bool _scanned;
        private static bool _logged;

        public static string Resolve(Formation formation)
        {
            if (formation == null)
            {
                return null;
            }

            string id = Invoke(Resolver, formation, null);
            if (!string.IsNullOrEmpty(id))
            {
                return id;
            }

            EnsureScanned();
            for (int i = 0; i < Foreign.Count; i++)
            {
                Func<Formation, string> other;
                try
                {
                    other = Foreign[i].GetValue(null) as Func<Formation, string>;
                }
                catch (Exception)
                {
                    continue;
                }
                if (other == null)
                {
                    continue;
                }

                string found = Invoke(other, formation, Foreign[i]);
                if (string.IsNullOrEmpty(found))
                {
                    continue;
                }
                if (!_logged)
                {
                    _logged = true;
                    try
                    {
                        Log.Info("[bridge] 旗子词缀解析器来自 " + Foreign[i].DeclaringType.Assembly.GetName().Name + "，本次取到 " + found);
                    }
                    catch (Exception)
                    {
                        // 日志失败不影响注入。
                    }
                }
                return found;
            }
            return null;
        }

        private static string Invoke(Func<Formation, string> resolver, Formation formation, FieldInfo source)
        {
            if (resolver == null)
            {
                return null;
            }
            try
            {
                return resolver(formation);
            }
            catch (Exception e)
            {
                string from = source == null ? "本模组" : source.DeclaringType.Assembly.GetName().Name;
                Log.Warn("[bridge] 旗子词缀解析器抛异常（" + from + "）: " + e.Message);
                return null;
            }
        }

        /// <summary>只扫一次：所有模组在开局前就都加载完了，之后不会再有新的同名类型出现。</summary>
        private static void EnsureScanned()
        {
            if (_scanned)
            {
                return;
            }
            _scanned = true;

            Assembly self = typeof(BannerAffixBridge).Assembly;
            Assembly[] all;
            try
            {
                all = AppDomain.CurrentDomain.GetAssemblies();
            }
            catch (Exception)
            {
                return;
            }

            for (int i = 0; i < all.Length; i++)
            {
                Assembly asm = all[i];
                if (asm == null || asm == self)
                {
                    continue;
                }

                Type type = null;
                try
                {
                    type = asm.GetType("CoopBridge.BannerAffixBridge", false);
                }
                catch (Exception)
                {
                    continue;
                }
                if (type == null)
                {
                    continue;
                }

                FieldInfo field = null;
                try
                {
                    field = type.GetField("Resolver", BindingFlags.Public | BindingFlags.Static);
                }
                catch (Exception)
                {
                    continue;
                }
                if (field != null)
                {
                    Foreign.Add(field);
                }
            }
        }
    }
}
