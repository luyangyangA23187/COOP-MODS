using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;

namespace CoopFamily
{
    /// <summary>
    /// 从 CoopData\mod-config.json 的 "familyRules" 段读取全部配置。
    /// 这一段是本模组自己定义的，Coop 不认识也不会改动它（和 XpMultiplier 的
    /// "xpMultiplier" 段同一套路），管理器补丁以后可以往这里写值做可视化。
    /// </summary>
    internal static class CoopConfig
    {
        private const string SectionName = "\"familyRules\"";

        public static string ResolvedPath { get; private set; }

        // 同一进程内 Coop 可能会改写 BANNERLORD_USER_DIR（实测：OnSubModuleLoad 时是
        // 管理器给的沙盒目录，OnGameInitializationFinished 时又变成了文档目录），
        // 结果配置来源和 CoopData 目录会在两次调用之间来回跳。这里把第一次解析到的
        // 结果钉住，保证整个进程用同一份配置、同一个日志/自检目录。
        private static string _dataDir;
        private static string _preferredPath;

        /// <summary>把配置套用到 target。返回是否至少读到一个键。</summary>
        public static bool TryApply(Config target)
        {
            foreach (string path in Candidates())
            {
                try
                {
                    if (string.IsNullOrEmpty(path) || !File.Exists(path))
                    {
                        continue;
                    }

                    string text = File.ReadAllText(path);

                    string body;
                    if (!TryExtractSection(text, out body))
                    {
                        continue;
                    }

                    if (ApplyValues(body, target))
                    {
                        ResolvedPath = path;
                        _preferredPath = path;
                        return true;
                    }
                }
                catch (Exception e)
                {
                    Log.Warn("读取 familyRules 失败 (" + path + "): " + e.Message);
                }
            }

            return false;
        }

        /// <summary>找到 CoopData 目录（日志就写在这里）。结果在进程内固定。</summary>
        public static string ResolveCoopDataDir()
        {
            if (!string.IsNullOrEmpty(_dataDir) && Directory.Exists(_dataDir))
            {
                return _dataDir;
            }

            string resolved = ResolveCoopDataDirFresh();
            if (!string.IsNullOrEmpty(resolved))
            {
                _dataDir = resolved;
            }
            return resolved;
        }

        private static string ResolveCoopDataDirFresh()
        {
            string coopDataDir = SafeGetEnv("COOP_DATA_DIR");
            if (!string.IsNullOrEmpty(coopDataDir) && Directory.Exists(coopDataDir))
            {
                return coopDataDir;
            }

            string userDir = SafeGetEnv("BANNERLORD_USER_DIR");
            if (!string.IsNullOrEmpty(userDir))
            {
                string parent = SafeParent(userDir);
                if (!string.IsNullOrEmpty(parent) && File.Exists(Path.Combine(parent, "mod-config.json")))
                {
                    return parent;
                }
            }

            try
            {
                string documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                if (!string.IsNullOrEmpty(documents))
                {
                    string guess = Path.Combine(documents, "Mount and Blade II Bannerlord", "CoopData");
                    if (Directory.Exists(guess))
                    {
                        return guess;
                    }
                }
            }
            catch
            {
                // ignore
            }

            return null;
        }

        private static IEnumerable<string> Candidates()
        {
            List<string> list = new List<string>();

            // 上一次成功解析到的那份优先：Coop 改写环境变量后不能让配置来源换文件
            if (!string.IsNullOrEmpty(_preferredPath))
            {
                list.Add(_preferredPath);
            }

            string coopDataDir = SafeGetEnv("COOP_DATA_DIR");
            if (!string.IsNullOrEmpty(coopDataDir))
            {
                list.Add(Path.Combine(coopDataDir, "mod-config.json"));
            }

            // 管理器把 BANNERLORD_USER_DIR 指向 ...\CoopData\DedicatedServer，配置在上一级
            string userDir = SafeGetEnv("BANNERLORD_USER_DIR");
            if (!string.IsNullOrEmpty(userDir))
            {
                string parent = SafeParent(userDir);
                if (!string.IsNullOrEmpty(parent))
                {
                    list.Add(Path.Combine(parent, "mod-config.json"));
                }
                list.Add(Path.Combine(userDir, "mod-config.json"));
            }

            // 已经钉住了数据目录的话，优先用它的配置
            if (!string.IsNullOrEmpty(_dataDir))
            {
                list.Add(Path.Combine(_dataDir, "mod-config.json"));
            }

            try
            {
                string documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                if (!string.IsNullOrEmpty(documents))
                {
                    list.Add(Path.Combine(
                        documents, "Mount and Blade II Bannerlord", "CoopData", "mod-config.json"));
                }
            }
            catch
            {
                // ignore
            }

            return list;
        }

