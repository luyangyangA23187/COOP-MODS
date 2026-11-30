using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace CoopBridge
{
    /// <summary>
    /// 统一配置读取：CoopData\mod-config.json 里的一个段（管理器「模组配置」写的就是它）。
    ///
    /// 以前每个模组各写一份 Config.cs，行为已经漂了（有的认旧段名、有的不认注释、
    /// 有的不重启不重读）。这里只做一件事：把「段 → 键值表」读出来；各模组的 Config 类
    /// 保留自己的默认值和说明文案，但不再自己解析 JSON。
    ///
    /// 设计要点：
    ///   · JSONC 安全：// 行注释、/* */ 块注释、尾随逗号都容错（这是人手编辑的文件）；
    ///   · 按文件修改时间缓存，管理器改完不用重启游戏；
    ///   · 缺段/缺键/类型不对一律返回默认值，绝不抛；
    ///   · 段缺失时退回到模块自己的 ModuleData\*config.txt（key=value）。
    /// </summary>
    internal static class Cfg
    {
        private static readonly object Gate = new object();
        private static string _cachedPath;
        private static DateTime _cachedStamp;
        private static Dictionary<string, object> _cachedRoot;

        public static string FilePath
        {
            get { return Paths.ConfigFile; }
        }

        /// <summary>读取 mod-config.json 的一个段。段不存在时返回空表（不是 null）。</summary>
        public static CfgSection Load(string section)
        {
            return Load(section, null);
        }

        /// <summary>段缺失或为空时，退回到 key=value 文本文件（模块自带默认配置）。</summary>
        public static CfgSection Load(string section, string fallbackFile)
        {
            return Load(section, fallbackFile, null);
        }

        /// <summary>
        /// 带旧段名兼容的读取：主段胜出，别名段只补主段没有的键。
        /// 改名过的配置段（如 xpMultiplier → multipleFix）靠它读旧档，不需要用户手改文件。
        /// </summary>
        public static CfgSection Load(string section, string fallbackFile, params string[] aliases)
        {
            Dictionary<string, object> root = Root();
            Dictionary<string, object> dict = Section(root, section);

            if (aliases != null && aliases.Length > 0)
            {
                Dictionary<string, object> merged = dict == null
                    ? new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase)
                    : new Dictionary<string, object>(dict, StringComparer.OrdinalIgnoreCase);

                for (int i = 0; i < aliases.Length; i++)
                {
                    Dictionary<string, object> old = Section(root, aliases[i]);
                    if (old == null)
                    {
                        continue;
                    }

                    foreach (KeyValuePair<string, object> kv in old)
                    {
                        if (!merged.ContainsKey(kv.Key))
                        {
                            merged[kv.Key] = kv.Value;
                        }
                    }
                }

                dict = merged;
            }

            if (dict != null && dict.Count > 0)
            {
                return new CfgSection(section, dict, fallbackFile);
            }

            return new CfgSection(section, ReadKeyValueFile(fallbackFile), fallbackFile);
        }

        private static Dictionary<string, object> Section(Dictionary<string, object> root, string section)
        {
            if (root == null || string.IsNullOrEmpty(section))
            {
                return null;
            }

            object value;
            if (!root.TryGetValue(section, out value))
            {
                return null;
            }

            return value as Dictionary<string, object>;
        }

        public static void Invalidate()
        {
            lock (Gate)
            {
                _cachedRoot = null;
                _cachedPath = null;
                _cachedStamp = DateTime.MinValue;
            }
        }

        private static Dictionary<string, object> Root()
        {
            string path = Paths.ConfigFile;
            DateTime stamp;
            try
            {
                if (!File.Exists(path))
                {
                    return null;
                }

                stamp = File.GetLastWriteTimeUtc(path);
            }
            catch
            {
                return null;
            }

            lock (Gate)
            {
                if (_cachedRoot != null && _cachedPath == path && _cachedStamp == stamp)
                {
                    return _cachedRoot;
                }
            }

            Dictionary<string, object> parsed;
            try
            {
                parsed = new JsonReader(File.ReadAllText(path, Encoding.UTF8)).ReadRoot();
            }
            catch (Exception e)
            {
                Log.Warn("读取 " + path + " 失败，使用模组内置默认值: " + e.Message);
                return null;
            }

            lock (Gate)
            {
                _cachedRoot = parsed;
                _cachedPath = path;
                _cachedStamp = stamp;
            }

            return parsed;
        }

        private static Dictionary<string, object> ReadKeyValueFile(string file)
        {
            Dictionary<string, object> dict = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrEmpty(file))
            {
                return dict;
            }

            try
            {
                if (!File.Exists(file))
                {
                    return dict;
                }

                string[] lines = File.ReadAllLines(file, Encoding.UTF8);
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i].Trim();
                    if (line.Length == 0 || line[0] == '#' || line.StartsWith("//"))
                    {
                        continue;
                    }

                    int eq = line.IndexOf('=');
                    if (eq <= 0)
                    {
                        continue;
                    }

                    string key = line.Substring(0, eq).Trim();
                    string val = line.Substring(eq + 1).Trim();
                    int cm = val.IndexOf("//");
                    if (cm >= 0)
                    {
                        val = val.Substring(0, cm).Trim();
                    }

                    if (key.Length > 0)
                    {
                        dict[key] = val;
                    }
                }
            }
            catch
            {
                // 读不到默认配置就用代码里的默认值
            }

            return dict;
        }

        /// <summary>极小 JSONC 读取器：对象/字符串/数字/布尔/null，够读配置用。</summary>
        private sealed class JsonReader
        {
            private readonly string _text;
            private int _pos;

            public JsonReader(string text)
            {
                _text = text ?? string.Empty;
                _pos = 0;
            }

            public Dictionary<string, object> ReadRoot()
            {
                SkipWs();
                if (_pos >= _text.Length)
                {
                    return null;
                }

                object value = ReadValue();
                return value as Dictionary<string, object>;
            }

            private object ReadValue()
            {
                SkipWs();
                if (_pos >= _text.Length)
                {
                    return null;
                }

                char c = _text[_pos];
                if (c == '{')
                {
                    return ReadObject();
                }

                if (c == '"')
                {
                    return ReadString();
                }

                if (c == '[')
                {
                    SkipBrackets();
                    return null;
                }

                return ReadScalar();
            }

            private Dictionary<string, object> ReadObject()
            {
                Dictionary<string, object> dict = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
                _pos++;

                while (_pos < _text.Length)
                {
                    SkipWs();
                    if (_pos >= _text.Length)
                    {
                        break;
                    }

                    char c = _text[_pos];
                    if (c == '}')
                    {
                        _pos++;
                        break;
                    }

                    if (c == ',' || c == ':')
                    {
                        _pos++;
                        continue;
                    }

                    if (c != '"')
                    {
                        _pos++;
                        continue;
                    }

                    string key = ReadString();
                    SkipWs();
                    if (_pos < _text.Length && _text[_pos] == ':')
                    {
                        _pos++;
                    }

                    dict[key] = ReadValue();
                }

                return dict;
            }

            private void SkipBrackets()
            {
                int depth = 0;
                while (_pos < _text.Length)
                {
                    char c = _text[_pos];
                    if (c == '[')
                    {
                        depth++;
                        _pos++;
                        continue;
                    }

                    if (c == ']')
                    {
                        depth--;
                        _pos++;
                        if (depth <= 0)
                        {
                            return;
                        }
                        continue;
                    }

                    _pos++;
                }
            }

            private string ReadString()
            {
                StringBuilder sb = new StringBuilder();
                _pos++;

                while (_pos < _text.Length)
                {
                    char c = _text[_pos++];
                    if (c == '"')
                    {
                        break;
                    }

                    if (c == '\\' && _pos < _text.Length)
                    {
                        char n = _text[_pos++];
                        if (n == 'n')
                        {
                            sb.Append('\n');
                        }
                        else if (n == 'r')
                        {
                            sb.Append('\r');
                        }
                        else if (n == 't')
                        {
                            sb.Append('\t');
                        }
                        else if (n == 'u')
                        {
                            if (_pos + 4 <= _text.Length)
                            {
                                int code;
                                if (int.TryParse(_text.Substring(_pos, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out code))
                                {
                                    sb.Append((char)code);
                                }
                                _pos += 4;
                            }
                        }
                        else
                        {
                            sb.Append(n);
                        }
                        continue;
                    }

                    sb.Append(c);
                }

                return sb.ToString();
            }

            private object ReadScalar()
            {
                int start = _pos;
                while (_pos < _text.Length)
                {
                    char c = _text[_pos];
                    if (c == ',' || c == '}' || c == ']' || char.IsWhiteSpace(c))
                    {
                        break;
                    }

                    _pos++;
                }

                string token = _text.Substring(start, _pos - start).Trim();
                if (token.Length == 0)
                {
                    return null;
                }

                if (string.Equals(token, "true", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }

                if (string.Equals(token, "false", StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }

                if (string.Equals(token, "null", StringComparison.OrdinalIgnoreCase))
                {
                    return null;
                }

                double d;
                if (double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out d))
                {
                    return d;
                }

                return token;
            }

            private void SkipWs()
            {
                while (_pos < _text.Length)
                {
                    char c = _text[_pos];
                    if (char.IsWhiteSpace(c))
                    {
                        _pos++;
                        continue;
                    }

                    if (c == '/' && _pos + 1 < _text.Length && _text[_pos + 1] == '/')
                    {
                        _pos += 2;
                        while (_pos < _text.Length && _text[_pos] != '\n')
                        {
                            _pos++;
                        }
                        continue;
                    }

                    if (c == '/' && _pos + 1 < _text.Length && _text[_pos + 1] == '*')
                    {
                        _pos += 2;
                        while (_pos + 1 < _text.Length && !(_text[_pos] == '*' && _text[_pos + 1] == '/'))
                        {
                            _pos++;
                        }
                        _pos = Math.Min(_pos + 2, _text.Length);
                        continue;
                    }

                    break;
                }
            }
        }
    }

    /// <summary>一个配置段。所有取值方法都有默认值，键缺失/类型不对时安静返回默认值。</summary>
    internal sealed class CfgSection
    {
        private readonly Dictionary<string, object> _dict;

        public CfgSection(string name, Dictionary<string, object> dict, string fallbackFile)
        {
            Name = name ?? string.Empty;
            _dict = dict ?? new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
            FallbackFile = fallbackFile;
        }

        public string Name { get; private set; }

        /// <summary>段缺失时用的 key=value 文件（可能为 null）。</summary>
        public string FallbackFile { get; private set; }

        public int Count
        {
            get { return _dict.Count; }
        }

        public IEnumerable<string> Keys
        {
            get { return _dict.Keys; }
        }

        public bool Has(string key)
        {
            return key != null && _dict.ContainsKey(key);
        }

        public string Get(string key, string def)
        {
            object value;
            if (key == null || !_dict.TryGetValue(key, out value) || value == null)
            {
                return def;
            }

            string s = value as string;
            if (s != null)
            {
                return s;
            }

            return Convert.ToString(value, CultureInfo.InvariantCulture);
        }

        public bool GetBool(string key, bool def)
        {
            object value;
            if (key == null || !_dict.TryGetValue(key, out value) || value == null)
            {
                return def;
            }

            if (value is bool)
            {
                return (bool)value;
            }

            string s = (value as string ?? string.Empty).Trim();
            if (s == "1" || string.Equals(s, "true", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (s == "0" || string.Equals(s, "false", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            return def;
        }

        public int GetInt(string key, int def, int min, int max)
        {
            double d;
            if (!TryNumber(key, out d))
            {
                return Clamp(def, min, max);
            }

            return Clamp((int)Math.Round(d), min, max);
        }

        public float GetFloat(string key, float def, float min, float max)
        {
            double d;
            if (!TryNumber(key, out d))
            {
                return Clamp(def, min, max);
            }

            return Clamp((float)d, min, max);
        }

        private bool TryNumber(string key, out double value)
        {
            value = 0;
            object raw;
            if (key == null || !_dict.TryGetValue(key, out raw) || raw == null)
            {
                return false;
            }

            if (raw is bool)
            {
                value = (bool)raw ? 1 : 0;
                return true;
            }

            if (raw is double)
            {
                value = (double)raw;
                return true;
            }

            string s = (raw as string ?? string.Empty).Trim();
            return s.Length > 0 && double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
        }

        private static int Clamp(int v, int min, int max)
        {
            if (v < min)
            {
                return min;
            }

            if (v > max)
            {
                return max;
            }

            return v;
        }

        private static float Clamp(float v, float min, float max)
        {
            if (v < min)
            {
                return min;
            }

            if (v > max)
            {
                return max;
            }

            return v;
        }
    }
}
