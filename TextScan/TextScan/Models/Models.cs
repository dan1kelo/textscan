using System;
using System.Collections.Generic;

namespace TextScan.Models
{
    public enum EntityType
    {
        Date = 1,
        Email = 2,
        Phone = 3,
        Amount = 4,
        Url = 5,
        Iban = 6,
        Edrpou = 7
    }

    public class OcrWord
    {
        public string Text { get; set; }
        public double Confidence { get; set; }
        public int Left { get; set; }
        public int Top { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        public int Block { get; set; }
        public int Paragraph { get; set; }
        public int Line { get; set; }
    }
    public class OcrResult
    {
        public string Text { get; set; }
        public List<OcrWord> Words { get; set; } = new List<OcrWord>();
        public double AverageConfidence { get; set; }
        public long ElapsedMs { get; set; }
    }

    public class ExtractedEntity
    {
        public long Id { get; set; }
        public long DocumentId { get; set; }
        public EntityType Type { get; set; }
        public string Value { get; set; }
        public int Position { get; set; }
        public bool IsValid { get; set; }
    }

    public class DocumentRecord
    {
        public long Id { get; set; }
        public string FileName { get; set; }
        public string SourcePath { get; set; }
        public string Language { get; set; }
        public DateTime CreatedAt { get; set; }
        public string RawText { get; set; }
        public string ProcessedText { get; set; }
        public double AverageConfidence { get; set; }
        public int WordCount { get; set; }
        public long ProcessingMs { get; set; }
        public List<ExtractedEntity> Entities { get; set; } = new List<ExtractedEntity>();

        public bool IsSaved { get { return Id > 0; } }
    }

    public class ProcessingOptions
    {
        public string Language { get; set; } = "ukr+eng";
        public int PageSegMode { get; set; } = 3;

        public bool Grayscale { get; set; } = true;
        public bool Binarize { get; set; } = true;
        public int Threshold { get; set; } = -1;
        public bool Denoise { get; set; } = false;
        public bool UpscaleSmall { get; set; } = true;

        public bool RemoveHyphenation { get; set; } = true;
        public bool JoinLines { get; set; } = true;
        public bool NormalizeSpaces { get; set; } = true;
        public bool FixMixedAlphabet { get; set; } = true;
    }
    public class TextStatistics
    {
        public int Characters { get; set; }
        public int CharactersNoSpaces { get; set; }
        public int Words { get; set; }
        public int Sentences { get; set; }
        public int Paragraphs { get; set; }
        public int Lines { get; set; }
        public int CyrillicLetters { get; set; }
        public int LatinLetters { get; set; }
        public int Digits { get; set; }
    }

    public class AppSettings
    {
        public string TesseractPath { get; set; }
        public string DefaultLanguage { get; set; }
        public bool AutoSaveToHistory { get; set; }
    }
}
