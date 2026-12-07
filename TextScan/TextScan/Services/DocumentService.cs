using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using TextScan.Data;
using TextScan.Models;

namespace TextScan.Services
{
    public class DocumentService
    {
        public static readonly string[] SupportedExtensions = { ".png", ".jpg", ".jpeg", ".bmp", ".tif", ".tiff", ".gif" };

        private readonly IOcrEngine _ocr;
        private readonly ImagePreprocessor _preprocessor;
        private readonly TextPostProcessor _postProcessor;
        private readonly EntityExtractor _extractor;
        private readonly IDocumentRepository _repository;

        public DocumentService(IOcrEngine ocr, ImagePreprocessor preprocessor, TextPostProcessor postProcessor,
            EntityExtractor extractor, IDocumentRepository repository)
        {
            _ocr = ocr;
            _preprocessor = preprocessor;
            _postProcessor = postProcessor;
            _extractor = extractor;
            _repository = repository;
        }

        public static bool IsSupportedFile(string path)
        {
            string ext = Path.GetExtension(path ?? string.Empty).ToLowerInvariant();
            return Array.IndexOf(SupportedExtensions, ext) >= 0;
        }

        public Bitmap LoadImage(string path)
        {
            if (!File.Exists(path)) throw new OcrException("Файл не знайдено.");
            if (!IsSupportedFile(path))
                throw new OcrException("Формат файлу не підтримується. Оберіть зображення PNG, JPG, BMP, TIFF або GIF.");
            try
            {
                // Копія створюється, щоб не блокувати файл на диску, поки зображення відкрите в програмі.
                using (var stream = new MemoryStream(File.ReadAllBytes(path)))
                using (var image = Image.FromStream(stream))
                {
                    return new Bitmap(image);
                }
            }
            catch (ArgumentException ex)
            {
                throw new OcrException("Файл пошкоджено або він не є зображенням.", ex);
            }
        }

        public Bitmap Preprocess(Bitmap image, ProcessingOptions options)
        {
            return _preprocessor.Process(image, options);
        }

        /// <summary>Повний цикл розпізнавання одного зображення.</summary>
        public DocumentRecord Recognize(Bitmap image, string sourcePath, ProcessingOptions options,
            IProgress<string> progress)
        {
            if (image == null) throw new OcrException("Спочатку відкрийте зображення документа.");
            Report(progress, "Попередня обробка зображення…");

            string tempFile = Path.Combine(Path.GetTempPath(), "textscan_" + Guid.NewGuid().ToString("N") + ".png");
            try
            {
                using (Bitmap prepared = _preprocessor.Process(image, options))
                {
                    prepared.Save(tempFile, ImageFormat.Png);
                }

                Report(progress, "Розпізнавання тексту…");
                OcrResult ocr = _ocr.Recognize(tempFile, options.Language, options.PageSegMode);

                Report(progress, "Обробка тексту і пошук даних…");
                string processed = _postProcessor.Process(ocr.Text, options);

                return new DocumentRecord
                {
                    FileName = string.IsNullOrEmpty(sourcePath) ? "Без назви" : Path.GetFileName(sourcePath),
                    SourcePath = sourcePath,
                    Language = options.Language,
                    CreatedAt = DateTime.Now,
                    RawText = ocr.Text,
                    ProcessedText = processed,
                    AverageConfidence = ocr.AverageConfidence,
                    WordCount = TextPostProcessor.CountWords(processed),
                    ProcessingMs = ocr.ElapsedMs,
                    Entities = _extractor.Extract(processed)
                };
            }
            finally
            {
                TryDelete(tempFile);
            }
        }

        public List<ExtractedEntity> Reanalyze(DocumentRecord document, string editedText)
        {
            document.ProcessedText = editedText;
            document.WordCount = TextPostProcessor.CountWords(editedText);
            document.Entities = _extractor.Extract(editedText);
            return document.Entities;
        }

        public string Clean(string text, ProcessingOptions options)
        {
            return _postProcessor.Process(text, options);
        }

        public void Save(DocumentRecord document)
        {
            if (document == null) return;
            if (document.IsSaved) _repository.UpdateText(document.Id, document.ProcessedText, document.Entities);
            else _repository.Add(document);
        }

        public List<DocumentRecord> History(string search)
        {
            return _repository.Find(search);
        }

        public DocumentRecord Open(long id)
        {
            return _repository.GetById(id);
        }

        public void Delete(long id)
        {
            _repository.Delete(id);
        }

        private static void Report(IProgress<string> progress, string message)
        {
            if (progress != null) progress.Report(message);
        }

        private static void TryDelete(string path)
        {
            try { if (File.Exists(path)) File.Delete(path); }
            catch (IOException) { }
        }
    }
}
