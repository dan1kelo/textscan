using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using System.Text.RegularExpressions;
using TextScan.Models;

namespace TextScan.Services
{
    public class EntityExtractor
    {
        private const RegexOptions Opts = RegexOptions.Compiled | RegexOptions.IgnoreCase;

        private static readonly string[] MonthStems =
        {
            "січ", "лют", "берез", "квіт", "трав", "черв", "лип", "серп", "верес", "жовт", "листопад", "груд"
        };

        private static readonly Regex NumericDate = new Regex(@"\b(\d{1,2})[./-](\d{1,2})[./-](\d{4}|\d{2})\b", Opts);
        private static readonly Regex TextDate = new Regex(
            @"\b(\d{1,2})\s+(січня|лютого|березня|квітня|травня|червня|липня|серпня|вересня|жовтня|листопада|грудня)\s+(\d{4})", Opts);
        private static readonly Regex Email = new Regex(@"\b[\w.%+-]+@[\w.-]+\.[a-z]{2,}\b", Opts);
        private static readonly Regex Url = new Regex(@"\b(?:https?://|www\.)[^\s<>""]+", Opts);
        private static readonly Regex Phone = new Regex(@"(?<!\d)(?:\+?38)?[\s(-]*0\d{2}[\s)-]*\d{3}[\s-]*\d{2}[\s-]*\d{2}(?!\d)", Opts);
        private static readonly Regex Amount = new Regex(
            @"\b\d{1,3}(?:[  ]?\d{3})*(?:[.,]\d{1,2})?\s?(?:грн\.?|гривень|гривні|UAH|₴|USD|\$|EUR|€|дол\.?)", Opts);
        private static readonly Regex Iban = new Regex(@"\bUA\s?\d{2}(?:\s?\d){25}\b", Opts);
        private static readonly Regex Edrpou = new Regex(@"(?:ЄДРПОУ|ЕДРПОУ|код)\D{0,15}(\d{8})\b", Opts);

        public List<ExtractedEntity> Extract(string text)
        {
            var result = new List<ExtractedEntity>();
            if (string.IsNullOrWhiteSpace(text)) return result;

            foreach (Match m in NumericDate.Matches(text))
                Add(result, EntityType.Date, m.Value, m.Index, IsValidNumericDate(m));
            foreach (Match m in TextDate.Matches(text))
                Add(result, EntityType.Date, m.Value, m.Index, IsValidTextDate(m));
            foreach (Match m in Email.Matches(text))
                Add(result, EntityType.Email, m.Value, m.Index, true);
            foreach (Match m in Url.Matches(text))
                Add(result, EntityType.Url, m.Value.TrimEnd('.', ',', ')'), m.Index, true);
            foreach (Match m in Iban.Matches(text))
                Add(result, EntityType.Iban, Regex.Replace(m.Value, @"\s", string.Empty).ToUpperInvariant(), m.Index,
                    IsValidIban(m.Value));
            foreach (Match m in Edrpou.Matches(text))
                Add(result, EntityType.Edrpou, m.Groups[1].Value, m.Groups[1].Index, IsValidEdrpou(m.Groups[1].Value));
            foreach (Match m in Amount.Matches(text))
                Add(result, EntityType.Amount, m.Value.Trim(), m.Index, true);
            foreach (Match m in Phone.Matches(text))
            {
                bool insideIban = result.Any(e => e.Type == EntityType.Iban && m.Index >= e.Position &&
                                                  m.Index < e.Position + e.Value.Length + 7);
                if (!insideIban) Add(result, EntityType.Phone, m.Value.Trim(), m.Index, true);
            }

            return result.OrderBy(e => e.Position).ToList();
        }

        public static bool IsValidIban(string iban)
        {
            string compact = Regex.Replace(iban ?? string.Empty, @"\s", string.Empty).ToUpperInvariant();
            if (compact.Length < 15 || compact.Length > 34) return false;

            string rearranged = compact.Substring(4) + compact.Substring(0, 4);
            var digits = new System.Text.StringBuilder();
            foreach (char c in rearranged)
            {
                if (char.IsDigit(c)) digits.Append(c);
                else if (c >= 'A' && c <= 'Z') digits.Append((c - 'A' + 10).ToString(CultureInfo.InvariantCulture));
                else return false;
            }
            return BigInteger.Parse(digits.ToString(), CultureInfo.InvariantCulture) % 97 == 1;
        }

        public static bool IsValidEdrpou(string code)
        {
            if (code == null || code.Length != 8 || !code.All(char.IsDigit)) return false;

            long value = long.Parse(code, CultureInfo.InvariantCulture);
            int[] weights = value < 30000000 || value > 60000000
                ? new[] { 1, 2, 3, 4, 5, 6, 7 }
                : new[] { 7, 1, 2, 3, 4, 5, 6 };

            int control = WeightedRemainder(code, weights, 0);
            if (control == 10) control = WeightedRemainder(code, weights, 2);
            if (control == 10) control = 0;

            return control == code[7] - '0';
        }

        private static int WeightedRemainder(string code, int[] weights, int add)
        {
            int sum = 0;
            for (int i = 0; i < 7; i++) sum += (code[i] - '0') * (weights[i] + add);
            return sum % 11;
        }

        private static bool IsValidNumericDate(Match m)
        {
            int day = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
            int month = int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
            int year = int.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture);
            if (year < 100) year += 2000;
            return IsRealDate(year, month, day);
        }

        private static bool IsValidTextDate(Match m)
        {
            int day = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
            int year = int.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture);
            string monthWord = m.Groups[2].Value.ToLowerInvariant();
            int month = Array.FindIndex(MonthStems, s => monthWord.StartsWith(s, StringComparison.Ordinal)) + 1;
            return month > 0 && IsRealDate(year, month, day);
        }

        private static bool IsRealDate(int year, int month, int day)
        {
            return year >= 1900 && year <= 2100 && month >= 1 && month <= 12 &&
                   day >= 1 && day <= DateTime.DaysInMonth(year, month);
        }

        private static void Add(List<ExtractedEntity> list, EntityType type, string value, int position, bool valid)
        {
            if (list.Any(e => e.Position == position && e.Type == type)) return;
            list.Add(new ExtractedEntity { Type = type, Value = value, Position = position, IsValid = valid });
        }

        public static string GetTypeName(EntityType type)
        {
            switch (type)
            {
                case EntityType.Date: return "Дата";
                case EntityType.Email: return "Електронна пошта";
                case EntityType.Phone: return "Телефон";
                case EntityType.Amount: return "Грошова сума";
                case EntityType.Url: return "Вебадреса";
                case EntityType.Iban: return "Рахунок IBAN";
                case EntityType.Edrpou: return "Код ЄДРПОУ";
                default: return "Інше";
            }
        }
    }
}