        /// <summary>诊断用：把配置/目录的来源链成一行（排查"配置从哪来"）。</summary>
        public static string DescribeSources()
        {
            return "COOP_DATA_DIR=" + (SafeGetEnv("COOP_DATA_DIR") ?? "<unset>")
                + " | BANNERLORD_USER_DIR=" + (SafeGetEnv("BANNERLORD_USER_DIR") ?? "<unset>")
                + " | dataDir=" + (_dataDir ?? "<unresolved>")
                + " | resolved=" + (ResolvedPath ?? "<none>");
        }

        private static string SafeGetEnv(string name)
        {
            try
            {
                return Environment.GetEnvironmentVariable(name);
            }
            catch
            {
                return null;
            }
        }

        private static string SafeParent(string path)
        {
            try
            {
                DirectoryInfo parent = Directory.GetParent(path);
                return parent == null ? null : parent.FullName;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>截出 "familyRules": { ... } 的对象体（不含大括号），先去掉行注释。</summary>
        private static bool TryExtractSection(string text, out string body)
        {
            body = null;

            string clean = Regex.Replace(text, @"//[^\r\n]*", string.Empty);

            int key = clean.IndexOf(SectionName, StringComparison.Ordinal);
            if (key < 0)
            {
                return false;
            }

            int open = clean.IndexOf('{', key + SectionName.Length);
            if (open < 0)
            {
                return false;
            }

            int depth = 0;
            for (int i = open; i < clean.Length; i++)
            {
                char c = clean[i];
                if (c == '{')
                {
                    depth++;
                }
                else if (c == '}')
                {
                    depth--;
                    if (depth == 0)
                    {
                        body = clean.Substring(open + 1, i - open - 1);
                        return true;
                    }
                }
            }

            return false;
        }

        private static bool ApplyValues(string body, Config c)
        {
            bool any = false;
            Regex rx = new Regex(
                "\"([A-Za-z_][A-Za-z0-9_]*)\"\\s*:\\s*(\"[^\"]*\"|true|false|-?[0-9]+(?:\\.[0-9]+)?)",
                RegexOptions.IgnoreCase);

            foreach (Match m in rx.Matches(body))
            {
                string key = m.Groups[1].Value.ToLowerInvariant();
                string raw = m.Groups[2].Value.Trim();
                if (raw.Length > 1 && raw[0] == '"' && raw[raw.Length - 1] == '"')
                {
                    raw = raw.Substring(1, raw.Length - 2);
                }

                bool b;
                float f;
                int i;

                switch (key)
                {
                    case "allowsamegendermarriage":
                        if (TryBool(raw, out b)) { c.AllowSameGenderMarriage = b; any = true; }
                        break;
                    case "allowrelatedmarriage":
                        if (TryBool(raw, out b)) { c.AllowRelatedMarriage = b; any = true; }
                        break;
                    case "minmarriageagemale":
                        if (TryInt(raw, out i)) { c.MinMarriageAgeMale = i; any = true; }
                        break;
                    case "minmarriageagefemale":
                        if (TryInt(raw, out i)) { c.MinMarriageAgeFemale = i; any = true; }
                        break;
                    case "minrelationformarriage":
                        if (TryInt(raw, out i)) { c.MinRelationForMarriage = i; c.RelationGateConfigured = true; any = true; }
                        break;
                    case "applyrelationgatetonpc":
                        if (TryBool(raw, out b)) { c.ApplyRelationGateToNpc = b; any = true; }
                        break;
                    case "spousealwaysjoinplayerclan":
                        if (TryBool(raw, out b)) { c.SpouseAlwaysJoinPlayerClan = b; any = true; }
                        break;
                    case "allowmultiplespouses":
                        if (TryBool(raw, out b)) { c.AllowMultipleSpouses = b; any = true; }
                        break;
                    case "onlyplayerpolygamy":
                        if (TryBool(raw, out b)) { c.OnlyPlayerPolygamy = b; any = true; }
                        break;
                    case "allowmarrymarriedtarget":
                        if (TryBool(raw, out b)) { c.AllowMarryMarriedTarget = b; any = true; }
                        break;
                    case "enabledirectproposal":
                        if (TryBool(raw, out b)) { c.EnableDirectProposal = b; any = true; }
                        break;
                    case "instantmarriagefree":
                        if (TryBool(raw, out b)) { c.InstantMarriageFree = b; any = true; }
                        break;
                    case "exhusbandrelationpenalty":
                        if (TryInt(raw, out i)) { c.ExHusbandRelationPenalty = i; any = true; }
                        break;
                    case "enablenpcmarriage":
                        if (TryBool(raw, out b)) { c.EnableNpcMarriage = b; any = true; }
                        break;
                    case "npcdailymarriagechance":
                        if (TryFloat(raw, out f)) { c.NpcDailyMarriageChance = f; any = true; }
                        break;
                    case "enablenpcagedifferencelimit":
                        if (TryBool(raw, out b)) { c.EnableNpcAgeDifferenceLimit = b; any = true; }
                        break;
                    case "npcmaxagedifference":
                        if (TryInt(raw, out i)) { c.NpcMaxAgeDifference = i; any = true; }
                        break;
                    case "enablematrilocalmarriage":
                        if (TryBool(raw, out b)) { c.EnableMatrilocalMarriage = b; any = true; }
                        break;

                    case "enablecustompregnancy":
                        if (TryBool(raw, out b)) { c.EnableCustomPregnancy = b; any = true; }
                        break;
                    case "chancemainhero":
                        if (TryFloat(raw, out f)) { c.ChanceMainHero = f; any = true; }
                        break;
                    case "chanceplayerclan":
                        if (TryFloat(raw, out f)) { c.ChancePlayerClan = f; any = true; }
                        break;
                    case "chanceothers":
                        if (TryFloat(raw, out f)) { c.ChanceOthers = f; any = true; }
                        break;
                    case "minpregnancyage":
                        if (TryInt(raw, out i)) { c.MinPregnancyAge = i; any = true; }
                        break;
                    case "maxpregnancyage":
                        if (TryInt(raw, out i)) { c.MaxPregnancyAge = i; any = true; }
                        break;
                    case "pregnancydays":
                        if (TryFloat(raw, out f)) { c.PregnancyDays = f; any = true; }
                        break;
                    case "maternalmortality":
                        if (TryFloat(raw, out f)) { c.MaternalMortality = f; any = true; }
                        break;
                    case "stillbirth":
                        if (TryFloat(raw, out f)) { c.Stillbirth = f; any = true; }
                        break;
                    case "femaleoffspring":
                        if (TryFloat(raw, out f)) { c.FemaleOffspring = f; any = true; }
                        break;
                    case "twins":
                        if (TryFloat(raw, out f)) { c.Twins = f; any = true; }
                        break;
                    case "playermaxchildren":
                        if (TryInt(raw, out i)) { c.PlayerMaxChildren = i; any = true; }
                        break;
                    case "lordmaxchildren":
                        if (TryInt(raw, out i)) { c.LordMaxChildren = i; any = true; }
                        break;
                    case "childjoinsmotherclan":
                        if (TryBool(raw, out b)) { c.ChildJoinsMotherClan = b; any = true; }
                        break;

                    case "enablefastgrowth":
                        if (TryBool(raw, out b)) { c.EnableFastGrowth = b; any = true; }
                        break;
                    case "growthdaysperday":
                        if (TryInt(raw, out i)) { c.GrowthDaysPerDay = i; any = true; }
                        break;
                    case "growthstopage":
                        if (TryInt(raw, out i)) { c.GrowthStopAge = i; any = true; }
                        break;
                }
            }

            return any;
        }

        private static bool TryBool(string raw, out bool value)
        {
            value = false;
            if (string.IsNullOrEmpty(raw))
            {
                return false;
            }
            switch (raw.Trim().ToLowerInvariant())
            {
                case "1":
                case "true":
                case "yes":
                case "on":
                    value = true;
                    return true;
                case "0":
                case "false":
                case "no":
                case "off":
                    value = false;
                    return true;
                default:
                    return false;
            }
        }

        private static bool TryInt(string raw, out int value)
        {
            return int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
        }

        private static bool TryFloat(string raw, out float value)
        {
            return float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
        }
    }
}
