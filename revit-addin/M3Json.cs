using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

#if REVIT_NET8
using System.Text.Json;
#else
using System.Web.Script.Serialization;
#endif

namespace M3MAR.RevitAddin
{
    /// <summary>
    /// Zero-NuGet JSON helper backed by built-in System.Text.Json (.NET 8) and
    /// built-in System.Web.Script.Serialization (.NET Framework 4.8) — eliminating
    /// Newtonsoft.Json assembly conflicts inside Autodesk Revit 2020-2026 forever.
    /// </summary>
    public static class M3Json
    {
        public static Dictionary<string, object?> ParseObject(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return new Dictionary<string, object?>();
#if REVIT_NET8
            using var doc = JsonDocument.Parse(json);
            return ConvertElement(doc.RootElement) as Dictionary<string, object?> ?? new Dictionary<string, object?>();
#else
            var ser = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            return ser.Deserialize<Dictionary<string, object?>>(json) ?? new Dictionary<string, object?>();
#endif
        }

#if REVIT_NET8
        private static object? ConvertElement(JsonElement el)
        {
            switch (el.ValueKind)
            {
                case JsonValueKind.Object:
                    var dict = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
                    foreach (var prop in el.EnumerateObject()) dict[prop.Name] = ConvertElement(prop.Value);
                    return dict;
                case JsonValueKind.Array:
                    var list = new List<object?>();
                    foreach (var item in el.EnumerateArray()) list.Add(ConvertElement(item));
                    return list;
                case JsonValueKind.String:
                    return el.GetString();
                case JsonValueKind.Number:
                    if (el.TryGetInt64(out long l)) return l;
                    return el.GetDouble();
                case JsonValueKind.True:
                    return true;
                case JsonValueKind.False:
                    return false;
                default:
                    return null;
            }
        }
#endif

        public static string Serialize(object? value)
        {
            var sb = new StringBuilder(512);
            WriteValue(sb, value);
            return sb.ToString();
        }

        private static void WriteValue(StringBuilder sb, object? value)
        {
            if (value == null) { sb.Append("null"); return; }
            switch (value)
            {
                case bool b: sb.Append(b ? "true" : "false"); break;
                case string s: WriteString(sb, s); break;
                case int i: sb.Append(i.ToString(CultureInfo.InvariantCulture)); break;
                case long l: sb.Append(l.ToString(CultureInfo.InvariantCulture)); break;
                case double d:
                    sb.Append(double.IsNaN(d) || double.IsInfinity(d) ? "0" : d.ToString("G15", CultureInfo.InvariantCulture));
                    break;
                case float f:
                    sb.Append(float.IsNaN(f) || float.IsInfinity(f) ? "0" : f.ToString("G7", CultureInfo.InvariantCulture));
                    break;
                case IDictionary dict:
                    sb.Append('{');
                    bool first = true;
                    foreach (DictionaryEntry kv in dict)
                    {
                        if (!first) sb.Append(',');
                        first = false;
                        WriteString(sb, kv.Key?.ToString() ?? string.Empty);
                        sb.Append(':');
                        WriteValue(sb, kv.Value);
                    }
                    sb.Append('}');
                    break;
                case IEnumerable list:
                    sb.Append('[');
                    bool firstItem = true;
                    foreach (var item in list)
                    {
                        if (!firstItem) sb.Append(',');
                        firstItem = false;
                        WriteValue(sb, item);
                    }
                    sb.Append(']');
                    break;
                default:
                    WriteString(sb, value.ToString() ?? string.Empty);
                    break;
            }
        }

        private static void WriteString(StringBuilder sb, string s)
        {
            sb.Append('"');
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20) sb.Append($"\\u{(int)c:x4}");
                        else sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
        }

        public static string GetString(IDictionary<string, object?> dict, string key, string fallback = "")
        {
            if (TryGet(dict, key, out object? v) && v != null) return v.ToString() ?? fallback;
            return fallback;
        }

        public static bool GetBool(IDictionary<string, object?> dict, string key, bool fallback = false)
        {
            if (TryGet(dict, key, out object? v) && v != null)
            {
                if (v is bool b) return b;
                if (bool.TryParse(v.ToString(), out bool parsed)) return parsed;
            }
            return fallback;
        }

        public static int GetInt(IDictionary<string, object?> dict, string key, int fallback = 0)
        {
            if (TryGet(dict, key, out object? v) && v != null)
            {
                try { return Convert.ToInt32(v, CultureInfo.InvariantCulture); } catch { }
            }
            return fallback;
        }

        public static double GetDouble(IDictionary<string, object?> dict, string key, double fallback = 0.0)
        {
            if (TryGet(dict, key, out object? v) && v != null)
            {
                try { return Convert.ToDouble(v, CultureInfo.InvariantCulture); } catch { }
            }
            return fallback;
        }

        public static Dictionary<string, object?> GetObj(IDictionary<string, object?> dict, string key)
        {
            if (TryGet(dict, key, out object? v) && v is Dictionary<string, object?> d) return d;
            return new Dictionary<string, object?>();
        }

        public static List<object?> GetList(IDictionary<string, object?> dict, string key)
        {
            if (TryGet(dict, key, out object? v))
            {
                if (v is List<object?> l) return l;
                if (v is object?[] arr) return new List<object?>(arr);
                if (v is ArrayList al)
                {
                    var outList = new List<object?>(al.Count);
                    foreach (var x in al) outList.Add(x);
                    return outList;
                }
            }
            return new List<object?>();
        }

        private static bool TryGet(IDictionary<string, object?> dict, string key, out object? val)
        {
            if (dict.TryGetValue(key, out val)) return true;
            foreach (var kv in dict)
            {
                if (kv.Key.Equals(key, StringComparison.OrdinalIgnoreCase))
                {
                    val = kv.Value;
                    return true;
                }
            }
            val = null;
            return false;
        }
    }
}
