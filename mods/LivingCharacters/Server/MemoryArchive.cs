using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace LivingCharacters
{
    /// <summary>原版 ArchiveSerializer 用 int16 写条目长度，超过 32767 会使 ReadBytes 负数并毁档；LC_MemRef 只存 rev+digest+count，正文放外部存储。
    /// 读取必须重算摘要，缺失或不符返回 false；每次保存写新修订并原子落盘，旧 backup 的 rev 才能回到对应时间线。</summary>
    internal static class MemoryArchive
    {
        public const string Prefix = "LCS1";
        public const string Extension = ".lcmem";
        private const int KeepRevisions = 24;
        private const int HeaderLines = 8;

        public static string RootDir
        {
            get
            {
                string over = Environment.GetEnvironmentVariable("LC_STORE_DIR");
                if (!string.IsNullOrEmpty(over))
                {
                    return over;
                }
                return Path.Combine(Config.ResolveCoopDataDir(), "LivingCharacters", "store");
            }
        }

        public static string TrySave(string campaignId, string payload, int records)
        {
            if (string.IsNullOrEmpty(campaignId))
            {
                Log.Warn("[store] campaignId 为空，记忆库没写外部存储");
                return string.Empty;
            }

            try
            {
                string dir = Path.Combine(RootDir, Slug(campaignId));
                Directory.CreateDirectory(dir);

                payload = payload ?? string.Empty;
                byte[] bytes = Encoding.UTF8.GetBytes(payload);
                string digest = Digest(bytes);
                string rev = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture)
                    + "-" + Guid.NewGuid().ToString("N").Substring(0, 6);
                string path = Path.Combine(dir, rev + Extension);

                StringBuilder sb = new StringBuilder(payload.Length + 512);
                sb.Append("#lcmem1\n");
                sb.Append("#campaign=").Append(campaignId).Append('\n');
                sb.Append("#rev=").Append(rev).Append('\n');
                sb.Append("#digest=").Append(digest).Append('\n');
                sb.Append("#records=").Append(records.ToString(CultureInfo.InvariantCulture)).Append('\n');
                sb.Append("#bytes=").Append(bytes.Length.ToString(CultureInfo.InvariantCulture)).Append('\n');
                sb.Append("#at=").Append(DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture)).Append('\n');
                sb.Append("#\n");
                sb.Append(payload);

                string tmp = path + ".tmp";
                string text = sb.ToString();

                // 写失败必须立即重试一次；直接返回空引用会让下次读档丢弃仍在内存中的记忆。
                for (int attempt = 1; attempt <= 2; attempt++)
                {
                    try
                    {
                        File.WriteAllText(tmp, text, new UTF8Encoding(false));
                        if (File.Exists(path))
                        {
                            File.Delete(path);
                        }
                        File.Move(tmp, path);
                        break;
                    }
                    catch (Exception e)
                    {
                        TryDelete(tmp);
                        if (attempt >= 2)
                        {
                            Log.Error("[store] 写外部存储失败（已重试 1 次；存档里会留上一次的引用，下个存档再试）", e);
                            return string.Empty;
                        }
                        Log.Warn("[store] 写外部存储第 1 次失败，" + e.GetType().Name + ": " + e.Message + "；立即重试一次");
                    }
                }

                Prune(dir, KeepRevisions);

                return Prefix + "|" + B64(campaignId) + "|" + rev + "|" + digest + "|"
                    + records.ToString(CultureInfo.InvariantCulture) + "|" + bytes.Length.ToString(CultureInfo.InvariantCulture);
            }
            catch (Exception e)
            {
                Log.Error("[store] 写外部存储失败（存档里会留上一次的引用，下个存档再试）", e);
                return string.Empty;
            }
        }

        public static bool TryLoad(string token, out string payload, out string why)
        {
            payload = null;
            why = "引用为空";

            if (string.IsNullOrEmpty(token))
            {
                return false;
            }

            string[] parts = token.Split('|');
            if (parts.Length < 6 || !string.Equals(parts[0], Prefix, StringComparison.Ordinal))
            {
                why = "引用格式不认识（" + (token.Length > 48 ? token.Substring(0, 48) + "…" : token) + "）";
                return false;
            }

            string campaignId;
            try
            {
                campaignId = Encoding.UTF8.GetString(Convert.FromBase64String(parts[1]));
            }
            catch
            {
                why = "引用里的 campaignId 解不开";
                return false;
            }

            string rev = parts[2];
            string digest = parts[3];

            try
            {
                string path = Path.Combine(RootDir, Slug(campaignId), rev + Extension);
                if (!File.Exists(path))
                {
                    why = "外部存储里找不到修订 " + rev + "（" + path + "）";
                    return false;
                }

                string text = File.ReadAllText(path, Encoding.UTF8);
                int firstData = FirstDataLine(text, out string headerDigest);
                if (firstData < 0)
                {
                    why = "修订文件缺少表头";
                    return false;
                }

                string body = text.Substring(firstData);
                string actual = Digest(Encoding.UTF8.GetBytes(body));
                if (!string.Equals(actual, digest, StringComparison.Ordinal))
                {
                    why = "摘要不符（引用=" + digest + " 实际=" + actual + "）";
                    return false;
                }
                if (!string.IsNullOrEmpty(headerDigest) && !string.Equals(headerDigest, digest, StringComparison.Ordinal))
                {
                    why = "修订文件表头摘要与引用不符";
                    return false;
                }

                // 摘要正确但条数不符时仍接受正文；Import 会重建索引，只记 WARN。
                int expectedRecords;
                if (int.TryParse(parts[4], NumberStyles.Integer, CultureInfo.InvariantCulture, out expectedRecords))
                {
                    int actualRecords = CountRecords(body);
                    if (actualRecords != expectedRecords)
                    {
                        Log.Warn("[store] 修订 " + rev + " 的条数与引用不一致（引用=" + expectedRecords
                            + " 实际=" + actualRecords + "）：以正文为准重建索引");
                    }
                }

                payload = body;
                return true;
            }
            catch (Exception e)
            {
                why = "读外部存储异常：" + e.GetType().Name + ": " + e.Message;
                return false;
            }
        }

        private static int CountRecords(string body)
        {
            if (string.IsNullOrEmpty(body))
            {
                return 0;
            }
            int count = 0;
            int start = 0;
            while (start < body.Length)
            {
                int nl = body.IndexOf('\n', start);
                int end = nl < 0 ? body.Length : nl;
                if (end > start)
                {
                    count++;
                }
                if (nl < 0)
                {
                    break;
                }
                start = nl + 1;
            }
            return count;
        }

        private static void TryDelete(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch (Exception e)
            {
                Log.Warn("[store] 清理临时文件失败（" + path + "）：" + e.Message);
            }
        }

        public static string Describe(string token)
        {
            if (string.IsNullOrEmpty(token))
            {
                return "<空引用>";
            }
            string[] parts = token.Split('|');
            if (parts.Length < 6)
            {
                return token;
            }
            return "rev=" + parts[2] + " records=" + parts[4] + " bytes=" + parts[5];
        }

        public static bool IsLegacyOnly(string token)
        {
            return string.IsNullOrEmpty(token);
        }

        private static int FirstDataLine(string text, out string headerDigest)
        {
            headerDigest = null;
            int index = 0;
            int line = 0;
            while (index < text.Length && line < HeaderLines)
            {
                int eol = text.IndexOf('\n', index);
                if (eol < 0)
                {
                    return -1;
                }
                string row = text.Substring(index, eol - index).TrimEnd('\r');
                if (row.StartsWith("#digest=", StringComparison.Ordinal))
                {
                    headerDigest = row.Substring(8).Trim();
                }
                if (!row.StartsWith("#", StringComparison.Ordinal))
                {
                    return index;
                }
                index = eol + 1;
                line++;
            }
            // 空正文也是合法修订：八行表头结束时 index 恰好等于文本长度。
            if (line == HeaderLines)
            {
                return index;
            }
            return index < text.Length ? index : -1;
        }

        private static void Prune(string dir, int keep)
        {
            try
            {
                string[] files = Directory.GetFiles(dir, "*" + Extension);
                if (files.Length <= keep)
                {
                    return;
                }
                Array.Sort(files, StringComparer.Ordinal);
                int remove = files.Length - keep;
                for (int i = 0; i < remove; i++)
                {
                    try
                    {
                        File.Delete(files[i]);
                    }
                    catch
                    {
                        // 删不掉就留着，不影响读取
                    }
                }
            }
            catch
            {
                // 清理失败不影响主流程
            }
        }

        private static string Slug(string campaignId)
        {
            char[] bad = Path.GetInvalidFileNameChars();
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < campaignId.Length && sb.Length < 32; i++)
            {
                char c = campaignId[i];
                bool rejected = c == ' ';
                for (int b = 0; b < bad.Length && !rejected; b++)
                {
                    if (c == bad[b])
                    {
                        rejected = true;
                    }
                }
                sb.Append(rejected ? '_' : c);
            }
            if (sb.Length == 0)
            {
                sb.Append("campaign");
            }
            sb.Append('-').Append(Digest(Encoding.UTF8.GetBytes(campaignId)).Substring(0, 8));
            return sb.ToString();
        }

        private static string B64(string value)
        {
            return Convert.ToBase64String(Encoding.UTF8.GetBytes(value));
        }

        private static string Digest(byte[] bytes)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(bytes);
                StringBuilder sb = new StringBuilder(hash.Length * 2);
                for (int i = 0; i < hash.Length; i++)
                {
                    sb.Append(hash[i].ToString("x2", CultureInfo.InvariantCulture));
                }
                return sb.ToString();
            }
        }
    }
}
