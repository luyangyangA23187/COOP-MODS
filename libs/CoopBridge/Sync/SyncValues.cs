using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace CoopBridge.Sync
{
    /// <summary>
    /// 负载编码器：把一串有类型的值写成 `长度:内容` 的拼接串（自定界，不需要转义）。
    ///
    /// 为什么不用 JSON / protobuf：
    ///   · 主 DLL 不引用 protobuf，也不该为了同步再引一个 JSON 库（还不能联网装包）；
    ///   · 内容里会出现中文、物品名、玩家给的理由，用分隔符拼串迟早被这些字符咬到，
    ///     长度前缀对任意内容（含换行、分隔符本身）都安全。
    /// </summary>
    internal sealed class SyncWriter
    {
        private readonly List<string> _fields = new List<string>();

        public int Count
        {
            get { return _fields.Count; }
        }

        public SyncWriter Add(string value)
        {
            _fields.Add(value ?? string.Empty);
            return this;
        }

        public SyncWriter Add(int value)
        {
            _fields.Add(value.ToString(CultureInfo.InvariantCulture));
            return this;
        }

        public SyncWriter Add(bool value)
        {
            _fields.Add(value ? "1" : "0");
            return this;
        }

        /// <summary>写一个字符串列表（先写条数，再逐条写）。null 视作空列表。</summary>
        public SyncWriter AddList(IEnumerable<string> values)
        {
            List<string> items = new List<string>();
            if (values != null)
            {
                foreach (string v in values)
                {
                    items.Add(v);
                }
            }

            Add(items.Count);
            for (int i = 0; i < items.Count; i++)
            {
                Add(items[i]);
            }

            return this;
        }

        public string Encode()
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < _fields.Count; i++)
            {
                string v = _fields[i];
                sb.Append(v.Length.ToString(CultureInfo.InvariantCulture)).Append(':').Append(v);
            }

            return sb.ToString();
        }
    }

    /// <summary>负载解码器（游标式，顺序读）。格式见 <see cref="SyncWriter"/>。</summary>
    internal sealed class SyncReader
    {
        private readonly string _payload;
        private int _cursor;

        private SyncReader(string payload)
        {
            _payload = payload ?? string.Empty;
        }

        public static SyncReader Parse(string payload)
        {
            return new SyncReader(payload);
        }

        /// <summary>编码坏掉（长度越界/缺冒号）后为 true；调用方可以据此拒绝请求而不是用半份数据。
        public bool Malformed { get; private set; }

        public bool AtEnd
        {
            get { return _cursor >= _payload.Length; }
        }

        public string Str(string fallback = "")
        {
            if (Malformed || _cursor >= _payload.Length)
            {
                return fallback;
            }

            int colon = _payload.IndexOf(':', _cursor);
            if (colon < 0)
            {
                Malformed = true;
                return fallback;
            }

            int len;
            if (!int.TryParse(_payload.Substring(_cursor, colon - _cursor), NumberStyles.Integer,
                    CultureInfo.InvariantCulture, out len) || len < 0)
            {
                Malformed = true;
                return fallback;
            }

            int start = colon + 1;
            if (start + len > _payload.Length)
            {
                Malformed = true;
                return fallback;
            }

            string value = _payload.Substring(start, len);
            _cursor = start + len;
            return value;
        }

        public int Int(int fallback = 0)
        {
            string s = Str(null);
            if (s == null)
            {
                return fallback;
            }

            int v;
            return int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out v) ? v : fallback;
        }

        public bool Bool(bool fallback = false)
        {
            string s = Str(null);
            if (string.IsNullOrEmpty(s))
            {
                return fallback;
            }

            return s == "1" || s.Equals("true", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>读 <see cref="SyncWriter.AddList"/> 写出的列表。条数异常时返回空列表。</summary>
        public List<string> StrList()
        {
            List<string> items = new List<string>();
            int count = Int(0);
            if (count < 0 || count > 100000)
            {
                Malformed = true;
                return items;
            }

            for (int i = 0; i < count; i++)
            {
                items.Add(Str());
            }

            return items;
        }
    }
}
