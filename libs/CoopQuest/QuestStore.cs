using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using CoopBridge;

namespace CoopQuest
{
    /// <summary>
    /// 服务端任务状态的外部存储：每个 campaign 一份文件，避免占用存档 int16 条目长度。
    /// 行协议（UTF-8，无 BOM）：
    /// #coopquest1
    /// campaign=字符串
    /// q|heroId|questId|giverHeroId|current|max|title|body|objective
    /// 文本字段里的 \、|、换行分别转义为 \\、\|、\n、\r。
    /// </summary>
    internal static class QuestStore
    {
        public const int MaxRecords = 256;
        public const int MaxPerHero = 32;
        public const int MaxTitle = 120;
        public const int MaxText = 512;
        public const int MaxId = 128;

        private const string Header = "#coopquest1";
        private const string CampaignPrefix = "campaign=";

        public static string ResolveDir()
        {
            try
            {
                string env = Environment.GetEnvironmentVariable("COOP_QUEST_DIR");
                if (!string.IsNullOrEmpty(env))
                {
                    return env;
                }
            }
            catch
            {
                // ignore
            }

            return Path.Combine(Paths.DataRoot, "CoopQuest", "store");
        }

        public static string PathFor(string campaignId)
        {
            if (string.IsNullOrEmpty(campaignId))
            {
                return null;
            }

            return Path.Combine(ResolveDir(), Slug(campaignId) + ".cq");
        }

        public static string Slug(string campaignId)
        {
            string raw = campaignId ?? string.Empty;
            StringBuilder clean = new StringBuilder();
            for (int i = 0; i < raw.Length && clean.Length < 32; i++)
            {
                char c = raw[i];
                if (char.IsLetterOrDigit(c) || c == '_' || c == '-')
                {
                    clean.Append(c);
                }
            }

            if (clean.Length == 0)
            {
                clean.Append("campaign");
            }

            string hash = string.Empty;
            using (SHA256 sha = SHA256.Create())
            {
                byte[] bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(raw));
                StringBuilder sb = new StringBuilder(8);
                for (int i = 0; i < 4; i++)
                {
                    sb.Append(bytes[i].ToString("x2", CultureInfo.InvariantCulture));
                }

                hash = sb.ToString();
            }

            return clean + "-" + hash;
        }

        public static bool IsValidId(string value)
        {
            if (string.IsNullOrEmpty(value) || value.Length > MaxId)
            {
                return false;
            }

            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                if (!char.IsLetterOrDigit(c) && c != '_' && c != '-' && c != '.')
                {
                    return false;
                }
            }

