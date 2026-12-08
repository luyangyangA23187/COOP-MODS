using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using CoopBridge;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Party.PartyComponents;
using TaleWorlds.Core;
using TaleWorlds.SaveSystem;

namespace CoopBattleImmersion
{
    internal struct BannerColorEntry
    {
        internal string ClanId;
        internal uint Background;
        internal uint Icon;
    }

    internal static class BannerColorStore
    {
        internal const int MaxRecords = 256;
        private const int MaxClanIdLength = 128;
        private const string FileName = "banner-colors.txt";

        /// <summary>Coop 客户端不写权威存档；改色必须另存 CoopData 才能跨重启。</summary>
        internal static string StoragePath
        {
            get { return Path.Combine(Paths.DataRoot, "CoopBattleImmersion", FileName); }
        }

        private static readonly object Gate = new object();
        private static readonly List<BannerColorEntry> Records = new List<BannerColorEntry>();

        internal static int Count
        {
            get { lock (Gate) { return Records.Count; } }
        }

        internal static void Reset()
        {
            lock (Gate)
            {
                Records.Clear();
            }
        }

        internal static void LoadFromDisk()
        {
            string path = StoragePath;
            try
            {
                if (!File.Exists(path))
                {
                    Log.Info("[banner-color] 本地没有颜色记录文件: " + path);
                    return;
                }

                string[] lines = File.ReadAllLines(path, Encoding.UTF8);
                int invalid = MergeFrom(lines);
                Log.Info("[banner-color] 本地记录载入: count=" + Count + ", invalid=" + invalid + ", path=" + path);
            }
            catch (Exception e)
            {
                Log.Warn("[banner-color] 读取本地颜色记录失败: " + e.Message);
            }
        }

        internal static void SaveToDisk()
        {
            string path = StoragePath;
            try
            {
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir))
                {
                    Paths.EnsureDir(dir);
                }

