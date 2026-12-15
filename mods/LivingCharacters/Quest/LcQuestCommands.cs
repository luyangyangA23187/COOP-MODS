using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using CoopBridge;
using CoopQuest;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Library;

namespace LivingCharacters
{
    /// <summary>CoopQuest 的控制台调试入口；需要修改任务状态的命令只在服务端执行。</summary>
    internal static class LcQuestCommands
    {
        private const string Group = "coop.debug.quest";
        private static bool _collected;

        internal static void Collect()
        {
            if (_collected)
            {
                return;
            }

            try
            {
                CommandLineFunctionality.CollectCommandLineFunctions();
                _collected = true;
                Log.Info("[quest] 控制台指令已注册 group=" + Group
                    + " hasHelp=" + (CommandLineFunctionality.HasFunctionForCommand(Group + ".help") ? "yes" : "no"));
            }
            catch (Exception e)
            {
                Log.Warn("[quest] 控制台指令注册失败: " + e.Message);
            }
        }

        [CommandLineFunctionality.CommandLineArgumentFunction("help", Group)]
        public static string Help(List<string> args)
        {
            return Run("help", () =>
                "coop.debug.quest 调试命令：\n" +
                "  coop.debug.quest.help\n" +
                "  coop.debug.quest.defs\n" +
                "  coop.debug.quest.list [heroId]\n" +
                "  coop.debug.quest.heroes [filter]\n" +
                "  coop.debug.quest.give <heroId> <questId> [giverHeroId]\n" +
                "  coop.debug.quest.progress <heroId> <questId> <current>\n" +
                "  coop.debug.quest.complete <heroId> <questId>\n" +
                "  coop.debug.quest.cancel <heroId> <questId>\n" +
                "  coop.debug.quest.reload\n" +
                "示例：coop.debug.quest.give Player " + LcQuests.DemoQuestId + "\n" +
                "写操作只能在服务端控制台执行。");
        }

        [CommandLineFunctionality.CommandLineArgumentFunction("defs", Group)]
        public static string Defs(List<string> args)
        {
            return Run("defs", () =>
            {
                QuestDefinition[] definitions = QuestApi.GetDefinitions();
                if (definitions.Length == 0)
                {
                    return "没有已注册的任务定义";
                }

                StringBuilder sb = new StringBuilder();
                sb.Append("已注册任务 ").Append(definitions.Length).Append(" 个：");
                for (int i = 0; i < definitions.Length; i++)
                {
                    QuestDefinition d = definitions[i];
                    sb.Append("\n  id=").Append(d.Id)
                        .Append(" max=").Append(d.MaxProgress)
                        .Append(" title=").Append(d.Title);
                }

                return sb.ToString();
            });
        }

        [CommandLineFunctionality.CommandLineArgumentFunction("list", Group)]
        public static string ListQuests(List<string> args)
        {
            return Run("list", () =>
            {
                if (!Env.IsServer)
                {
                    return "任务状态在服务端，请在服务端控制台执行；客户端可用 defs 查看已注册任务。";
                }

                string heroId = null;
                string rawHero;
                if (TryArg(args, 0, out rawHero))
                {
                    heroId = QuestStore.CleanId(rawHero);
                    if (heroId.Length == 0)
                    {
                        return "英雄 Id 非法：" + rawHero;
                    }
                }

                QuestRecord[] records = QuestApi.GetRecords(heroId);
                if (records.Length == 0)
                {
                    return heroId == null ? "没有进行中的任务" : "该英雄没有进行中的任务：" + heroId;
                }

                StringBuilder sb = new StringBuilder();
                sb.Append("进行中任务 ").Append(records.Length).Append(" 条");
                if (heroId != null)
                {
                    sb.Append("（hero=").Append(heroId).Append("）");
                }
                for (int i = 0; i < records.Length; i++)
                {
                    QuestRecord rec = records[i];
                    sb.Append("\n  hero=").Append(rec.HeroId)
                        .Append(" quest=").Append(rec.QuestId)
                        .Append(" progress=").Append(rec.Current).Append('/').Append(rec.Max);
                    if (!string.IsNullOrEmpty(rec.GiverHeroId))
                    {
                        sb.Append(" giver=").Append(rec.GiverHeroId);
                    }
                    sb.Append(" title=").Append(rec.Title);
                }

                return sb.ToString();
            });
        }

