// 极简 JSON 读取器。
//
// 为什么不用现成的：本库是源码级共享库，要同时编进六个模组、双端同一份 DLL，
// 不能因为一个"读配置文件"的小需求去引 Newtonsoft / System.Text.Json（前者双端版本打架，
// 后者 netstandard2.0 要额外 NuGet 包）。这里只实现 ui_sections.json 需要的那部分：
// 对象、数组、字符串（含 \u 转义）、数字、true/false/null，遇到不支持的东西直接报行号。
//
// 读出来的形状：对象 → Dictionary<string, object>，数组 → List<object>，
// 字符串 → string，数字 → double，布尔 → bool，null → null。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace CoopUiExtender
{
    internal static class JsonLite
    {
        /// <summary>解析整段 JSON。失败抛 FormatException（带行列号）。</summary>
        public static object Parse(string text)
        {
            if (text == null)
            {
                throw new FormatException("JSON 内容为空");
            }

            int index = 0;
            object value = ParseValue(text, ref index);
            SkipWhitespace(text, ref index);
            if (index < text.Length)
            {
                throw Error("结尾还有多余内容", text, index);
            }
            return value;
        }

        // ---- 取值小工具（业务解析用，容错、不抛） ----

        public static Dictionary<string, object> AsObject(object value)
        {
            return value as Dictionary<string, object>;
        }

        public static List<object> AsArray(object value)
        {
            return value as List<object>;
        }

        public static string Str(Dictionary<string, object> obj, string key, string fallback = null)
        {
            object value;
            if (obj == null || !obj.TryGetValue(key, out value) || value == null)
            {
                return fallback;
            }
            string text = value as string;
            if (text != null)
            {
                return text;
            }
            return Convert.ToString(value, CultureInfo.InvariantCulture) ?? fallback;
        }

        public static double Num(Dictionary<string, object> obj, string key, double fallback)
        {
            object value;
            if (obj == null || !obj.TryGetValue(key, out value) || value == null)
            {
                return fallback;
            }
            if (value is double)
            {
                return (double)value;
            }
            double parsed;
            if (value is string && double.TryParse((string)value, NumberStyles.Float,
                    CultureInfo.InvariantCulture, out parsed))
            {
                return parsed;
            }
            return fallback;
        }

        public static bool Bool(Dictionary<string, object> obj, string key, bool fallback)
        {
            object value;
            if (obj == null || !obj.TryGetValue(key, out value) || value == null)
            {
                return fallback;
            }
            if (value is bool)
            {
                return (bool)value;
            }
            string text = value as string;
            if (text != null)
            {
                return string.Equals(text, "true", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(text, "1", StringComparison.Ordinal);
            }
            return fallback;
        }

        // ---- 递归下降 ----

        private static object ParseValue(string text, ref int index)
        {
            SkipWhitespace(text, ref index);
            if (index >= text.Length)
            {
                throw Error("意外的结尾", text, index);
            }

            char c = text[index];
            switch (c)
            {
                case '{':
                    return ParseObject(text, ref index);
                case '[':
                    return ParseArray(text, ref index);
                case '"':
                    return ParseString(text, ref index);
                case 't':
                    Expect(text, ref index, "true");
                    return true;
                case 'f':
                    Expect(text, ref index, "false");
                    return false;
                case 'n':
                    Expect(text, ref index, "null");
                    return null;
                default:
                    if (c == '-' || (c >= '0' && c <= '9'))
                    {
                        return ParseNumber(text, ref index);
                    }
                    throw Error("无法识别的字符 '" + c + "'", text, index);
            }
        }

        private static Dictionary<string, object> ParseObject(string text, ref int index)
        {
            Dictionary<string, object> result = new Dictionary<string, object>(StringComparer.Ordinal);
            index++; // '{'
            SkipWhitespace(text, ref index);
            if (index < text.Length && text[index] == '}')
            {
                index++;
                return result;
            }

            while (true)
            {
                SkipWhitespace(text, ref index);
                if (index >= text.Length || text[index] != '"')
                {
                    throw Error("对象的键必须是字符串", text, index);
                }
                string key = ParseString(text, ref index);
                SkipWhitespace(text, ref index);
                if (index >= text.Length || text[index] != ':')
                {
                    throw Error("键后面缺 ':'", text, index);
                }
                index++;
                result[key] = ParseValue(text, ref index);

                SkipWhitespace(text, ref index);
                if (index >= text.Length)
                {
                    throw Error("对象没有闭合", text, index);
                }
                if (text[index] == ',')
                {
                    index++;
                    continue;
                }
                if (text[index] == '}')
                {
                    index++;
                    return result;
                }
                throw Error("对象里缺 ',' 或 '}'", text, index);
            }
        }

        private static List<object> ParseArray(string text, ref int index)
        {
            List<object> result = new List<object>();
            index++; // '['
            SkipWhitespace(text, ref index);
            if (index < text.Length && text[index] == ']')
            {
                index++;
                return result;
            }

            while (true)
            {
                result.Add(ParseValue(text, ref index));
                SkipWhitespace(text, ref index);
                if (index >= text.Length)
                {
                    throw Error("数组没有闭合", text, index);
                }
                if (text[index] == ',')
                {
                    index++;
                    continue;
                }
                if (text[index] == ']')
                {
                    index++;
                    return result;
                }
                throw Error("数组里缺 ',' 或 ']'", text, index);
            }
        }

        private static string ParseString(string text, ref int index)
        {
            index++; // '"'
            StringBuilder sb = new StringBuilder();
            while (index < text.Length)
            {
                char c = text[index++];
                if (c == '"')
                {
                    return sb.ToString();
                }
                if (c != '\\')
                {
                    sb.Append(c);
                    continue;
                }

                if (index >= text.Length)
                {
                    break;
                }

                char escape = text[index++];
                switch (escape)
                {
                    case '"': sb.Append('"'); break;
                    case '\\': sb.Append('\\'); break;
                    case '/': sb.Append('/'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'n': sb.Append('\n'); break;
                    case 'r': sb.Append('\r'); break;
                    case 't': sb.Append('\t'); break;
                    case 'u':
                        if (index + 4 > text.Length)
                        {
                            throw Error("\\u 转义不完整", text, index);
                        }
                        string hex = text.Substring(index, 4);
                        index += 4;
                        ushort code;
                        if (!ushort.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out code))
                        {
                            throw Error("\\u 转义不是十六进制", text, index - 4);
                        }
                        sb.Append((char)code);
                        break;
                    default:
                        throw Error("不支持的转义 \\" + escape, text, index - 1);
                }
            }
            throw Error("字符串没有闭合", text, index);
        }

        private static double ParseNumber(string text, ref int index)
        {
            int start = index;
            if (text[index] == '-')
            {
                index++;
            }
            while (index < text.Length && (char.IsDigit(text[index]) || text[index] == '.'
                || text[index] == 'e' || text[index] == 'E' || text[index] == '+' || text[index] == '-'))
            {
                index++;
            }
            string slice = text.Substring(start, index - start);
            double value;
            if (!double.TryParse(slice, NumberStyles.Float, CultureInfo.InvariantCulture, out value))
            {
                throw Error("数字格式不对：" + slice, text, start);
            }
            return value;
        }

        private static void Expect(string text, ref int index, string literal)
        {
            if (index + literal.Length > text.Length
                || string.CompareOrdinal(text, index, literal, 0, literal.Length) != 0)
            {
                throw Error("应为 " + literal, text, index);
            }
            index += literal.Length;
        }

        private static void SkipWhitespace(string text, ref int index)
        {
            while (index < text.Length)
            {
                char c = text[index];
                if (c == ' ' || c == '\t' || c == '\r' || c == '\n')
                {
                    index++;
                    continue;
                }
                break;
            }
        }

        private static FormatException Error(string message, string text, int index)
        {
            int line = 1;
            int column = 1;
            int limit = Math.Min(index, text == null ? 0 : text.Length);
            for (int i = 0; i < limit; i++)
            {
                if (text[i] == '\n')
                {
                    line++;
                    column = 1;
                }
                else
                {
                    column++;
                }
            }
            return new FormatException(message + "（第 " + line + " 行第 " + column + " 列）");
        }
    }
}
