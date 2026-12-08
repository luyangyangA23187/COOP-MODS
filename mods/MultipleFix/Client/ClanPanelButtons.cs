using CoopBridge;
using System;
using System.Reflection;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.GauntletUI;
using TaleWorlds.GauntletUI.BaseTypes;
using TaleWorlds.GauntletUI.Data;
using TaleWorlds.Library;
using CoopUiExtender;

namespace MultipleFix
{
    /// <summary>
    /// 家族界面（`ClanManagementVM`）右侧「成员详情」里加两个按钮：「改外观」和「洗点」。
    /// 两个按钮同一行、同一套锚点与笔刷，各自有开关（`appearance_enable` / `perk_reset_enable`）。
    ///
    /// 做法：钩 `GauntletLayer.LoadMovieAux` 的后置（和 `CoopUiExtender` 同一个钩子，各用各的
    /// Harmony id），认到数据源是 `ClanManagementVM` 之后，往它控件树里**运行时插控件**。
    /// 插哪、多大，全部交给 `CoopUiExtender.UiActionRow`（2026-11-29 重做）：
    ///
    ///     LastSeenLocationParent（右侧详情栏已有的按钮条）
    ///       ├ 地点文字 / 看位置 / 传送 / 召回 / 对话
    ///       └ ← 这里追加「改外观」（同一水平线，不压名字/关系文字）
    ///
    /// 第一版插在 `HeroNameParent`（名字行）之后、尺寸写死 120×32，结果按钮压在「关系」
    /// 文字上、按钮文字还竖排三行（`_scratch\clan-crop.png`）。
    ///
    /// 为什么不覆写 `GUI\Prefabs\Clan\ClanMembers.xml`：新按钮要绑 `@IsVisible` /
    /// `Command.Click="ExecuteChangeAppearance"`，而 `ClanLordItemVM` 是原版类型，
    /// **运行期加不了属性和方法**，prefab 里的绑定会在加载时找不到目标。运行时插控件只依赖
    /// 控件树（`HeroNameParent` / `TalkToHeroButton` 这些 Id），不依赖 VM 成员。
    ///
    /// 成员是谁在点的时候才取（`ClanManagementVM.ClanMembers.CurrentSelectedMember.GetHero()`），
    /// 因为 `ClanMembersVM` 每次刷新都会重建 `ClanLordItemVM`。
    ///
    /// **认数据源要按基类判**：Coop 把家族界面的数据源换成了自己的子类
    /// `GameInterface.Services.Clans.CoopClanManagementVM : ClanManagementVM`
    /// （`ClanManagementVMPatches.CreateDataSourcePrefix`），按「类型全名相等」判在联机里永远认不到。
    /// </summary>
    internal static class ClanPanelButtons
    {
        private const string HarmonyId = "MultipleFix.ClanPanelButtons";
        private const string ButtonId = "MFAppearanceButton";
        private const string PerkButtonId = "MFPerkResetButton";
        private const string HookName = "LoadMovieAux";
        private const string ClanVmTypeName =
            "TaleWorlds.CampaignSystem.ViewModelCollection.ClanManagement.ClanManagementVM";

        private static bool _installed;
        private static bool _failed;
        private static bool _shapeWarned;
        private static bool _anchorWarned;

        /// <summary>当前家族界面那个 movie 的数据源（`ClanManagementVM` 或 Coop 的子类）；点按钮时用它找选中成员。</summary>
        private static object _clanVm;

        /// <summary>数据源类型只解析一次（Coop 下实际类型是 `CoopClanManagementVM`，见下）。</summary>
        private static Type _clanVmType;
        private static bool _clanVmTypeResolved;
        private static bool _loggedUnknownClanMovie;

        public static bool Installed
        {
            get { return _installed; }
        }

