using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace WiseClean.Core
{
    /// <summary>极简 JSON 读写（够用且无外部依赖）。</summary>
    internal static class Json
    {
        // ---------------- 写 ----------------
        public static string Escape(string s)
        {
            if (s == null) return "null";
            StringBuilder sb = new StringBuilder(s.Length + 8);
            sb.Append('"');
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    default:
                        if (c < 32) sb.Append("\\u").Append(((int)c).ToString("x4"));
                        else sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
            return sb.ToString();
        }

        public static string Arr(List<string> items)
        {
            if (items == null) return "[]";
            StringBuilder sb = new StringBuilder("[");
            for (int i = 0; i < items.Count; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append(Escape(items[i]));
            }
            sb.Append(']');
            return sb.ToString();
        }

        public static string Num(long v) { return v.ToString(CultureInfo.InvariantCulture); }
        public static string Num(double v) { return v.ToString("0.###", CultureInfo.InvariantCulture); }
        public static string Bool(bool b) { return b ? "true" : "false"; }

        // ---------------- 读 ----------------
        public static Dictionary<string, object> ParseObject(string json)
        {
            int i = 0;
            object o = ParseValue(json, ref i);
            Dictionary<string, object> d = o as Dictionary<string, object>;
            return d ?? new Dictionary<string, object>();
        }

        public static List<object> ParseArray(string json)
        {
            int i = 0;
            object o = ParseValue(json, ref i);
            List<object> l = o as List<object>;
            return l ?? new List<object>();
        }

        private static object ParseValue(string s, ref int i)
        {
            SkipWs(s, ref i);
            if (i >= s.Length) return null;
            char c = s[i];
            if (c == '{') return ParseObj(s, ref i);
            if (c == '[') return ParseArr(s, ref i);
            if (c == '"') return ParseString(s, ref i);
            if (s.Length - i >= 4 && string.Compare(s, i, "true", 0, 4, true) == 0) { i += 4; return true; }
            if (s.Length - i >= 5 && string.Compare(s, i, "false", 0, 5, true) == 0) { i += 5; return false; }
            if (s.Length - i >= 4 && string.Compare(s, i, "null", 0, 4, true) == 0) { i += 4; return null; }
            return ParseNumber(s, ref i);
        }

        private static Dictionary<string, object> ParseObj(string s, ref int i)
        {
            Dictionary<string, object> d = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
            i++; // {
            while (i < s.Length)
            {
                SkipWs(s, ref i);
                if (i < s.Length && s[i] == '}') { i++; break; }
                if (i < s.Length && s[i] == ',') { i++; continue; }
                if (i >= s.Length) break;
                string key = ParseString(s, ref i);
                SkipWs(s, ref i);
                if (i < s.Length && s[i] == ':') i++;
                object val = ParseValue(s, ref i);
                if (key != null) d[key] = val;
                SkipWs(s, ref i);
                if (i < s.Length && s[i] == '}') { i++; break; }
            }
            return d;
        }

        private static List<object> ParseArr(string s, ref int i)
        {
            List<object> l = new List<object>();
            i++; // [
            while (i < s.Length)
            {
                SkipWs(s, ref i);
                if (i < s.Length && s[i] == ']') { i++; break; }
                if (i < s.Length && s[i] == ',') { i++; continue; }
                if (i >= s.Length) break;
                l.Add(ParseValue(s, ref i));
            }
            return l;
        }

        private static string ParseString(string s, ref int i)
        {
            SkipWs(s, ref i);
            if (i >= s.Length || s[i] != '"') return null;
            i++;
            StringBuilder sb = new StringBuilder();
            while (i < s.Length)
            {
                char c = s[i++];
                if (c == '"') break;
                if (c == '\\' && i < s.Length)
                {
                    char e = s[i++];
                    switch (e)
                    {
                        case 'n': sb.Append('\n'); break;
                        case 'r': sb.Append('\r'); break;
                        case 't': sb.Append('\t'); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'u':
                            if (i + 3 < s.Length)
                            {
                                int code = int.Parse(s.Substring(i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                                sb.Append((char)code);
                                i += 4;
                            }
                            break;
                        default: sb.Append(e); break;
                    }
                }
                else sb.Append(c);
            }
            return sb.ToString();
        }

        private static object ParseNumber(string s, ref int i)
        {
            int start = i;
            while (i < s.Length && ("+-0123456789.eE".IndexOf(s[i]) >= 0)) i++;
            if (i == start) { i++; return null; }
            double d;
            if (double.TryParse(s.Substring(start, i - start), NumberStyles.Float, CultureInfo.InvariantCulture, out d))
                return d;
            return null;
        }

        private static void SkipWs(string s, ref int i)
        {
            while (i < s.Length && (s[i] == ' ' || s[i] == '\t' || s[i] == '\r' || s[i] == '\n')) i++;
        }

        // ---------------- 便捷取值 ----------------
        public static string Str(Dictionary<string, object> d, string key, string def)
        {
            object o;
            if (d != null && d.TryGetValue(key, out o) && o != null) return o.ToString();
            return def;
        }

        public static long Long(Dictionary<string, object> d, string key, long def)
        {
            object o;
            if (d != null && d.TryGetValue(key, out o) && o != null)
            {
                try { return (long)Convert.ToDouble(o, CultureInfo.InvariantCulture); } catch { }
            }
            return def;
        }

        public static bool BoolVal(Dictionary<string, object> d, string key, bool def)
        {
            object o;
            if (d != null && d.TryGetValue(key, out o) && o != null)
            {
                if (o is bool) return (bool)o;
                string s = o.ToString();
                return string.Equals(s, "true", StringComparison.OrdinalIgnoreCase);
            }
            return def;
        }

        public static List<string> StrList(Dictionary<string, object> d, string key)
        {
            List<string> r = new List<string>();
            object o;
            if (d != null && d.TryGetValue(key, out o))
            {
                List<object> l = o as List<object>;
                if (l != null) foreach (object x in l) if (x != null) r.Add(x.ToString());
            }
            return r;
        }
    }
}
