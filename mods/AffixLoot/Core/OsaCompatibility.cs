using System;
using System.Collections.Generic;
using System.IO;
using System.Xml;
using CoopBridge;
using TaleWorlds.Core;
using TaleWorlds.ObjectSystem;

namespace AffixLoot
{
    /// <summary>
    /// Open Source Armory / Weaponry / Saddlery 的可选兼容审计。
    ///
    /// OSA 始终是独立模块：这里只读它自己的 SubModule.xml 与 Items XML，不拷贝资源、
    /// 不修改 OSA、不引用 OSA 程序集。实际挂词缀仍走 AffixCatalog 的原生 ItemObject /
    /// ItemModifierGroup / ItemType 路径；这份审计只负责把缺失与筛选原因写进日志。
    /// </summary>
    internal static class OsaCompatibility
    {
        private static readonly string[] ModuleIds =
        {
            "OpenSourceArmory",
            "OpenSourceWeaponry",
            "OpenSourceSaddlery"
        };

        internal sealed class ModuleManifest
        {
            public string ModuleId;
            public string Version;
            public int ItemFiles;
            public int MissingItemFiles;
            public readonly HashSet<string> ItemIds = new HashSet<string>(StringComparer.Ordinal);
        }

        /// <summary>战役初始化完成后调用；OSA 没安装时只写 debug，不影响任何功能。</summary>
        public static void ProbeRuntime()
        {
            try
            {
                if (!AffixCatalog.Loaded)
                {
                    Log.Warn("[osa] 词缀表未加载，跳过 OSA 物品审计");
                    return;
                }

                DirectoryInfo modulesDir = Directory.GetParent(ModPaths.ModuleRoot);
                if (modulesDir == null)
                {
                    Log.Warn("[osa] 无法定位 Modules 目录，跳过物品审计");
                    return;
                }

                MBObjectManager manager = MBObjectManager.Instance;
                if (manager == null)
                {
                    Log.Warn("[osa] MBObjectManager 不可用，跳过物品审计");
                    return;
                }

                bool found = false;
                SortedDictionary<string, int> allGroups = new SortedDictionary<string, int>(StringComparer.Ordinal);
                for (int i = 0; i < ModuleIds.Length; i++)
                {
                    string moduleRoot = Path.Combine(modulesDir.FullName, ModuleIds[i]);
                    if (!Directory.Exists(moduleRoot))
                    {
                        continue;
                    }

                    ModuleManifest manifest;
                    try
                    {
                        manifest = ReadModule(moduleRoot);
                    }
                    catch (Exception e)
                    {
                        Log.Warn("[osa] " + ModuleIds[i] + " 清单读取失败: " + e.Message);
                        continue;
                    }

                    if (manifest == null)
                    {
                        Log.Warn("[osa] " + ModuleIds[i] + " 目录存在，但找不到可读的 SubModule.xml");
                        continue;
                    }

                    found = true;
                    AuditModule(manager, manifest, allGroups);
                }

                if (!found)
                {
                    Log.Debug("[osa] 未安装 OSA 三模块，兼容审计跳过");
                    return;
                }

                List<string> parts = new List<string>();
                foreach (KeyValuePair<string, int> pair in allGroups)
                {
                    parts.Add(pair.Key + "=" + pair.Value);
                }
                Log.Info("[osa] 已加载物品的词缀组分布: "
                    + (parts.Count == 0 ? "无" : string.Join(", ", parts.ToArray())));
            }
            catch (Exception e)
            {
                // 审计永远只是诊断，不能让第三方装备包影响战役启动。
                Log.Warn("[osa] 物品审计失败（不影响词缀功能）: " + e.Message);
            }
        }

