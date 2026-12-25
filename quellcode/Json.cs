// Kleiner JSON-Leser und -Schreiber fuer die Einstellungen. Spart im Hintergrund das grosse Web-Paket von Windows.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Cockpit
{
    public static class Json
    {
        public static string Write(object o) { var b = new StringBuilder(); W(b, o); return b.ToString(); }
        static void W(StringBuilder b, object o)
        {
            if (o == null) b.Append("null"); else if (o is bool) b.Append((bool)o ? "true" : "false"); else if (o is int) b.Append(((int)o).ToString(CultureInfo.InvariantCulture)); else if (o is string) S(b, (string)o);
            else if (o is IDictionary) { b.Append('{'); bool f = true; foreach (DictionaryEntry e in (IDictionary)o) { if (!f) b.Append(','); f = false; S(b, (string)e.Key); b.Append(':'); W(b, e.Value); } b.Append('}'); }
            else if (o is IEnumerable) { b.Append('['); bool f = true; foreach (var e in (IEnumerable)o) { if (!f) b.Append(','); f = false; W(b, e); } b.Append(']'); }
            else { b.Append('{'); bool f = true; foreach (var p in o.GetType().GetProperties().Where(x => x.CanRead && x.CanWrite)) { if (!f) b.Append(','); f = false; S(b, p.Name); b.Append(':'); W(b, p.GetValue(o, null)); } b.Append('}'); }
        }
        static void S(StringBuilder b, string s)
        {
            b.Append('"'); foreach (char c in s) if (c == '"' || c == '\\') b.Append('\\').Append(c); else if (c < 32 || c > 126) b.Append("\\u").Append(((int)c).ToString("x4")); else b.Append(c); b.Append('"');
        }

        public static T Read<T>(string s) { int i = 0; object o = V(s, ref i); Skip(s, ref i); if (i != s.Length) throw new FormatException(); return (T)To(o, typeof(T)); }
        static object To(object o, Type t)
        {
            if (o == null) return null;
            if (t == typeof(string)) return Convert.ToString(o, CultureInfo.InvariantCulture); if (t == typeof(int)) return Convert.ToInt32(o, CultureInfo.InvariantCulture); if (t == typeof(bool)) return (bool)o;
            object r = Activator.CreateInstance(t); var l = r as IList; var d = r as IDictionary;
            if (l != null) { foreach (var e in (List<object>)o) l.Add(To(e, t.GetGenericArguments()[0])); return r; }
            var m = (Dictionary<string, object>)o; if (d != null) { foreach (var e in m) d[e.Key] = To(e.Value, t.GetGenericArguments()[1]); return r; }
            foreach (var e in m) { var p = t.GetProperty(e.Key); if (p != null && p.CanWrite && (e.Value != null || !p.PropertyType.IsValueType)) p.SetValue(r, To(e.Value, p.PropertyType), null); }
            return r;
        }
        static void Skip(string s, ref int i) { while (i < s.Length && char.IsWhiteSpace(s[i])) i++; }
        static void Need(string s, ref int i, char c) { Skip(s, ref i); if (s[i++] != c) throw new FormatException(); }
        static object V(string s, ref int i)
        {
            Skip(s, ref i); char c = s[i];
            if (c == '"') return Str(s, ref i);
            if (c == '[') { i++; var l = new List<object>(); Skip(s, ref i); if (s[i] == ']') { i++; return l; } while (true) { l.Add(V(s, ref i)); Skip(s, ref i); if (s[i++] == ']') return l; if (s[i - 1] != ',') throw new FormatException(); } }
            if (c == '{') { i++; var d = new Dictionary<string, object>(); Skip(s, ref i); if (s[i] == '}') { i++; return d; } while (true) { Skip(s, ref i); string k = Str(s, ref i); Need(s, ref i, ':'); d[k] = V(s, ref i); Skip(s, ref i); if (s[i++] == '}') return d; if (s[i - 1] != ',') throw new FormatException(); } }
            int a = i; while (i < s.Length && ",]} \t\r\n".IndexOf(s[i]) < 0) i++; string w = s.Substring(a, i - a);
            if (w == "true") return true; if (w == "false") return false; if (w == "null") return null; return double.Parse(w, CultureInfo.InvariantCulture);
        }
        static string Str(string s, ref int i)
        {
            if (s[i++] != '"') throw new FormatException(); var b = new StringBuilder();
            while (true)
            {
                char c = s[i++]; if (c == '"') return b.ToString(); if (c != '\\') { b.Append(c); continue; }
                c = s[i++]; if (c == 'u') { b.Append((char)Convert.ToInt32(s.Substring(i, 4), 16)); i += 4; } else b.Append(c == 'n' ? '\n' : c == 'r' ? '\r' : c == 't' ? '\t' : c == 'b' ? '\b' : c == 'f' ? '\f' : c);
            }
        }
    }
}
