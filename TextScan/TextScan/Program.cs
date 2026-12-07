using System;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using TextScan.Data;
using TextScan.Models;
using TextScan.Services;
using TextScan.UI;

namespace TextScan
{
    internal static class Program
    {
        public static string DataFolder
        {
            get
            {
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TextScan");
            }
        }

        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += (s, e) => HandleError(e.Exception);
            AppDomain.CurrentDomain.UnhandledException += (s, e) => HandleError(e.ExceptionObject as Exception);

            try
            {
                Directory.CreateDirectory(DataFolder);
                var factory = new SqliteConnectionFactory(Path.Combine(DataFolder, "textscan.db"));
                new DatabaseInitializer(factory).EnsureCreated();

                var settingsRepository = new SettingsRepository(factory);
                AppSettings settings = settingsRepository.Load(DefaultSettings());

                var ocr = new TesseractOcrEngine(() => settings.TesseractPath);
                var service = new DocumentService(ocr, new ImagePreprocessor(), new TextPostProcessor(),
                    new EntityExtractor(), new DocumentRepository(factory));

                Application.Run(new MainForm(service, ocr, settings, settingsRepository, new ExportService()));
            }
            catch (Exception ex)
            {
                HandleError(ex);
            }
        }

        private static AppSettings DefaultSettings()
        {
            string[] candidates =
            {
                @"C:\Program Files\Tesseract-OCR\tesseract.exe",
                @"C:\Program Files (x86)\Tesseract-OCR\tesseract.exe",
                "/usr/bin/tesseract"
            };
            string found = Array.Find(candidates, File.Exists);
            return new AppSettings
            {
                TesseractPath = found ?? "tesseract",
                DefaultLanguage = "ukr+eng",
                AutoSaveToHistory = true
            };
        }

        private static void HandleError(Exception ex)
        {
            if (ex == null) return;
            try
            {
                Directory.CreateDirectory(DataFolder);
                File.AppendAllText(Path.Combine(DataFolder, "errors.log"),
                    DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + Environment.NewLine + ex + Environment.NewLine);
            }
            catch (IOException) { }

            string message = ex is OcrException
                ? ex.Message
                : "Виникла непередбачена помилка. Дані, які вже збережено в історії, не втрачено.\n" +
                  "Відомості про помилку записано у файл errors.log у папці програми.";
            MessageBox.Show(message, "ТекстСкан", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