        /// <summary>读取一个 OSA 模块声明的全部 Items XML；分离出来供离线自检验证。</summary>
        internal static ModuleManifest ReadModule(string moduleRoot)
        {
            if (string.IsNullOrEmpty(moduleRoot))
            {
                return null;
            }

            string subModulePath = Path.Combine(moduleRoot, "SubModule.xml");
            if (!File.Exists(subModulePath))
            {
                return null;
            }

            XmlDocument subModule = LoadXml(subModulePath);
            ModuleManifest manifest = new ModuleManifest();
            manifest.ModuleId = ReadValue(subModule, "/Module/Id") ?? Path.GetFileName(moduleRoot);
            manifest.Version = ReadValue(subModule, "/Module/Version") ?? "未知";

            XmlNodeList xmlNodes = subModule.SelectNodes("/Module/Xmls/XmlNode");
            if (xmlNodes == null)
            {
                return manifest;
            }

            foreach (XmlNode xmlNode in xmlNodes)
            {
                XmlNode xmlName = xmlNode.SelectSingleNode("XmlName");
                if (xmlName == null || !string.Equals(ReadAttribute(xmlName, "id"), "Items", StringComparison.Ordinal))
                {
                    continue;
                }

                string path = ReadAttribute(xmlName, "path");
                if (string.IsNullOrEmpty(path))
                {
                    continue;
                }

                string itemPath = Path.Combine(moduleRoot, "ModuleData", path + ".xml");
                if (!File.Exists(itemPath))
                {
                    manifest.MissingItemFiles++;
                    Log.Warn("[osa] " + manifest.ModuleId + " 声明的 Items 文件不存在: " + itemPath);
                    continue;
                }

                manifest.ItemFiles++;
                ReadItemIds(itemPath, manifest.ItemIds);
            }

            return manifest;
        }

        private static void ReadItemIds(string path, HashSet<string> destination)
        {
            XmlDocument items = LoadXml(path);
            XmlNodeList nodes = items.SelectNodes("/Items/Item");
            if (nodes == null)
            {
                return;
            }

            foreach (XmlNode node in nodes)
            {
                string id = ReadAttribute(node, "id");
                if (!string.IsNullOrEmpty(id))
                {
                    destination.Add(id);
                }
            }
        }

        private static void AuditModule(MBObjectManager manager, ModuleManifest manifest,
            SortedDictionary<string, int> allGroups)
        {
            int loaded = 0;
            int eligible = 0;
            int notMerchandise = 0;
            int belowMinValue = 0;
            int noGroup = 0;
            List<string> missing = new List<string>();
            Config cfg = AffixLootSubModule.Cfg;

            foreach (string id in manifest.ItemIds)
            {
                ItemObject item = null;
                try
                {
                    item = manager.GetObject<ItemObject>(id);
                }
                catch
                {
                    // 单个坏 id 计入 missing，别中断其余物品的审计。
                }

                if (item == null)
                {
                    missing.Add(id);
                    continue;
                }

                loaded++;
                string group = AffixCatalog.ResolveGroup(item);
                if (!string.IsNullOrEmpty(group))
                {
                    int count;
                    allGroups.TryGetValue(group, out count);
                    allGroups[group] = count + 1;
                }

                if (item.NotMerchandise)
                {
                    notMerchandise++;
                }
                else if (cfg != null && item.Value < cfg.MinItemValue)
                {
                    belowMinValue++;
                }
                else if (string.IsNullOrEmpty(group))
                {
                    noGroup++;
                }

                if (AffixCatalog.CanAffix(item, cfg))
                {
                    eligible++;
                }
            }

            Log.Info("[osa] " + manifest.ModuleId + " 版本=" + manifest.Version
                + "，Items 文件=" + manifest.ItemFiles
                + (manifest.MissingItemFiles > 0 ? "（缺 " + manifest.MissingItemFiles + "）" : string.Empty)
                + "，声明物品=" + manifest.ItemIds.Count
                + "，已加载=" + loaded
                + "，可随机上词缀=" + eligible
                + "，非商品=" + notMerchandise
                + "，低于价值门槛=" + belowMinValue
                + "，无词缀组=" + noGroup);

            if (missing.Count > 0)
            {
                int shown = Math.Min(3, missing.Count);
                Log.Warn("[osa] " + manifest.ModuleId + " 有 " + missing.Count
                    + " 个声明物品未进入 MBObjectManager；示例: "
                    + string.Join(", ", missing.GetRange(0, shown).ToArray())
                    + "。检查模块是否启用、双端版本是否一致");
            }
        }

        private static XmlDocument LoadXml(string path)
        {
            XmlReaderSettings settings = new XmlReaderSettings();
            settings.DtdProcessing = DtdProcessing.Prohibit;
            settings.XmlResolver = null;
            using (XmlReader reader = XmlReader.Create(path, settings))
            {
                XmlDocument doc = new XmlDocument();
                doc.XmlResolver = null;
                doc.Load(reader);
                return doc;
            }
        }

        private static string ReadValue(XmlDocument doc, string xpath)
        {
            XmlNode node = doc.SelectSingleNode(xpath);
            return node == null ? null : ReadAttribute(node, "value");
        }

        private static string ReadAttribute(XmlNode node, string name)
        {
            if (node == null || node.Attributes == null)
            {
                return null;
            }
            XmlAttribute attribute = node.Attributes[name];
            return attribute == null ? null : attribute.Value;
        }
    }
}
