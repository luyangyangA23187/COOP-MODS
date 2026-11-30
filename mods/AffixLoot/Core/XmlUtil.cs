using System;
using System.Globalization;
using System.Xml;

namespace AffixLoot
{
    /// <summary>读 XML 属性的一点点封装：一律 InvariantCulture，取不到就用默认值。</summary>
    internal static class XmlUtil
    {
        public static string ReadString(XmlNode node, string name)
        {
            if (node == null || node.Attributes == null)
            {
                return null;
            }
            XmlAttribute attr = node.Attributes[name];
            return attr == null ? null : attr.Value;
        }

        public static string ReadString(XmlNode node, string name, string fallback)
        {
            string value = ReadString(node, name);
            return string.IsNullOrEmpty(value) ? fallback : value;
        }

        public static int ReadInt(XmlNode node, string name, int fallback)
        {
            string raw = ReadString(node, name);
            int value;
            if (!string.IsNullOrEmpty(raw) && int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out value))
            {
                return value;
            }
            return fallback;
        }

        public static float ReadFloat(XmlNode node, string name, float fallback)
        {
            string raw = ReadString(node, name);
            float value;
            if (!string.IsNullOrEmpty(raw) && float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out value))
            {
                return value;
            }
            return fallback;
        }

        public static bool ReadBool(XmlNode node, string name, bool fallback)
        {
            string raw = ReadString(node, name);
            if (string.IsNullOrEmpty(raw))
            {
                return fallback;
            }
            raw = raw.Trim().ToLowerInvariant();
            if (raw == "1" || raw == "true" || raw == "yes") { return true; }
            if (raw == "0" || raw == "false" || raw == "no") { return false; }
            return fallback;
        }
    }
}