        public static bool TryInstall()
        {
            if (_installed || _failed)
            {
                return _installed;
            }
            if (!MultipleFixSubModule.Cfg.AppearanceEnable && !MultipleFixSubModule.Cfg.PerkResetEnable)
            {
                _failed = true;
                Log.Info("[appearance] appearance_enable / perk_reset_enable 都关了，不装家族界面按钮");
                return false;
            }

            try
            {
                MethodInfo hook = typeof(GauntletLayer).GetMethod(
                    HookName, BindingFlags.Instance | BindingFlags.NonPublic);
                if (!IsExpectedHook(hook))
                {
                    WarnOnce("[appearance] GauntletLayer." + HookName + " 形状对不上："
                        + Describe(hook) + "（下一步重试）", ref _shapeWarned);
                    return false;
                }

                HarmonyHandle harmony = HarmonyHost.Create(HarmonyId);
                if (harmony == null)
                {
                    // 0Harmony 还没就绪（客户端要等 Coop 把它加载出来），下次 tick 再来。
                    return false;
                }

                MethodInfo postfix = typeof(ClanPanelButtons).GetMethod(
                    nameof(OnMovieLoaded), BindingFlags.Static | BindingFlags.NonPublic);
                if (postfix == null || !harmony.Patch(hook, null, postfix, null))
                {
                    _failed = true;
                    Log.Error("[appearance] 家族界面按钮的钩子打不上", null);
                    return false;
                }

                _installed = true;
                Log.Info("[appearance] 家族界面按钮已接线（改外观=" + (MultipleFixSubModule.Cfg.AppearanceEnable ? "开" : "关")
                    + " 洗点=" + (MultipleFixSubModule.Cfg.PerkResetEnable ? "开" : "关")
                    + " 钩子=GauntletLayer." + HookName + "）");
                return true;
            }
            catch (Exception e)
            {
                _failed = true;
                Log.Error("[appearance] 安装家族界面按钮补丁失败", e);
                return false;
            }
        }

        // ---- 钩子 ----

        /// <summary>`GauntletLayer.LoadMovieAux(string, ViewModel) : IGauntletMovie` 的后置。</summary>
        private static void OnMovieLoaded(ViewModel dataSource, IGauntletMovie __result)
        {
            if (dataSource == null || __result == null)
            {
                return;
            }
            if (!IsClanManagement(dataSource))
            {
                MaybeLogUnknownClanMovie(dataSource);
                return;
            }

            _clanVm = dataSource;
            Log.Info("[appearance] 认出家族界面数据源：" + SafeTypeName(dataSource));

            Widget root = __result.RootWidget;
            if (root == null)
            {
                return;
            }

            try
            {
                if (MultipleFixSubModule.Cfg.AppearanceEnable)
                {
                    InjectAppearanceButton(root);
                }
                if (MultipleFixSubModule.Cfg.PerkResetEnable)
                {
                    InjectPerkResetButton(root);
                }
            }
            catch (Exception e)
            {
                Log.Warn("[appearance] 家族界面按钮注入失败：" + e.GetType().Name + ": " + e.Message);
            }
        }

        // ---- 注入 ----

        private static void InjectAppearanceButton(Widget root)
        {
            if (root.FindChild(ButtonId, true) != null)
            {
                return;
            }

            try
            {
                ActionRowSpec spec = new ActionRowSpec
                {
                    Id = ButtonId,
                    Text = "改外观",

                    // ① 右侧「成员详情」本来就有按钮条：地点文字 + 看位置 + 传送 + 召回 + 对话。
                    //    追加到它末尾 = 和这些图标同一条水平线，绝不会压到名字/关系文字。
                    RowWidgetIds = new[] { "LastSeenLocationParent", "TalkToHeroButton" },

                    // ② 游戏改了这个按钮条的 Id 时：退回到「名字行之后新建一行」，
                    //    新建的是独立的横向 ListPanel，同样不压字。
                    AnchorWidgetIds = new[] { "HeroNameParent", "ChangeNameButton" },

                    TextBrush = "Clan.RightPanel.SubName.Text",

                    // 至少放得下三个汉字（24 号字 ≈ 72）；文字更宽按文字算，窄面板再按可用宽度压缩。
                    MinWidth = 84f
                };

                Widget button = UiActionRow.Insert(root, spec, OnButtonClick, Log.Warn);
                if (button == null)
                {
                    WarnOnce("[appearance] 家族界面里找不到可用的按钮行/锚点，按钮没插上"
                        + "（游戏改了控件 Id 就要改这里）", ref _anchorWarned);
                    return;
                }

                Log.Info("[appearance] 家族界面「改外观」按钮已注入（parent="
                    + SafeId(button.ParentWidget) + "，宽=" + button.SuggestedWidth.ToString("0.#")
                    + "，高=" + button.SuggestedHeight.ToString("0.#") + "）");
            }
            catch (Exception e)
            {
                // 按钮插不上只是少一个入口，绝不能把整个家族页拖垮。
                Log.Warn("[appearance] 家族界面按钮注入失败（家族页其它功能不受影响）："
                    + e.GetType().Name + ": " + e.Message);
            }
        }

