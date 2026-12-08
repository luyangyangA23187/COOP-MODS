using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Xml;
using CoopBridge;
using TaleWorlds.Core;
using TaleWorlds.Library;

namespace CoopBattleImmersion
{
    /// <summary>调色板为空表示读档加载未完成，不得误报；原版不可选 id 变可选说明 Native banner_icons.xml 被覆盖。</summary>
    internal static class PaletteCheck
    {
        /// <summary>起点必须与 ModuleData/banner_icons.xml 一致。</summary>
        public const int FirstOwnId = 1000;

        private const double MaxWaitSeconds = 120.0;

        private static readonly int[] StockNonSelectableIds =
        {
            0, 2, 146, 147, 148, 149, 150, 151, 152, 153, 154, 155
        };

        private static bool _done;
        private static int _attempts;
        private static DateTime _startUtc;
        private static int[] _shippedIds;
        private static string _shippedError;

        public static bool Done
        {
            get { return _done; }
        }

        public static void Reset()
        {
            _done = false;
            _attempts = 0;
            _startUtc = DateTime.UtcNow;
        }

        public static void GiveUp()
        {
            if (_done)
            {
                return;
            }

            _done = true;
            Log.Warn("调色板校验: 因 tick 异常提前结束（详见上方错误），调色板共 " + _attempts + " 次尝试");
        }

        public static int ShippedColorCount()
        {
            int[] ids = ShippedIds();
            return ids == null ? 0 : ids.Length;
        }

        public static void Tick()
        {
            if (_done)
            {
                return;
            }

            if (_attempts == 0)
            {
                _startUtc = DateTime.UtcNow;
            }

            _attempts++;
            if ((DateTime.UtcNow - _startUtc).TotalSeconds > MaxWaitSeconds)
            {
                // 专用服务器不加载横幅调色板属正常；但必须留痕，否则「没有校验日志」会被误读成通过。
                _done = true;
                Log.Warn("调色板校验: 等了 " + (int)MaxWaitSeconds + " 秒调色板仍为空，跳过校验"
                    + "（共 " + _attempts + " 次尝试；专用服务器不加载横幅调色板时属正常，"
                    + "客户端若也出现这行说明 BannerIcons 没被合并）");
                return;
            }

            if (Verify())
            {
                _done = true;
            }
        }

        private static bool Verify()
        {
            BannerManager manager = BannerManager.Instance;
            if (manager == null)
            {
                return false;
            }

            MBReadOnlyDictionary<int, BannerColor> palette = manager.ReadOnlyColorPalette;
            if (palette == null || palette.Count == 0)
            {
                return false;
            }

            int[] shipped = ShippedIds();
            if (shipped == null)
            {
                Log.Error("找不到或读不懂 ModuleData\\banner_icons.xml，新增颜色不会出现在编辑器里: " + _shippedError
                    + "（模块目录=" + Paths.ModuleRoot + "）");
                return true;
            }

            int matched = 0;
            int selectable = 0;
            foreach (int id in shipped)
            {
                BannerColor color;
                if (!palette.TryGetValue(id, out color))
                {
                    continue;
                }

                matched++;
                if (color.PlayerCanChooseForBackground || color.PlayerCanChooseForSigil)
                {
                    selectable++;
                }
            }

            string summary = "调色板校验: 调色板共 " + palette.Count + " 色, 本模组 " + shipped.Length
                + " 条新增颜色命中 " + matched + " 条（其中可选 " + selectable + " 条）";

            if (matched < shipped.Length)
            {
                if (matched == 0)
                {
                    Log.Error(summary + "；一条都没命中 —— 检查启动器里是否勾选了 CoopBattleImmersion（服务端和客户端都要勾），"
                        + "以及模块目录里 ModuleData\\banner_icons.xml 是否存在");
                }
                else
                {
                    Log.Warn(summary + "；有条目缺失，可能被其它同 id 的颜色占了位置");
                }
            }
            else if (selectable == 0)
            {
                Log.Warn(summary + "；颜色在，但都不可选 —— 检查 XML 里的 player_can_choose_for_* 属性是否被改掉");
            }
            else
            {
                Log.Info(summary);
            }

            WarnIfStockFileReplaced(palette);
            return true;
        }

        /// <summary>banner code 只同步颜色 id；两端 id 到颜色的映射不一致会显示异色，只能报警不能本地修。</summary>
        private static void WarnIfStockFileReplaced(MBReadOnlyDictionary<int, BannerColor> palette)
        {
            List<int> hit = null;
            foreach (int id in StockNonSelectableIds)
            {
                BannerColor color;
                if (!palette.TryGetValue(id, out color))
                {
                    continue;
                }

                if (color.PlayerCanChooseForBackground || color.PlayerCanChooseForSigil)
                {
                    if (hit == null)
                    {
                        hit = new List<int>();
                    }

                    hit.Add(id);
                }
            }

            if (hit != null)
            {
                Log.Error("检测到原版 banner_icons.xml 被覆盖：原版不可选的颜色 " + Join(hit)
                    + " 现在可选了。这份覆盖会改掉原版 id 对应的颜色，联机时另一端会显示成别的颜色。"
                    + "请把 Modules\\Native\\ModuleData\\banner_icons.xml 恢复成原版（Steam 校验文件），颜色扩展只留本模块。");
            }
        }

        private static int[] ShippedIds()
        {
            if (_shippedIds != null)
            {
                return _shippedIds;
            }

            if (_shippedError != null)
            {
                return null;
            }

            try
            {
                string path = Path.Combine(Paths.ModuleRoot, "ModuleData", "banner_icons.xml");
                if (!File.Exists(path))
                {
                    _shippedError = "文件不存在: " + path;
                    return null;
                }

                XmlDocument doc = new XmlDocument();
                doc.Load(path);

                List<int> ids = new List<int>();
                foreach (XmlNode node in doc.GetElementsByTagName("Color"))
                {
                    XmlAttribute attr = node.Attributes == null ? null : node.Attributes["id"];
                    if (attr == null)
                    {
                        continue;
                    }

                    int id;
                    if (int.TryParse(attr.Value, out id) && id >= FirstOwnId)
                    {
                        ids.Add(id);
                    }
                }

                _shippedIds = ids.ToArray();
                return _shippedIds;
            }
            catch (Exception e)
            {
                _shippedError = e.Message;
                return null;
            }
        }

        private static string Join(List<int> ids)
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < ids.Count; i++)
            {
                if (i > 0)
                {
                    sb.Append(", ");
                }

                sb.Append(ids[i]);
            }

            return sb.ToString();
        }
    }
}
