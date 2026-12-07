using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using TextScan.Models;

namespace TextScan.Services
{
    
    public class OcrException : Exception
    {
        public OcrException(string message) : base(message) { }
        public OcrException(string message, Exception inner) : base(message, inner) { }
    }
    public interface IOcrEngine
    {
        OcrResult Recognize(string imagePath, string language, int pageSegMode);
        bool IsAvailable(out string version);
        IList<string> GetInstalledLanguages();
    }

    /// <summary>
    /// Адаптер до консольної програми Tesseract OCR. Результат запитується у форматі TSV,
    /// що містить кожне слово з координатами та рівнем упевненості.
    /// </summary>
    public class TesseractOcrEngine : IOcrEngine
    {
        private const int TimeoutMs = 120000;
        private readonly Func<string> _executablePath;

        public TesseractOcrEngine(Func<string> executablePath)
        {
            _executablePath = executablePath;
        }

        public OcrResult Recognize(string imagePath, string language, int pageSegMode)
        {
            if (!File.Exists(imagePath)) throw new OcrException("Файл зображення не знайдено: " + imagePath);

            string arguments = string.Format(CultureInfo.InvariantCulture, "\"{0}\" stdout -l {1} --psm {2} tsv",
                imagePath, language, pageSegMode);

            var timer = Stopwatch.StartNew();
            string output = Run(arguments);
            timer.Stop();

            OcrResult result = ParseTsv(output);
            result.ElapsedMs = timer.ElapsedMilliseconds;
            return result;
        }

        public bool IsAvailable(out string version)
        {
            try
            {
                string output = Run("--version");
                version = output.Split('\n')[0].Trim();
                return version.Length > 0;
            }
            catch (OcrException)
            {
                version = null;
                return false;
            }
        }

        public IList<string> GetInstalledLanguages()
        {
            string output = Run("--list-langs");
            return output.Split('\n')
                .Skip(1)
                .Select(line => line.Trim())
                .Where(line => line.Length > 0 && line != "osd")
                .ToList();
        }

        /// <summary>
        /// Розбирає TSV-вивід Tesseract. Рядки рівня 5 – це слова; номери блоку, абзацу і рядка
        /// дозволяють відновити структуру тексту (розриви рядків і абзаців).
        /// </summary>
        public static OcrResult ParseTsv(string tsv)
        {
            var result = new OcrResult();
            string[] lines = tsv.Replace("\r", string.Empty).Split('\n');

            foreach (string line in lines.Skip(1))
            {
                string[] f = line.Split('\t');
                if (f.Length < 12 || f[0] != "5") continue;
                string text = f[11].Trim();
                if (text.Length == 0) continue;

                double confidence;
                double.TryParse(f[10], NumberStyles.Float, CultureInfo.InvariantCulture, out confidence);

                result.Words.Add(new OcrWord
                {
                    Block = ToInt(f[2]),
                    Paragraph = ToInt(f[3]),
                    Line = ToInt(f[4]),
                    Left = ToInt(f[6]),
                    Top = ToInt(f[7]),
                    Width = ToInt(f[8]),
                    Height = ToInt(f[9]),
                    Confidence = confidence,
                    Text = text
                });
            }

            var builder = new StringBuilder();
            OcrWord previous = null;
            foreach (OcrWord word in result.Words)
            {
                if (previous != null)
                {
                    bool newParagraph = word.Block != previous.Block || word.Paragraph != previous.Paragraph;
                    bool newLine = newParagraph || word.Line != previous.Line;
                    builder.Append(newParagraph ? "\n\n" : (newLine ? "\n" : " "));
                }
                builder.Append(word.Text);
                previous = word;
            }

            result.Text = builder.ToString();
            List<OcrWord> scored = result.Words.Where(w => w.Confidence >= 0).ToList();
            result.AverageConfidence = scored.Count == 0 ? 0 : Math.Round(scored.Average(w => w.Confidence), 1);
            return result;
        }

        private static int ToInt(string value)
        {
            int number;
            return int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out number) ? number : 0;
        }

        private string Run(string arguments)
        {
            string exe = _executablePath();
            if (string.IsNullOrWhiteSpace(exe))
                throw new OcrException("Не вказано шлях до програми Tesseract. Відкрийте «Сервіс → Налаштування».");

            var info = new ProcessStartInfo(exe, arguments)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };

            try
            {
                using (Process process = Process.Start(info))
                {
                    var errors = new StringBuilder();
                    process.ErrorDataReceived += (s, e) => { if (e.Data != null) errors.AppendLine(e.Data); };
                    process.BeginErrorReadLine();
                    string output = process.StandardOutput.ReadToEnd();

                    if (!process.WaitForExit(TimeoutMs))
                    {
                        process.Kill();
                        throw new OcrException("Розпізнавання триває занадто довго і було зупинене.");
                    }
                    process.WaitForExit();

                    if (process.ExitCode != 0)
                        throw new OcrException(TranslateError(errors.ToString()));
                    return output;
                }
            }
            catch (System.ComponentModel.Win32Exception ex)
            {
                throw new OcrException("Не вдалося запустити Tesseract. Перевірте шлях у налаштуваннях.", ex);
            }
        }

        private static string TranslateError(string stderr)
        {
            if (stderr.Contains("Failed loading language") || stderr.Contains("Error opening data file"))
                return "Для вибраної мови не встановлено мовний пакет Tesseract.";
            if (stderr.Contains("Cannot open input file") || stderr.Contains("Unsupported image"))
                return "Не вдалося відкрити зображення. Можливо, формат файлу не підтримується.";
            return "Під час розпізнавання сталася помилка. Спробуйте інше зображення або інші параметри.";
        }
    }
}