        [CommandLineFunctionality.CommandLineArgumentFunction("heroes", Group)]
        public static string ListHeroes(List<string> args)
        {
            return Run("heroes", () =>
            {
                if (Campaign.Current == null)
                {
                    return "当前不在战役中";
                }

                string filter = args != null && args.Count > 0 ? string.Join(" ", args.ToArray()).Trim() : null;
                List<Hero> matches = new List<Hero>();
                foreach (Hero hero in Hero.AllAliveHeroes)
                {
                    if (hero == null)
                    {
                        continue;
                    }
                    string id = hero.StringId ?? string.Empty;
                    if (string.IsNullOrEmpty(filter))
                    {
                        if (id.StartsWith("Player", StringComparison.Ordinal))
                        {
                            matches.Add(hero);
                        }
                        continue;
                    }

                    string name = string.Empty;
                    try
                    {
                        name = hero.Name == null ? string.Empty : hero.Name.ToString();
                    }
                    catch
                    {
                        // ignore
                    }
                    if (id.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0
                        || name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        matches.Add(hero);
                    }
                }

                if (matches.Count == 0)
                {
                    return filter == null ? "没有找到 Player 系英雄；可用 heroes <名字或Id片段> 搜索" : "没有匹配的英雄：" + filter;
                }

                matches.Sort((a, b) =>
                {
                    bool ap = (a.StringId ?? string.Empty).StartsWith("Player", StringComparison.Ordinal);
                    bool bp = (b.StringId ?? string.Empty).StartsWith("Player", StringComparison.Ordinal);
                    if (ap != bp)
                    {
                        return ap ? -1 : 1;
                    }
                    return string.CompareOrdinal(a.StringId, b.StringId);
                });

                int limit = Math.Min(matches.Count, 40);
                StringBuilder sb = new StringBuilder();
                sb.Append("匹配英雄 ").Append(matches.Count).Append(" 个");
                for (int i = 0; i < limit; i++)
                {
                    Hero hero = matches[i];
                    string name = string.Empty;
                    try
                    {
                        name = hero.Name == null ? string.Empty : hero.Name.ToString();
                    }
                    catch
                    {
                        // ignore
                    }
                    sb.Append("\n  id=").Append(hero.StringId).Append(" name=").Append(name);
                }
                if (matches.Count > limit)
                {
                    sb.Append("\n  ...仅显示前 ").Append(limit).Append(" 个，可用 filter 缩小范围");
                }

                return sb.ToString();
            });
        }

        [CommandLineFunctionality.CommandLineArgumentFunction("give", Group)]
        public static string Give(List<string> args)
        {
            return Run("give", () =>
            {
                if (!Env.IsServer)
                {
                    return "派发任务只能在服务端控制台执行。";
                }

                string heroRaw;
                string questRaw;
                if (!TryArg(args, 0, out heroRaw) || !TryArg(args, 1, out questRaw))
                {
                    return "用法：coop.debug.quest.give <heroId> <questId> [giverHeroId]";
                }

                string heroId = QuestStore.CleanId(heroRaw);
                string questId = QuestStore.CleanId(questRaw);
                if (heroId.Length == 0)
                {
                    return "英雄 Id 非法：" + heroRaw;
                }
                if (questId.Length == 0)
                {
                    return "任务 Id 非法：" + questRaw;
                }

                QuestDefinition definition;
                if (!QuestApi.TryGetDefinition(questId, out definition))
                {
                    return "任务未注册：" + questId + "（用 defs 查看）";
                }
                if (QuestApi.Has(heroId, questId))
                {
                    return "任务已存在：hero=" + heroId + " quest=" + questId;
                }

                string giverRaw;
                string giverId = TryArg(args, 2, out giverRaw) ? QuestStore.CleanId(giverRaw) : null;
                if (giverId != null && giverId.Length == 0)
                {
                    return "发布者 Id 非法：" + giverRaw;
                }

                if (!QuestApi.Assign(heroId, questId, giverId))
                {
                    return "派发失败：hero=" + heroId + " quest=" + questId + "（可能已达数量上限，详见服务端日志）";
                }

                return "已派发：hero=" + heroId + " quest=" + questId
                    + " max=" + definition.MaxProgress + " title=" + definition.Title;
            });
        }

