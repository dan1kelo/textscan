using System.Collections.Generic;
using System.IO;
using System.Text;
using TextScan.Models;

namespace TextScan.Services
{
    public class ExportService
    {
        private static readonly Encoding Utf8WithBom = new UTF8Encoding(true);

        public void SaveText(string path, string text)
        {
            File.WriteAllText(path, (text ?? string.Empty).Replace("\r\n", "\n").Replace("\n", "\r\n"), Utf8WithBom);
        }
        public void SaveRtf(string path, string title, string text)
        {
            var rtf = new StringBuilder();
            rtf.Append(@"{\rtf1\ansi\ansicpg1251\deff0{\fonttbl{\f0 Times New Roman;}}\fs28");
            if (!string.IsNullOrEmpty(title)) rtf.Append(@"\qc\b ").Append(Escape(title)).Append(@"\b0\par\ql\par ");
            foreach (string line in (text ?? string.Empty).Replace("\r\n", "\n").Split('\n'))
            {
                rtf.Append(@"\fi709 ").Append(Escape(line)).Append(@"\par ");
            }
            rtf.Append('}');
            File.WriteAllText(path, rtf.ToString(), Encoding.ASCII);
        }

        public void SaveEntitiesCsv(string path, IEnumerable<ExtractedEntity> entities)
        {
            var csv = new StringBuilder();
            csv.AppendLine("Тип;Значення;Позиція;Перевірка");
            foreach (ExtractedEntity e in entities)
            {
                csv.AppendLine(string.Join(";", new[]
                {
                    EntityExtractor.GetTypeName(e.Type), Quote(e.Value), e.Position.ToString(),
                    e.IsValid ? "коректне" : "сумнівне"
                }));
            }
            File.WriteAllText(path, csv.ToString(), Utf8WithBom);
        }

        public static string Escape(string text)
        {
            var sb = new StringBuilder();
            foreach (char c in text)
            {
                if (c == '\\' || c == '{' || c == '}') sb.Append('\\').Append(c);
                else if (c == '\t') sb.Append(@"\tab ");
                else if (c < 128) sb.Append(c);
                else sb.Append(@"\u").Append((short)c).Append('?');
            }
            return sb.ToString();
        }

        private static string Quote(string value)
        {
            if (value == null) return string.Empty;
            return value.IndexOfAny(new[] { ';', '"', '\n' }) >= 0 ? "\"" + value.Replace("\"", "\"\"") + "\"" : value;
        }
    }
}
