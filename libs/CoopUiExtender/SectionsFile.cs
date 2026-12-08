// ui_sections.json 的读取与渲染：把「分区 / 行 / 单元格」从编译期搬到数据文件，
// 于是改布局、改文案、调顺序不用重编译，配合 CoopUiExtender.Reload() 就是游戏内热更新。
//
// 设计约束（很重要）：
//   * JSON 只描述**显示什么、排成什么样**，不描述"怎么算" —— 数值来自业务方通过
//     ExtenderOptions.ResolveValue 注册的占位符（{traits}、{aggression} …），
//     条件来自 ResolveCondition（aiEnabled、showNumbers …）。计算逻辑仍然在 C# 里，
//     所以改坏了 JSON 最多是显示不对，不会把模组/存档弄坏。
//   * 本文件不引用任何 TaleWorlds 类型：可以在离线自检里直接调 ParseFile/ParseText。
//   * 占位符取不到值（resolver 返回 null）= 整行隐藏。这是有意的：JSON 可以写
//     "有就显示、没有就不占地方"，不用为每一种空态再写一个条件。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace CoopUiExtender
{
    /// <summary>一份 ui_sections.json 的解析结果。<see cref="Error"/> 为 null 表示成功。</summary>
    public sealed class UiSectionFile
    {
        public string Path = string.Empty;

        /// <summary>解析失败的原因（带行列号）。成功时为 null。</summary>
        public string Error;

        /// <summary>解析出来的分区（已经是可以直接交给 <see cref="CoopUiExtender.Add"/> 的 SectionSpec）。</summary>
        public List<SectionSpec> Sections = new List<SectionSpec>();

        /// <summary>不致命的问题（某个键拼错、未知的 page/anchor/kind），会进日志但不影响其它分区。</summary>
        public List<string> Warnings = new List<string>();

        public bool Ok
        {
            get { return Error == null; }
        }

        public int Count
        {
            get { return Sections.Count; }
        }
    }

    /// <summary>
    /// ui_sections.json 的解析入口。schema 见 <c>libs\CoopUiExtender\README.md</c>「界面热更新」。
    ///
    /// 例子：
    /// <code>
    /// {
    ///   "sections": [{
    ///     "id": "living.traits", "title": "人格倾向", "page": "hero", "order": 10,
    ///     "anchor": "encyclopedia.betweenInfoAndAllies",
    ///     "rows": [
    ///       { "kind": "kv", "label": "性情", "value": "{traits}" },
    ///       { "kind": "row", "cells": [
    ///           { "label": "攻", "value": "{aggression}", "when": "showNumbers" }]},
    ///       { "kind": "subheader", "text": "决策倾向", "when": "aiEnabled" },
    ///       { "kind": "line", "text": "…" },
    ///       { "kind": "hint", "text": "没有数据" },
    ///       { "kind": "spacer" }
    ///     ]
    ///   }]
    /// }
    /// </code>
    /// </summary>
    public static class UiSections
    {
        // ---- 锚点别名（写 JSON 时用短名） ----

        public const string AnchorBetweenInfoAndAllies = "encyclopedia.betweenInfoAndAllies";
        public const string AnchorAfterIntro = "encyclopedia.afterIntro";

        // ---- 页面别名 ----

        public const string PageHero = "hero";

        private const string ClanEncyclopediaPageVm =
            "TaleWorlds.CampaignSystem.ViewModelCollection.Encyclopedia.Pages.EncyclopediaClanPageVM";

        private const string ClanManagementVm =
            "TaleWorlds.CampaignSystem.ViewModelCollection.ClanManagement.ClanManagementVM";

        /// <summary>从文件读。文件不存在/读不出来 → <see cref="UiSectionFile.Error"/> 有值，不抛。</summary>
        public static UiSectionFile ParseFile(string path, ExtenderOptions options)
        {
            string json;
            try
            {
                json = File.ReadAllText(path, Encoding.UTF8);
            }
            catch (Exception e)
            {
                return new UiSectionFile
                {
                    Path = path ?? string.Empty,
                    Error = "读不了 " + (path ?? "<null>") + "：" + e.GetType().Name + ": " + e.Message
                };
            }

            UiSectionFile result = ParseText(json, options);
            result.Path = path ?? string.Empty;
            return result;
        }

        /// <summary>从字符串读（自检 / 测试用）。</summary>
        public static UiSectionFile ParseText(string json, ExtenderOptions options)
        {
            UiSectionFile result = new UiSectionFile();
            object root;
            try
            {
                root = JsonLite.Parse(json);
            }
            catch (FormatException e)
            {
                result.Error = "JSON 语法错误：" + e.Message;
                return result;
            }

            Dictionary<string, object> rootObject = JsonLite.AsObject(root);
            if (rootObject == null)
            {
                result.Error = "顶层必须是一个对象（{\"sections\": [...]}）";
                return result;
            }

            object sectionsValue;
            if (!rootObject.TryGetValue("sections", out sectionsValue))
            {
                result.Error = "缺少 \"sections\" 数组";
                return result;
            }

            List<object> sections = JsonLite.AsArray(sectionsValue);
            if (sections == null)
            {
                result.Error = "\"sections\" 必须是数组";
                return result;
            }

            for (int i = 0; i < sections.Count; i++)
            {
                Dictionary<string, object> section = JsonLite.AsObject(sections[i]);
                if (section == null)
                {
                    result.Warnings.Add("sections[" + i + "] 不是对象，已跳过");
                    continue;
                }

                SectionSpec spec = CreateSpec(section, options, result.Warnings, i);
                if (spec != null)
                {
                    result.Sections.Add(spec);
                }
            }

            return result;
        }

        // ---- 建 spec ----

        private static SectionSpec CreateSpec(Dictionary<string, object> section, ExtenderOptions options,
            List<string> warnings, int index)
        {
            string id = JsonLite.Str(section, "id");
            string title = JsonLite.Str(section, "title");
            if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(title))
            {
                warnings.Add("sections[" + index + "] 缺 id 或 title，已跳过");
                return null;
            }

            string pageType = ResolvePageType(JsonLite.Str(section, "page"), warnings, id);
            if (pageType == null)
            {
                return null;
            }

            SectionSpec spec = new SectionSpec
            {
                Id = id.Trim(),
                Title = title,
                Order = (int)JsonLite.Num(section, "order", 100),
                PageTypeName = pageType,
                Enabled = JsonLite.Bool(section, "enabled", true),
                Anchor = ResolveAnchor(section, warnings, id)
            };

            Dictionary<string, object> definition = section;
            spec.Build = delegate(SectionContext context)
            {
                BuildRows(definition, context, options);
            };

            return spec;
        }

        private static string ResolvePageType(string page, List<string> warnings, string id)
        {
            if (string.IsNullOrEmpty(page))
            {
                return SectionSpec.EncyclopediaHeroPage;
            }

            switch (page.Trim().ToLowerInvariant())
            {
                case "hero":
                case "encyclopedia.hero":
                    return SectionSpec.EncyclopediaHeroPage;
                case "clan":
                case "encyclopedia.clan":
                    return ClanEncyclopediaPageVm;
                case "clanmanagement":
                case "clan.management":
                    return ClanManagementVm;
            }

            if (page.IndexOf('.') >= 0)
            {
                return page.Trim();
            }

            warnings.Add("分区 " + id + " 的 page=\"" + page + "\" 不认识（可用 hero/clan/clanManagement 或类型全名），已跳过");
            return null;
        }

        private static AnchorSpec ResolveAnchor(Dictionary<string, object> section, List<string> warnings, string id)
        {
            object value;
            if (!section.TryGetValue("anchor", out value) || value == null)
            {
                return AnchorSpec.EncyclopediaBetweenInfoAndAllies();
            }

            string name = value as string;
            if (name != null)
            {
                string normalized = name.Trim().ToLowerInvariant();
                if (normalized == "encyclopedia.betweeninfoandallies" || normalized == "betweeninfoandallies"
                    || normalized == "info-and-allies" || normalized == "default")
                {
                    return AnchorSpec.EncyclopediaBetweenInfoAndAllies();
                }
                if (normalized == "encyclopedia.afterintro" || normalized == "afterintro"
                    || normalized == "after-intro")
                {
                    return AnchorSpec.EncyclopediaAfterIntro();
                }
                warnings.Add("分区 " + id + " 的 anchor=\"" + name + "\" 不认识，用默认锚点");
                return AnchorSpec.EncyclopediaBetweenInfoAndAllies();
            }

            // 显式四级退让：{"after": [...], "before": [...], "brush": [...], "containers": [...]}
            Dictionary<string, object> custom = JsonLite.AsObject(value);
            if (custom == null)
            {
                warnings.Add("分区 " + id + " 的 anchor 既不是字符串也不是对象，用默认锚点");
                return AnchorSpec.EncyclopediaBetweenInfoAndAllies();
            }

            return new AnchorSpec
            {
                AfterWidgetIds = Strings(custom, "after"),
                BeforeWidgetIds = Strings(custom, "before"),
                BrushPrefixes = Strings(custom, "brush"),
                WidgetIds = Strings(custom, "containers")
            };
        }

        private static string[] Strings(Dictionary<string, object> obj, string key)
        {
            object value;
            if (!obj.TryGetValue(key, out value))
            {
                return null;
            }
            List<object> list = JsonLite.AsArray(value);
            if (list == null)
            {
                string single = value as string;
                return single == null ? null : new[] { single };
            }
            List<string> result = new List<string>(list.Count);
            for (int i = 0; i < list.Count; i++)
            {
                string text = list[i] as string;
                if (!string.IsNullOrEmpty(text))
                {
                    result.Add(text);
                }
            }
            return result.Count == 0 ? null : result.ToArray();
        }

        // ---- 把 JSON 行翻译成 SectionContext ----

        private static void BuildRows(Dictionary<string, object> section, SectionContext context, ExtenderOptions options)
        {
            object rowsValue;
            if (!section.TryGetValue("rows", out rowsValue))
            {
                return;
            }

            List<object> rows = JsonLite.AsArray(rowsValue);
            if (rows == null)
            {
                return;
            }

            SectionPage page = new SectionPage
            {
                ViewModel = context.ViewModel,
                Obj = context.PageObject,
                Key = context.Key
            };

            string defaultKind = JsonLite.Str(section, "rowKind", "kv");

            for (int i = 0; i < rows.Count; i++)
            {
                string warning;
                Dictionary<string, object> row = JsonLite.AsObject(rows[i]);
                if (row == null)
                {
                    // "rows": ["纯文本"] 这种简写。
                    string plain = rows[i] as string;
                    if (plain != null)
                    {
                        string text = ResolveText(plain, page, options);
                        if (text != null)
                        {
                            context.Line(text);
                        }
                    }
                    continue;
                }

                if (!Condition(JsonLite.Str(row, "when"), page, options))
                {
                    continue;
                }

                string kind = JsonLite.Str(row, "kind", defaultKind);
                if (kind == null)
                {
                    kind = defaultKind;
                }

                if (BuildRow(kind.Trim().ToLowerInvariant(), row, page, context, options, out warning))
                {
                    continue;
                }

                if (!string.IsNullOrEmpty(warning))
                {
                    context.Hint("· " + warning);
                }
            }
        }

        private static bool BuildRow(string kind, Dictionary<string, object> row, SectionPage page,
            SectionContext context, ExtenderOptions options, out string warning)
        {
            warning = null;
            switch (kind)
            {
                case "kv":
                case "keyvalue":
                {
                    string label = ResolveText(JsonLite.Str(row, "label"), page, options);
                    string value = ResolveText(JsonLite.Str(row, "value"), page, options);
                    if (value == null)
                    {
                        return true; // 值取不到 = 整行隐藏
                    }
                    context.KeyValue(label ?? string.Empty, value);
                    return true;
                }

                case "row":
                case "cells":
                {
                    List<object> cells = JsonLite.AsArray(GetValue(row, "cells"));
                    if (cells == null || cells.Count == 0)
                    {
                        warning = "row 没有 cells";
                        return false;
                    }
                    List<Cell> built = new List<Cell>(cells.Count);
                    for (int i = 0; i < cells.Count; i++)
                    {
                        Dictionary<string, object> cell = JsonLite.AsObject(cells[i]);
                        if (cell == null)
                        {
                            continue;
                        }
                        if (!Condition(JsonLite.Str(cell, "when"), page, options))
                        {
                            continue;
                        }
                        string value = ResolveText(JsonLite.Str(cell, "value"), page, options);
                        if (value == null)
                        {
                            continue;
                        }
                        string label = ResolveText(JsonLite.Str(cell, "label"), page, options);
                        Cell builtCell = string.IsNullOrEmpty(label)
                            ? Cell.Plain(value, ParseStyle(JsonLite.Str(cell, "style"), TextStyle.Value))
                            : new Cell(label, value,
                                ParseStyle(JsonLite.Str(cell, "labelStyle"), TextStyle.Label),
                                ParseStyle(JsonLite.Str(cell, "style"), TextStyle.Value));
                        builtCell.Width = (float)JsonLite.Num(cell, "width", 0);
                        built.Add(builtCell);
                    }
                    if (built.Count > 0)
                    {
                        context.Row(built.ToArray());
                    }
                    return true;
                }

                case "line":
                case "text":
                {
                    string text = ResolveText(JsonLite.Str(row, "text"), page, options);
                    if (text != null)
                    {
                        context.Line(text);
                    }
                    return true;
                }

                case "hint":
                {
                    string text = ResolveText(JsonLite.Str(row, "text"), page, options);
                    if (text != null)
                    {
                        context.Hint(text);
                    }
                    return true;
                }

                case "subheader":
                case "header":
                {
                    string text = ResolveText(JsonLite.Str(row, "text"), page, options);
                    if (text != null)
                    {
                        context.SubHeader(text);
                    }
                    return true;
                }

                case "spacer":
                case "space":
                    context.Spacer();
                    return true;

                default:
                    warning = "未知的 kind=\"" + kind + "\"（可用 kv/row/line/hint/subheader/spacer）";
                    return false;
            }
        }

        private static object GetValue(Dictionary<string, object> obj, string key)
        {
            object value;
            return obj.TryGetValue(key, out value) ? value : null;
        }

        private static TextStyle ParseStyle(string name, TextStyle fallback)
        {
            if (string.IsNullOrEmpty(name))
            {
                return fallback;
            }
            switch (name.Trim().ToLowerInvariant())
            {
                case "body": return TextStyle.Body;
                case "label": return TextStyle.Label;
                case "value": return TextStyle.Value;
                case "hint": return TextStyle.Hint;
                case "subheader": return TextStyle.SubHeader;
                default: return fallback;
            }
        }

        // ---- 占位符与条件 ----

        /// <summary>把 "性情：{traits}" 这类模板里的 {token} 换成 resolver 给的值；任何一个 token 取不到就返回 null。</summary>
        private static string ResolveText(string template, SectionPage page, ExtenderOptions options)
        {
            if (template == null)
            {
                return null;
            }
            if (template.IndexOf('{') < 0)
            {
                return template;
            }

            StringBuilder sb = new StringBuilder(template.Length + 16);
            int index = 0;
            while (index < template.Length)
            {
                char c = template[index];
                if (c == '{' && index + 1 < template.Length && template[index + 1] == '{')
                {
                    sb.Append('{');
                    index += 2;
                    continue;
                }

                if (c != '{')
                {
                    sb.Append(c);
                    index++;
                    continue;
                }

                int close = template.IndexOf('}', index + 1);
                if (close < 0)
                {
                    sb.Append(c);
                    index++;
                    continue;
                }

                string token = template.Substring(index + 1, close - index - 1);
                string resolved = ResolveToken(token, page, options);
                if (resolved == null)
                {
                    return null;
                }
                sb.Append(resolved);
                index = close + 1;
            }

            return sb.ToString();
        }

        private static string ResolveToken(string token, SectionPage page, ExtenderOptions options)
        {
            if (options == null || options.ResolveValue == null)
            {
                return "{" + token + "}"; // 没接线时原样显示，方便一眼看出漏了哪个占位符
            }
            try
            {
                return options.ResolveValue(page, token);
            }
            catch
            {
                return null;
            }
        }

        private static bool Condition(string name, SectionPage page, ExtenderOptions options)
        {
            if (string.IsNullOrEmpty(name))
            {
                return true;
            }
            if (options == null || options.ResolveCondition == null)
            {
                return false;
            }
            try
            {
                return options.ResolveCondition(page, name);
            }
            catch
            {
                return false;
            }
        }

        internal static string Format(double value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }
    }
}