        [CommandLineFunctionality.CommandLineArgumentFunction("progress", Group)]
        public static string SetProgress(List<string> args)
        {
            return Run("progress", () =>
            {
                if (!Env.IsServer)
                {
                    return "修改任务进度只能在服务端控制台执行。";
                }

                string heroRaw;
                string questRaw;
                string currentRaw;
                if (!TryArg(args, 0, out heroRaw) || !TryArg(args, 1, out questRaw) || !TryArg(args, 2, out currentRaw))
                {
                    return "用法：coop.debug.quest.progress <heroId> <questId> <current>";
                }

                string heroId = QuestStore.CleanId(heroRaw);
                string questId = QuestStore.CleanId(questRaw);
                if (heroId.Length == 0 || questId.Length == 0)
                {
                    return "英雄或任务 Id 非法";
                }

                int current;
                if (!int.TryParse(currentRaw, NumberStyles.Integer, CultureInfo.InvariantCulture, out current))
                {
                    return "进度必须是整数：" + currentRaw;
                }
                if (!QuestApi.Has(heroId, questId))
                {
                    return "任务不存在：hero=" + heroId + " quest=" + questId;
                }

                bool changed = QuestApi.SetProgress(heroId, questId, current);
                QuestRecord rec = FindRecord(heroId, questId);
                string progress = rec == null ? "?" : rec.Current + "/" + rec.Max;
                if (!changed)
                {
                    return "进度未变化：hero=" + heroId + " quest=" + questId + " progress=" + progress;
                }

                return "已更新进度：hero=" + heroId + " quest=" + questId + " progress=" + progress;
            });
        }

        [CommandLineFunctionality.CommandLineArgumentFunction("complete", Group)]
        public static string Complete(List<string> args)
        {
            return Remove("complete", args);
        }

        [CommandLineFunctionality.CommandLineArgumentFunction("cancel", Group)]
        public static string Cancel(List<string> args)
        {
            return Remove("cancel", args);
        }

        private static string Remove(string commandName, List<string> args)
        {
            return Run(commandName, () =>
            {
                if (!Env.IsServer)
                {
                    return "移除任务只能在服务端控制台执行。";
                }

                string heroRaw;
                string questRaw;
                if (!TryArg(args, 0, out heroRaw) || !TryArg(args, 1, out questRaw))
                {
                    return "用法：coop.debug.quest." + commandName + " <heroId> <questId>";
                }

                string heroId = QuestStore.CleanId(heroRaw);
                string questId = QuestStore.CleanId(questRaw);
                if (heroId.Length == 0 || questId.Length == 0)
                {
                    return "英雄或任务 Id 非法";
                }
                if (!QuestApi.Has(heroId, questId))
                {
                    return "任务不存在：hero=" + heroId + " quest=" + questId;
                }
                if (!QuestApi.Complete(heroId, questId))
                {
                    return "移除任务失败：hero=" + heroId + " quest=" + questId;
                }

                return (commandName == "cancel" ? "已取消：" : "已完成：")
                    + "hero=" + heroId + " quest=" + questId;
            });
        }

        [CommandLineFunctionality.CommandLineArgumentFunction("reload", Group)]
        public static string Reload(List<string> args)
        {
            return Run("reload", () =>
            {
                if (!Env.IsServer)
                {
                    return "重新加载任务状态只能在服务端控制台执行。";
                }
                if (!QuestApi.Reload())
                {
                    return "重新加载失败（当前不在战役或任务层未初始化）";
                }

                return "已重新加载任务状态：campaign=" + QuestApi.CurrentCampaignId
                    + " 条数=" + QuestApi.GetRecords().Length;
            });
        }

        private static string Run(string commandName, Func<string> action)
        {
            try
            {
                return action();
            }
            catch (Exception e)
            {
                Log.Warn("[quest] 控制台命令 " + commandName + " 失败: " + e.Message);
                return "命令失败：" + e.Message;
            }
        }

        private static bool TryArg(List<string> args, int index, out string value)
        {
            value = null;
            if (args == null || index >= args.Count)
            {
                return false;
            }

            value = (args[index] ?? string.Empty).Trim();
            return value.Length > 0;
        }

        private static QuestRecord FindRecord(string heroId, string questId)
        {
            QuestRecord[] records = QuestApi.GetRecords(heroId);
            for (int i = 0; i < records.Length; i++)
            {
                if (string.Equals(records[i].QuestId, questId, StringComparison.Ordinal))
                {
                    return records[i];
                }
            }

            return null;
        }
    }
}