        /// <summary>
        /// 同一行「改外观」旁边的「洗点」按钮。位置、笔刷、行/锚点都和「改外观」一样，
        /// 所以家族页换了控件树 Id 时两个按钮一起失灵、一起修。
        /// </summary>
        private static void InjectPerkResetButton(Widget root)
        {
            if (root.FindChild(PerkButtonId, true) != null)
            {
                return;
            }

            try
            {
                ActionRowSpec spec = new ActionRowSpec
                {
                    Id = PerkButtonId,
                    Text = "洗点",
                    RowWidgetIds = new[] { "LastSeenLocationParent", "TalkToHeroButton" },
                    AnchorWidgetIds = new[] { "HeroNameParent", "ChangeNameButton" },
                    TextBrush = "Clan.RightPanel.SubName.Text",

                    // 「洗点」两个字比「改外观」窄，内边距收一点，尽量别再挤压同一行里已有的按钮。
                    MinWidth = 64f,
                    PaddingHorizontal = 8f
                };

                Widget button = UiActionRow.Insert(root, spec, OnPerkResetClick, Log.Warn);
                if (button == null)
                {
                    WarnOnce("[perkreset] 家族界面里找不到可用的按钮行/锚点，「洗点」按钮没插上"
                        + "（游戏改了控件 Id 就要改这里）", ref _anchorWarned);
                    return;
                }

                Log.Info("[perkreset] 家族界面「洗点」按钮已注入（parent="
                    + SafeId(button.ParentWidget) + "，宽=" + button.SuggestedWidth.ToString("0.#")
                    + "，高=" + button.SuggestedHeight.ToString("0.#") + "）");
            }
            catch (Exception e)
            {
                Log.Warn("[perkreset] 家族界面「洗点」按钮注入失败（家族页其它功能不受影响）："
                    + e.GetType().Name + ": " + e.Message);
            }
        }

        private static void OnButtonClick(Widget widget)
        {
            try
            {
                Hero hero = CurrentMember();
                if (hero == null)
                {
                    InformationManager.DisplayMessage(new InformationMessage("先在左边选一个家族成员。"));
                    return;
                }
                if (hero.Clan != null && !ReferenceEquals(hero.Clan, Clan.PlayerClan))
                {
                    InformationManager.DisplayMessage(new InformationMessage("只能改自己家族的成员。"));
                    return;
                }
                Log.Info("[appearance] 点击「改外观」：" + hero.Name + "(" + hero.StringId + ")");
                AppearanceEditor.Open(hero, RefreshMemberList);
            }
            catch (Exception e)
            {
                Log.Error("[appearance] 点「改外观」时出错", e);
            }
        }