                File.WriteAllLines(path, Snapshot().ToArray(), new UTF8Encoding(false));
            }
            catch (Exception e)
            {
                Log.Warn("[banner-color] 写入本地颜色记录失败: " + e.Message);
            }
        }

        internal static void Record(Clan clan, uint background, uint icon)
        {
            if (clan == null)
            {
                return;
            }

            string clanId = clan.StringId;
            if (string.IsNullOrWhiteSpace(clanId) || clanId.Length > MaxClanIdLength)
            {
                Log.Warn("[banner-color] 家族 StringId 为空或过长，本次颜色不记录");
                return;
            }

            lock (Gate)
            {
                AddOrReplaceLocked(new BannerColorEntry
                {
                    ClanId = clanId,
                    Background = background,
                    Icon = icon,
                });
            }
            Log.Info("[banner-color] 记录 " + clanId + " | bg=" + Hex(background) + " icon=" + Hex(icon));
        }

        internal static string Encode(BannerColorEntry entry)
        {
            return entry.ClanId + "|" + Hex(entry.Background) + "|" + Hex(entry.Icon);
        }

        internal static bool TryDecode(string text, out BannerColorEntry entry)
        {
            entry = default(BannerColorEntry);
            if (string.IsNullOrEmpty(text))
            {
                return false;
            }

            string[] parts = text.Split('|');
            if (parts.Length != 3)
            {
                return false;
            }

            string clanId = parts[0].Trim();
            uint background;
            uint icon;
            if (string.IsNullOrWhiteSpace(clanId) || clanId.Length > MaxClanIdLength
                || clanId.IndexOf('|') >= 0 || parts[1].Length != 8 || parts[2].Length != 8
                || !uint.TryParse(parts[1], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out background)
                || !uint.TryParse(parts[2], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out icon))
            {
                return false;
            }

            entry = new BannerColorEntry { ClanId = clanId, Background = background, Icon = icon };
            return true;
        }

        internal static List<string> Snapshot()
        {
            lock (Gate)
            {
                List<string> result = new List<string>(Records.Count);
                for (int i = 0; i < Records.Count; i++)
                {
                    result.Add(Encode(Records[i]));
                }
                return result;
            }
        }

        internal static int ReplaceFrom(IEnumerable<string> encoded)
        {
            lock (Gate)
            {
                Records.Clear();
            }
            return MergeFrom(encoded);
        }

        internal static int MergeFrom(IEnumerable<string> encoded)
        {
            int invalid = 0;
            lock (Gate)
            {
                if (encoded != null)
                {
                    foreach (string text in encoded)
                    {
                        BannerColorEntry entry;
                        if (!TryDecode(text, out entry))
                        {
                            invalid++;
                            continue;
                        }
                        AddOrReplaceLocked(entry);
                    }
                }
            }
            return invalid;
        }

        internal static List<BannerColorEntry> EntriesSnapshot()
        {
            lock (Gate) { return new List<BannerColorEntry>(Records); }
        }

        private static void AddOrReplaceLocked(BannerColorEntry entry)
        {
            for (int i = Records.Count - 1; i >= 0; i--)
            {
                if (string.Equals(Records[i].ClanId, entry.ClanId, StringComparison.Ordinal))
                {
                    Records.RemoveAt(i);
                }
            }
            while (Records.Count >= MaxRecords)
            {
                Records.RemoveAt(0);
            }
            Records.Add(entry);
        }

        private static string Hex(uint color)
        {
            return color.ToString("X8", CultureInfo.InvariantCulture);
        }
    }

    internal static class BannerColorPersistence
    {
        private const string HarmonyId = "CoopBattleImmersion.bannerColorPersistence";
        private static HarmonyHandle _harmony;
        private static bool _installed;
        private static bool _applying;

        internal static bool Installed { get { return _installed; } }

        internal static bool Install()
        {
            if (_installed)
            {
                return true;
            }

            try
            {
                _harmony = HarmonyHost.Create(HarmonyId);
                if (_harmony == null)
                {
                    return false;
                }

                _installed = _harmony.PatchByNames(
                    typeof(Clan), "UpdateBannerColor", new[] { typeof(uint), typeof(uint) },
                    typeof(BannerColorPersistence), null, nameof(UpdateBannerColorPostfix));
                if (_installed)
                {
                    Log.Info("[banner-color] 已挂颜色记录入口: Clan.UpdateBannerColor(uint, uint)");
                }
                return _installed;
            }
            catch (Exception e)
            {
                Log.Error("[banner-color] 安装颜色记录补丁失败", e);
                return false;
            }
        }

        private static void UpdateBannerColorPostfix(Clan __instance, uint backgroundColor, uint iconColor)
        {
            try
            {
                if (_applying || !ShouldRecordClan(__instance))
                {
                    return;
                }

                BannerColorStore.Record(__instance, backgroundColor, iconColor);
                if (Env.IsClient)
                {
                    BannerColorStore.SaveToDisk();
                }
            }
            catch (Exception e)
            {
                Log.Error("[banner-color] 记录失败，不影响本次改色", e);
            }
        }

        /// <summary>客户端仅记录本机玩家家族；服务端记录所有真人玩家家族并写入权威存档。</summary>
        private static bool ShouldRecordClan(Clan clan)
        {
            if (clan == null)
            {
                return false;
            }

            if (Env.IsServer)
            {
                return PlayerProbe.Of(clan) == PlayerKind.Player;
            }

            try
            {
                if (ReferenceEquals(Clan.PlayerClan, clan))
                {
                    return true;
                }
            }
            catch
            {
                // ignore
            }

            try
            {
                Hero main = Hero.MainHero;
                if (main != null && ReferenceEquals(main.Clan, clan))
                {
                    return true;
                }
            }
            catch
            {
                // ignore
            }

            return false;
        }

        /// <summary>原版 PreAfterLoad 已把王国成员重刷成王国色；在这里按存档记录恢复。</summary>
        internal static void RestoreAll()
        {
            bool previous = _applying;
            _applying = true;
            try
            {
                List<BannerColorEntry> entries = BannerColorStore.EntriesSnapshot();
                if (entries.Count == 0)
                {
                    Log.Info("[banner-color] 本存档没有颜色记录，无需恢复");
                    return;
                }

                Dictionary<string, Clan> clans = new Dictionary<string, Clan>(StringComparer.Ordinal);
                foreach (Clan clan in Clan.All)
                {
                    if (clan != null && !string.IsNullOrEmpty(clan.StringId))
                    {
                        clans[clan.StringId] = clan;
                    }
                }

                int restored = 0;
                int missing = 0;
                // 必须按统治家族/王国到普通成员的顺序恢复，避免联动覆盖成员记录。
                RestorePass(entries, clans, true, ref restored, ref missing);
                RestorePass(entries, clans, false, ref restored, ref missing);
                Log.Info("[banner-color] 读档恢复完成: restored=" + restored + " missing=" + missing
                    + " records=" + entries.Count);
            }
            catch (Exception e)
            {
                Log.Error("[banner-color] 读档恢复失败", e);
            }
            finally
            {
                // 恢复过程本身也会走 UpdateBannerColor，别让 postfix 把恢复值当新记录回写。
                _applying = previous;
            }
        }

        private static void RestorePass(List<BannerColorEntry> entries, Dictionary<string, Clan> clans,
            bool rulers, ref int restored, ref int missing)
        {
            for (int i = 0; i < entries.Count; i++)
            {
                BannerColorEntry entry = entries[i];
                Clan clan;
                if (!clans.TryGetValue(entry.ClanId, out clan) || clan == null)
                {
                    if (rulers) { missing++; }
                    continue;
                }

                Kingdom kingdom = clan.Kingdom;
                bool isRuler = kingdom != null && kingdom.RulingClan == clan;
                if (isRuler != rulers)
                {
                    continue;
                }

                try
                {
                    RestoreOne(clan, kingdom, isRuler, entry);
                    restored++;
                }
                catch (Exception e)
                {
                    Log.Error("[banner-color] 恢复家族失败: " + entry.ClanId, e);
                }
            }
        }

        private static void RestoreOne(Clan clan, Kingdom kingdom, bool isRuler, BannerColorEntry entry)
        {
            // 有王国时底色由王国决定（编辑器也不允许改），只有徽记色是玩家自己的。
            if (kingdom == null)
            {
                clan.Color = entry.Background;
            }
            clan.Color2 = entry.Icon;
            clan.UpdateBannerColor(kingdom == null ? entry.Background : clan.Color, entry.Icon);

            if (isRuler)
            {
                // 统治者实际显示 Kingdom.Banner，私有 setter 必须走中间层。
                CoopReflect.Invoke(kingdom, "set_PrimaryBannerColor", entry.Background);
                CoopReflect.Invoke(kingdom, "set_SecondaryBannerColor", entry.Icon);
                if (kingdom.PrimaryBannerColor != entry.Background || kingdom.SecondaryBannerColor != entry.Icon)
                {
                    Log.Warn("[banner-color] 王国颜色写入口不匹配: " + kingdom.StringId);
                }
            }

            Repaint(clan.Banner, entry);
            if (isRuler)
            {
                Repaint(clan.ClanOriginalBanner, entry);
            }

            foreach (WarPartyComponent party in clan.WarPartyComponents)
            {
                if (party != null && party.Party != null)
                {
                    party.Party.SetVisualAsDirty();
                }
            }
        }

        private static void Repaint(Banner banner, BannerColorEntry entry)
        {
            if (banner == null)
            {
                return;
            }
            banner.ChangePrimaryColor(entry.Background);
            banner.ChangeIconColors(entry.Icon);
        }
    }

    internal sealed class BannerColorBehavior : CampaignBehaviorBase
    {
        private const string SaveKey = "CBI_BannerColorRecords";

        public override void RegisterEvents()
        {
            CampaignEvents.OnGameLoadFinishedEvent.AddNonSerializedListener(this, OnGameLoadFinished);
        }

        public override void SyncData(IDataStore dataStore)
        {
            if (dataStore == null)
            {
                return;
            }

            List<string> records = dataStore.IsSaving ? BannerColorStore.Snapshot() : null;
            dataStore.SyncData(SaveKey, ref records);
            if (dataStore.IsSaving)
            {
                Log.Info("[banner-color] 存档记录写出: count=" + BannerColorStore.Count);
            }
            if (dataStore.IsLoading)
            {
                int invalid = BannerColorStore.MergeFrom(records);
                Log.Info("[banner-color] 存档记录载入: count=" + BannerColorStore.Count + " invalid=" + invalid);
            }
        }

        private static void OnGameLoadFinished()
        {
            // 客户端本地文件按本机玩家保存；服务端只恢复当前存档，避免全局文件覆盖旧档或其他战役。
            if (Env.IsClient)
            {
                BannerColorStore.LoadFromDisk();
            }
            BannerColorPersistence.RestoreAll();
        }
    }
}
