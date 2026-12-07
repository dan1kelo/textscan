using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using TextScan.Models;
using TextScan.Services;

namespace TextScan.UI
{
    /// <summary>Налаштування шляху до Tesseract, мови за замовчуванням і автозбереження.</summary>
    public class SettingsForm : Form
    {
        private readonly AppSettings _settings;
        private readonly IOcrEngine _ocr;
        private readonly KeyValuePair<string, string>[] _languages;
        private readonly TextBox _path;
        private readonly ComboBox _language;
        private readonly CheckBox _autoSave;
        private readonly Label _check;

        public SettingsForm(AppSettings settings, IOcrEngine ocr, KeyValuePair<string, string>[] languages)
        {
            _settings = settings;
            _ocr = ocr;
            _languages = languages;

            Text = "Налаштування";
            Font = new Font("Segoe UI", 9.5f);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(560, 230);

            var grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, Padding = new Padding(12) };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            _path = new TextBox { Dock = DockStyle.Fill, Text = settings.TesseractPath };
            var browse = new Button { Text = "Огляд…", AutoSize = true };
            browse.Click += (s, e) => Browse();

            _language = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
            foreach (KeyValuePair<string, string> pair in languages) _language.Items.Add(pair.Value);
            int index = Array.FindIndex(languages, l => l.Key == settings.DefaultLanguage);
            _language.SelectedIndex = index >= 0 ? index : 0;

            _autoSave = new CheckBox { Text = "Автоматично зберігати результати в історії", AutoSize = true, Checked = settings.AutoSaveToHistory };

            var test = new Button { Text = "Перевірити Tesseract", AutoSize = true };
            _check = new Label { AutoSize = true, Margin = new Padding(3, 8, 3, 0) };
            test.Click += (s, e) => TestEngine();

            grid.Controls.Add(Caption("Програма Tesseract:"), 0, 0);
            grid.Controls.Add(_path, 1, 0);
            grid.Controls.Add(browse, 2, 0);
            grid.Controls.Add(Caption("Мова за замовчуванням:"), 0, 1);
            grid.Controls.Add(_language, 1, 1);
            grid.Controls.Add(_autoSave, 1, 2);
            grid.Controls.Add(test, 1, 3);
            grid.Controls.Add(_check, 1, 4);

            var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 46, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(8) };
            var cancel = new Button { Text = "Скасувати", DialogResult = DialogResult.Cancel, AutoSize = true };
            var ok = new Button { Text = "Зберегти", AutoSize = true };
            ok.Click += (s, e) => Accept();
            buttons.Controls.AddRange(new Control[] { cancel, ok });

            Controls.Add(grid);
            Controls.Add(buttons);
            AcceptButton = ok;
            CancelButton = cancel;
        }

        private static Label Caption(string text)
        {
            return new Label { Text = text, AutoSize = true, Margin = new Padding(3, 7, 8, 0) };
        }

        private void Browse()
        {
            using (var dialog = new OpenFileDialog { Title = "Вкажіть файл tesseract.exe", Filter = "Програма (*.exe)|*.exe|Усі файли|*.*" })
            {
                if (dialog.ShowDialog(this) == DialogResult.OK) _path.Text = dialog.FileName;
            }
        }

        private void TestEngine()
        {
            string previous = _settings.TesseractPath;
            _settings.TesseractPath = _path.Text.Trim();
            string version;
            if (_ocr.IsAvailable(out version))
            {
                IList<string> langs = _ocr.GetInstalledLanguages();
                _check.ForeColor = Color.DarkGreen;
                _check.Text = "Знайдено: " + version + ". Мовні пакети: " + string.Join(", ", langs);
            }
            else
            {
                _check.ForeColor = Color.DarkRed;
                _check.Text = "Tesseract за цим шляхом не знайдено.";
            }
            _settings.TesseractPath = previous;
        }

        private void Accept()
        {
            if (string.IsNullOrWhiteSpace(_path.Text))
            {
                Dialogs.Warning(this, "Вкажіть шлях до програми Tesseract.");
                _path.Focus();
                return;
            }
            _settings.TesseractPath = _path.Text.Trim();
            _settings.DefaultLanguage = _languages[_language.SelectedIndex].Key;
            _settings.AutoSaveToHistory = _autoSave.Checked;
            DialogResult = DialogResult.OK;
        }
    }
}