        /// <summary>
        /// 「洗点」要先弹确认框：清空的是这个英雄**全部**已选专长，而且要他自己去角色界面重选，
        /// 误点一下代价太大。确认之后再发命令（联机）/ 本地洗（单机）。
        /// </summary>
        private static void OnPerkResetClick(Widget widget)
        {
            try
            {
                Hero hero = CurrentMember();
                if (hero == null)
                {
                    InformationManager.DisplayMessage(new InformationMessage("先在左边选一个家族成员。"));
                    return;
                }
                if (hero.Clan != null && !ReferenceEquals(hero.Clan, Clan.PlayerClan))
                {
                    InformationManager.DisplayMessage(new InformationMessage("只能给自己家族的成员洗点。"));
                    return;
                }
                if (hero.IsDead)
                {
                    InformationManager.DisplayMessage(new InformationMessage("这个人已经不在了。"));
                    return;
                }

                int selected = PerkResetServer.CountSelectedPerks(hero);
                if (!PerkResetServer.HasAnythingToReset(hero))
                {
                    InformationManager.DisplayMessage(new InformationMessage(
                        "「" + hero.Name + "」还是初始状态，没什么可洗的。"));
                    return;
                }

                string text = "洗「" + hero.Name + "」：" + (selected > 0 ? "清空已选的 " + selected + " 个专长，" : "")
                    + "属性归 1、专精归 0，未分配点数按当前等级完整重建，技能等级和技能经验归零。\n"
                    + "角色等级不变；技能要重新练，专长练上来才能再点。";
                InformationManager.ShowInquiry(new InquiryData(
                    "洗点", text, true, true, "洗点", "取消",
                    delegate { DoPerkReset(hero); }, null, string.Empty));
            }
            catch (Exception e)
            {
                Log.Error("[perkreset] 点「洗点」时出错", e);
            }
        }

        private static void DoPerkReset(Hero hero)
        {
            if (hero == null)
            {
                return;
            }
            Log.Info("[perkreset] 玩家确认洗点：" + hero.Name + "(" + hero.StringId + ")");
            PerkResetSync.Submit(hero, RefreshMemberList);
        }

        // ---- 取选中成员 / 刷新 ----

        private static Hero CurrentMember()
        {
            object clanVm = _clanVm;
            if (clanVm == null)
            {
                return null;
            }
            object members = GetProperty(clanVm, "ClanMembers");
            if (members == null)
            {
                return null;
            }
            object selected = GetProperty(members, "CurrentSelectedMember");
            if (selected == null)
            {
                return null;
            }
            return Invoke(selected, "GetHero") as Hero;
        }

        /// <summary>写回外观之后重建成员列表，让右侧大头像跟着换（列表项是新建的 VM）。</summary>
        internal static void RefreshMemberList()
        {
            object clanVm = _clanVm;
            if (clanVm == null)
            {
                return;
            }
            object members = GetProperty(clanVm, "ClanMembers");
            if (members == null)
            {
                return;
            }
            if (!InvokeVoid(members, "RefreshMembersList"))
            {
                Log.Warn("[appearance] 刷新家族成员列表失败（RefreshMembersList 不在或抛异常）");
            }
        }

        // ---- 反射小工具 ----

        private static readonly System.Collections.Generic.Dictionary<Type, PropertyInfo> Properties =
            new System.Collections.Generic.Dictionary<Type, PropertyInfo>();

        private static object GetProperty(object target, string name)
        {
            if (target == null)
            {
                return null;
            }
            Type type = target.GetType();
            PropertyInfo property;
            if (!Properties.TryGetValue(type, out property) || property == null || property.Name != name)
            {
                property = type.GetProperty(name, BindingFlags.Instance | BindingFlags.Public);
                if (property != null)
                {
                    Properties[type] = property;
                }
            }
            if (property == null)
            {
                return null;
            }
            try
            {
                return property.GetValue(target, null);
            }
            catch (Exception e)
            {
                Log.Warn("[appearance] 读 " + type.Name + "." + name + " 失败：" + e.Message);
                return null;
            }
        }

        private static object Invoke(object target, string method)
        {
            if (target == null)
            {
                return null;
            }
            try
            {
                MethodInfo info = target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.Public);
                return info == null ? null : info.Invoke(target, null);
            }
            catch (Exception e)
            {
                Log.Warn("[appearance] 调 " + target.GetType().Name + "." + method + " 失败：" + e.Message);
                return null;
            }
        }