            return true;
        }

        public static string CleanId(string value)
        {
            string s = (value ?? string.Empty).Trim();
            return IsValidId(s) ? s : string.Empty;
        }

        public static string CleanText(string value, int max)
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            string s = value.Trim();
            if (s.Length > max)
            {
                s = s.Substring(0, max);
            }

            return s;
        }

        public static List<QuestRecord> Load(string campaignId, out string path, out bool found)
        {
            List<QuestRecord> records = new List<QuestRecord>();
            path = PathFor(campaignId);
            found = false;
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
            {
                return records;
            }

            found = true;
            string[] lines;
            try
            {
                lines = File.ReadAllLines(path, Encoding.UTF8);
            }
            catch (Exception e)
            {
                Log.Warn("[quest] 读取存储失败 " + path + ": " + e.Message);
                return records;
            }

            int index = 0;
            while (index < lines.Length && string.IsNullOrWhiteSpace(lines[index]))
            {
                index++;
            }

            if (index >= lines.Length || lines[index].TrimStart('\uFEFF').Trim() != Header)
            {
                Log.Warn("[quest] 存储文件头无法识别: " + path);
                return records;
            }

            index++;
            string campaign = NextContentLine(lines, ref index);
            if (campaign == null || !campaign.StartsWith(CampaignPrefix, StringComparison.Ordinal))
            {
                Log.Warn("[quest] 存储缺少 campaign 行: " + path);
                return records;
            }

            string fileCampaign = campaign.Substring(CampaignPrefix.Length).Trim();
            if (!string.Equals(fileCampaign, campaignId, StringComparison.Ordinal))
            {
                Log.Warn("[quest] 存储 campaign 不匹配: 文件=" + fileCampaign + " 当前=" + campaignId + " (" + path + ")");
                return records;
            }

            Dictionary<string, int> heroCounts = new Dictionary<string, int>(StringComparer.Ordinal);
            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
            int bad = 0;
            string line;
            while ((line = NextContentLine(lines, ref index)) != null)
            {
                if (!line.StartsWith("q|", StringComparison.Ordinal))
                {
                    bad++;
                    continue;
                }

                List<string> fields = SplitFields(line);
                if (fields.Count != 9 || fields[0] != "q")
                {
                    bad++;
                    continue;
                }

                string heroId = CleanId(fields[1]);
                string questId = CleanId(fields[2]);
                string giverId = fields[3].Trim();
                if (giverId.Length > 0)
                {
                    giverId = CleanId(giverId);
                    if (giverId.Length == 0)
                    {
                        bad++;
                        continue;
                    }
                }

                int current;
                int max;
                if (heroId.Length == 0 || questId.Length == 0
                    || !int.TryParse(fields[4].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out current)
                    || !int.TryParse(fields[5].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out max)
                    || max < 1 || max > 999)
                {
                    bad++;
                    continue;
                }

                if (current < 0)
                {
                    current = 0;
                }
                if (current > max)
                {
                    current = max;
                }

                string title = CleanText(fields[6], MaxTitle);
                string body = CleanText(fields[7], MaxText);
                string objective = CleanText(fields[8], MaxText);
                if (title.Length == 0 || objective.Length == 0)
                {
                    bad++;
                    continue;
                }

                string key = heroId + "\n" + questId;
                if (!seen.Add(key))
                {
                    bad++;
                    continue;
                }

                int heroCount;
                heroCounts.TryGetValue(heroId, out heroCount);
                if (records.Count >= MaxRecords || heroCount >= MaxPerHero)
                {
                    bad++;
                    continue;
                }

                heroCounts[heroId] = heroCount + 1;
                records.Add(new QuestRecord
                {
                    HeroId = heroId,
                    QuestId = questId,
                    GiverHeroId = giverId,
                    Title = title,
                    Body = body,
                    Objective = objective,
                    Current = current,
                    Max = max,
                });
            }

            if (bad > 0)
            {
                Log.Warn("[quest] 存储忽略 " + bad + " 条无效记录: " + path);
            }

            return records;
        }

        public static bool Save(string campaignId, List<QuestRecord> records, out string path)
        {
            path = PathFor(campaignId);
            if (string.IsNullOrEmpty(path))
            {
                return false;
            }

            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                StringBuilder sb = new StringBuilder();
                sb.Append(Header).Append('\n');
                sb.Append(CampaignPrefix).Append(campaignId).Append('\n');
                if (records != null)
                {
                    for (int i = 0; i < records.Count; i++)
                    {
                        QuestRecord rec = records[i];
                        sb.Append("q|")
                            .Append(Escape(rec.HeroId)).Append('|')
                            .Append(Escape(rec.QuestId)).Append('|')
                            .Append(Escape(rec.GiverHeroId)).Append('|')
                            .Append(rec.Current.ToString(CultureInfo.InvariantCulture)).Append('|')
                            .Append(rec.Max.ToString(CultureInfo.InvariantCulture)).Append('|')
                            .Append(Escape(rec.Title)).Append('|')
                            .Append(Escape(rec.Body)).Append('|')
                            .Append(Escape(rec.Objective)).Append('\n');
                    }
                }

                string tmp = path + ".tmp";
                File.WriteAllText(tmp, sb.ToString(), new UTF8Encoding(false));
                if (File.Exists(path))
                {
                    try
                    {
                        File.Replace(tmp, path, null);
                    }
                    catch
                    {
                        File.Copy(tmp, path, true);
                        try
                        {
                            File.Delete(tmp);
                        }
                        catch
                        {
                            // ignore
                        }
                    }
                }
                else
                {
                    File.Move(tmp, path);
                }

                return true;
            }
            catch (Exception e)
            {
                Log.Warn("[quest] 写存储失败 " + path + ": " + e.Message);
                return false;
            }
        }

        private static string NextContentLine(string[] lines, ref int index)
        {
            while (index < lines.Length)
            {
                string line = lines[index];
                index++;
                if (line == null)
                {
                    continue;
                }

                string trimmed = line.Trim();
                if (trimmed.Length == 0 || trimmed.StartsWith("#", StringComparison.Ordinal))
                {
                    continue;
                }

                return trimmed;
            }

            return null;
        }

        private static string Escape(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            StringBuilder sb = new StringBuilder(value.Length + 8);
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                if (c == '\\')
                {
                    sb.Append("\\\\");
                }
                else if (c == '|')
                {
                    sb.Append("\\|");
                }
                else if (c == '\n')
                {
                    sb.Append("\\n");
                }
                else if (c == '\r')
                {
                    sb.Append("\\r");
                }
                else
                {
                    sb.Append(c);
                }
            }

            return sb.ToString();
        }

        private static List<string> SplitFields(string line)
        {
            List<string> fields = new List<string>();
            StringBuilder current = new StringBuilder();
            bool escape = false;
            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];
                if (escape)
                {
                    if (c == 'n')
                    {
                        current.Append('\n');
                    }
                    else if (c == 'r')
                    {
                        current.Append('\r');
                    }
                    else if (c == '|' || c == '\\')
                    {
                        current.Append(c);
                    }
                    else
                    {
                        current.Append(c);
                    }

                    escape = false;
                }
                else if (c == '\\')
                {
                    escape = true;
                }
                else if (c == '|')
                {
                    fields.Add(current.ToString());
                    current.Length = 0;
                }
                else
                {
                    current.Append(c);
                }
            }

            if (escape)
            {
                current.Append('\\');
            }

            fields.Add(current.ToString());
            return fields;
        }
    }
}
