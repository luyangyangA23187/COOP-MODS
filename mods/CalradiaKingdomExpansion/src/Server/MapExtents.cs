using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;

namespace CalradiaKingdomExpansion
{
    /// <summary>SceneObj\Main_map_ds\extents.json 的内容；由同步脚本从场景里的 border_min / border_max 实体算出。</summary>
    internal sealed class MapExtents
    {
        public float MinX;
        public float MinY;
        public float MaxX;
        public float MaxY;
        public float MaxHeight;
        public float TerrainX;
        public float TerrainY;

        public static MapExtents Load(string path)
        {
            if (!File.Exists(path))
            {
                return null;
            }

            string json = File.ReadAllText(path);
            float[] min = Pair(json, "borderMin");
            float[] max = Pair(json, "borderMax");
            float[] terrain = Pair(json, "terrainSize");
            float height = Single(json, "borderMaxHeight");
            if (min == null || max == null || terrain == null || float.IsNaN(height))
            {
                return null;
            }

            return new MapExtents
            {
                MinX = min[0],
                MinY = min[1],
                MaxX = max[0],
                MaxY = max[1],
                MaxHeight = height,
                TerrainX = terrain[0],
                TerrainY = terrain[1],
            };
        }

        public override string ToString()
        {
            return string.Format(CultureInfo.InvariantCulture,
                "border=({0},{1})..({2},{3}) maxHeight={4} terrain=({5},{6})",
                MinX, MinY, MaxX, MaxY, MaxHeight, TerrainX, TerrainY);
        }

        private static float[] Pair(string json, string key)
        {
            Match m = Regex.Match(json, "\"" + key + "\"\\s*:\\s*\\[\\s*([-0-9.eE+]+)\\s*,\\s*([-0-9.eE+]+)\\s*\\]");
            if (!m.Success)
            {
                return null;
            }

            return new[] { Number(m.Groups[1].Value), Number(m.Groups[2].Value) };
        }

        private static float Single(string json, string key)
        {
            Match m = Regex.Match(json, "\"" + key + "\"\\s*:\\s*([-0-9.eE+]+)");
            return m.Success ? Number(m.Groups[1].Value) : float.NaN;
        }

        private static float Number(string text)
        {
            float v;
            return float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : float.NaN;
        }
    }
}
