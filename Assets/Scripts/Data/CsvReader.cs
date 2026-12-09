using System.Collections.Generic;
using System.Text;

namespace SoapStudio
{
    /// <summary>Small CSV reader: header row, quoted fields, doubled quotes, CRLF or LF.</summary>
    public static class CsvReader
    {
        public static List<Dictionary<string, string>> Parse(string text)
        {
            var rows = new List<Dictionary<string, string>>();
            var records = SplitRecords(text ?? string.Empty);
            if (records.Count == 0) return rows;
            var header = records[0];
            for (int r = 1; r < records.Count; r++)
            {
                var fields = records[r];
                if (fields.Count == 1 && fields[0].Trim().Length == 0) continue;
                var row = new Dictionary<string, string>();
                for (int c = 0; c < header.Count; c++)
                    row[header[c].Trim()] = c < fields.Count ? fields[c].Trim() : string.Empty;
                rows.Add(row);
            }
            return rows;
        }

        static List<List<string>> SplitRecords(string text)
        {
            var records = new List<List<string>>();
            var current = new List<string>();
            var field = new StringBuilder();
            bool quoted = false;
            for (int i = 0; i < text.Length; i++)
            {
                char ch = text[i];
                if (quoted)
                {
                    if (ch == '"')
                    {
                        if (i + 1 < text.Length && text[i + 1] == '"') { field.Append('"'); i++; }
                        else quoted = false;
                    }
                    else field.Append(ch);
                    continue;
                }
                if (ch == '"') quoted = true;
                else if (ch == ',') { current.Add(field.ToString()); field.Length = 0; }
                else if (ch == '\n' || ch == '\r')
                {
                    if (ch == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
                    current.Add(field.ToString()); field.Length = 0;
                    records.Add(current);
                    current = new List<string>();
                }
                else field.Append(ch);
            }
            if (field.Length > 0 || current.Count > 0) { current.Add(field.ToString()); records.Add(current); }
            return records;
        }

        public static int Int(Dictionary<string, string> row, string key, int fallback = 0)
        {
            string s; int v;
            return row.TryGetValue(key, out s) && int.TryParse(s, System.Globalization.NumberStyles.Integer,
                System.Globalization.CultureInfo.InvariantCulture, out v) ? v : fallback;
        }

        public static string Str(Dictionary<string, string> row, string key, string fallback = "")
        {
            string s;
            return row.TryGetValue(key, out s) && s.Length > 0 ? s : fallback;
        }
    }
}
