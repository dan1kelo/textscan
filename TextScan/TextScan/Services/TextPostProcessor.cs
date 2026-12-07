using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using TextScan.Models;

namespace TextScan.Services
{
    public class TextPostProcessor
    {
        private static readonly Dictionary<char, char> LatinToCyrillic = new Dictionary<char, char>
        {
            { 'a', 'а' }, { 'e', 'е' }, { 'o', 'о' }, { 'p', 'р' }, { 'c', 'с' }, { 'x', 'х' },
            { 'y', 'у' }, { 'i', 'і' }, { 'A', 'А' }, { 'B', 'В' }, { 'E', 'Е' }, { 'K', 'К' },
            { 'M', 'М' }, { 'H', 'Н' }, { 'O', 'О' }, { 'P', 'Р' }, { 'C', 'С' }, { 'T', 'Т' },
            { 'X', 'Х' }, { 'I', 'І' }
        };

        private static readonly Regex WordRegex = new Regex(@"[\p{L}\p{N}'’ʼ-]+", RegexOptions.Compiled);
        private static readonly Regex HyphenRegex = new Regex(@"(\p{L})[-­]\n(\p{Ll})", RegexOptions.Compiled);
        private static readonly Regex SpacesRegex = new Regex(@"[ \t ]{2,}", RegexOptions.Compiled);
        private static readonly Regex SpaceBeforePunctRegex = new Regex(@" +([,.;:!?)\]»])", RegexOptions.Compiled);
        private static readonly Regex SpaceAfterOpenRegex = new Regex(@"([(\[«]) +", RegexOptions.Compiled);
        private static readonly Regex BlankLinesRegex = new Regex(@"\n{3,}", RegexOptions.Compiled);
        private static readonly Regex NumberSignRegex = new Regex(@"(?<!\p{L})(?:Ме|Мо|Nо|N°|No)\s?(?=\d)", RegexOptions.Compiled);
        private static readonly Regex DigitTokenRegex = new Regex(@"(?<![\p{L}\d])[\dЗзОоOІIl|]{2,}(?![\p{L}\d])", RegexOptions.Compiled);
        private static readonly Regex DayBeforeMonthRegex = new Regex(
            @"(?<![\p{L}\d])([ЗзОоOІIl\d]{1,2})(?=\s+(?:січня|лютого|березня|квітня|травня|червня|липня|серпня|вересня|жовтня|листопада|грудня))",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex LabelLineRegex = new Regex(@"^\p{Lu}[\p{L}'’ ]{1,25}:\s", RegexOptions.Compiled);

        public string Process(string text, ProcessingOptions options)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            if (options == null) options = new ProcessingOptions();

            string result = text.Replace("\r\n", "\n").Replace('\r', '\n');

            if (options.RemoveHyphenation) result = RemoveHyphenation(result);
            if (options.JoinLines) result = JoinBrokenLines(result);
            if (options.FixMixedAlphabet)
            {
                result = FixMixedAlphabet(result);
                result = FixDigitConfusions(result);
            }
            if (options.NormalizeSpaces) result = NormalizeSpaces(result);

            return result.Trim();
        }

        public static string RemoveHyphenation(string text)
        {
            return HyphenRegex.Replace(text, "$1$2");
        }
        public static string JoinBrokenLines(string text)
        {
            string[] paragraphs = Regex.Split(text, @"\n\s*\n");
            var output = new List<string>();

            foreach (string paragraph in paragraphs)
            {
                string[] lines = paragraph.Split('\n');
                var builder = new StringBuilder();
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i].Trim();
                    if (line.Length == 0) continue;
                    if (builder.Length == 0)
                    {
                        builder.Append(line);
                        continue;
                    }

                    char last = builder[builder.Length - 1];
                    bool previousEndsSentence = ".!?:;".IndexOf(last) >= 0;
                    bool listItem = Regex.IsMatch(line, @"^([-–—•*]|\d+[.)]|[а-яa-z][)])\s");
                    bool labelLine = LabelLineRegex.IsMatch(line);   
                    builder.Append(previousEndsSentence || listItem || labelLine ? "\n" : " ");
                    builder.Append(line);
                }
                if (builder.Length > 0) output.Add(builder.ToString());
            }
            return string.Join("\n\n", output);
        }
        public static string FixMixedAlphabet(string text)
        {
            return WordRegex.Replace(text, match =>
            {
                string word = match.Value;
                int cyrillic = word.Count(IsCyrillic);
                int latin = word.Count(c => c < 128 && char.IsLetter(c));
                if (cyrillic == 0 || latin == 0 || cyrillic < latin) return word;

                var chars = word.ToCharArray();
                for (int i = 0; i < chars.Length; i++)
                {
                    char replacement;
                    if (LatinToCyrillic.TryGetValue(chars[i], out replacement)) chars[i] = replacement;
                }
                return new string(chars);
            });
        }
        public static string FixDigitConfusions(string text)
        {
            string result = NumberSignRegex.Replace(text, "№ ");
            result = DigitTokenRegex.Replace(result, m => m.Value.Any(char.IsDigit) ? ToDigits(m.Value) : m.Value);
            result = DayBeforeMonthRegex.Replace(result, m => ToDigits(m.Groups[1].Value));
            return result;
        }

        private static string ToDigits(string token)
        {
            var chars = token.ToCharArray();
            for (int i = 0; i < chars.Length; i++)
            {
                switch (chars[i])
                {
                    case 'З': case 'з': chars[i] = '3'; break;
                    case 'О': case 'о': case 'O': chars[i] = '0'; break;
                    case 'І': case 'I': case 'l': case '|': chars[i] = '1'; break;
                }
            }
            return new string(chars);
        }

        public static string NormalizeSpaces(string text)
        {
            string result = SpacesRegex.Replace(text, " ");
            result = SpaceBeforePunctRegex.Replace(result, "$1");
            result = SpaceAfterOpenRegex.Replace(result, "$1");
            result = string.Join("\n", result.Split('\n').Select(l => l.Trim()));
            return BlankLinesRegex.Replace(result, "\n\n");
        }

        public static int CountWords(string text)
        {
            return string.IsNullOrEmpty(text) ? 0 : WordRegex.Matches(text).Cast<Match>().Count(m => m.Value.Any(char.IsLetterOrDigit));
        }

        public static TextStatistics GetStatistics(string text)
        {
            var stats = new TextStatistics();
            if (string.IsNullOrEmpty(text)) return stats;

            string normalized = text.Replace("\r\n", "\n");
            stats.Characters = normalized.Length;
            stats.CharactersNoSpaces = normalized.Count(c => !char.IsWhiteSpace(c));
            stats.Words = CountWords(normalized);
            stats.Sentences = Regex.Matches(normalized, @"[^.!?…]+[.!?…]+").Count;
            stats.Lines = normalized.Split('\n').Count(l => l.Trim().Length > 0);
            stats.Paragraphs = Regex.Split(normalized.Trim(), @"\n\s*\n").Count(p => p.Trim().Length > 0);
            stats.CyrillicLetters = normalized.Count(IsCyrillic);
            stats.LatinLetters = normalized.Count(c => c < 128 && char.IsLetter(c));
            stats.Digits = normalized.Count(char.IsDigit);
            return stats;
        }

        private static bool IsCyrillic(char c)
        {
            return c >= 'Ѐ' && c <= 'ӿ';
        }
    }
}