        private static bool InvokeVoid(object target, string method)
        {
            if (target == null)
            {
                return false;
            }
            try
            {
                MethodInfo info = target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.Public);
                if (info == null)
                {
                    return false;
                }
                info.Invoke(target, null);
                return true;
            }
            catch (Exception e)
            {
                Log.Warn("[appearance] 调 " + target.GetType().Name + "." + method + " 失败：" + e.Message);
                return false;
            }
        }

        // ---- 形状校验与日志 ----

        private static bool IsClanManagement(object dataSource)
        {
            if (dataSource == null)
            {
                return false;
            }

            // 一定要按「基类」判：Coop 把家族界面的数据源换成了自己的子类
            // `GameInterface.Services.Clans.CoopClanManagementVM : ClanManagementVM`
            // （`ClanManagementVMPatches.CreateDataSourcePrefix` 直接 `return false` 并替换返回值）。
            // 2026-11-29 第一版就是按「类型全名相等」判的，所以在联机里永远认不到。
            if (!_clanVmTypeResolved)
            {
                _clanVmTypeResolved = true;
                _clanVmType = FindType(ClanVmTypeName);
            }
            if (_clanVmType != null)
            {
                try
                {
                    if (_clanVmType.IsInstanceOfType(dataSource))
                    {
                        return true;
                    }
                }
                catch
                {
                    // 忽略：下面按名字兜底。
                }
            }

            // 类型还没解析到（程序集没加载完）时按名字兜底。
            string name = SafeTypeName(dataSource);
            return name == "ClanManagementVM" || name == "CoopClanManagementVM";
        }

        /// <summary>认不出来、但名字里带 Clan 的 movie 打一行日志（游戏/Coop 换类名时靠它定位）。</summary>
        private static void MaybeLogUnknownClanMovie(object dataSource)
        {
            if (_loggedUnknownClanMovie)
            {
                return;
            }
            string name = SafeTypeName(dataSource);
            if (name.IndexOf("Clan", StringComparison.OrdinalIgnoreCase) < 0)
            {
                return;
            }
            _loggedUnknownClanMovie = true;
            Log.Info("[appearance] 家族界面 movie 的数据源没认出来：" + name + "（按钮不会出现）");
        }

        private static string SafeTypeName(object instance)
        {
            try
            {
                return instance == null ? "<null>" : (instance.GetType().FullName ?? instance.GetType().Name);
            }
            catch
            {
                return "<unknown>";
            }
        }

        private static Type FindType(string fullName)
        {
            try
            {
                System.Reflection.Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
                for (int i = 0; i < assemblies.Length; i++)
                {
                    try
                    {
                        Type type = assemblies[i].GetType(fullName, false);
                        if (type != null)
                        {
                            return type;
                        }
                    }
                    catch
                    {
                        // 个别程序集读元数据会抛，跳过。
                    }
                }
            }
            catch
            {
                // ignore
            }
            return null;
        }

        private static bool IsExpectedHook(MethodInfo method)
        {
            if (method == null)
            {
                return false;
            }
            ParameterInfo[] parameters = method.GetParameters();
            return parameters.Length == 2
                && parameters[0].ParameterType == typeof(string)
                && parameters[1].ParameterType == typeof(ViewModel)
                && method.ReturnType == typeof(IGauntletMovie);
        }

        private static string Describe(MethodInfo method)
        {
            if (method == null)
            {
                return "<未找到>";
            }
            return method.ReturnType.Name + " " + method.Name + "(" + method.GetParameters().Length + " params)";
        }

        private static string SafeId(Widget widget)
        {
            try
            {
                return string.IsNullOrEmpty(widget.Id) ? widget.GetType().Name : widget.Id;
            }
            catch
            {
                return "<widget>";
            }
        }

        private static void WarnOnce(string message, ref bool flag)
        {
            if (flag)
            {
                return;
            }
            flag = true;
            Log.Warn(message);
        }
    }
}
