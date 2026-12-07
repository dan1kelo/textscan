using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using TextScan.Data;
using TextScan.Models;
using TextScan.Services;

namespace TextScan.UI
{
    /// <summary>Головне вікно: перегляд зображення, параметри обробки, результат і знайдені дані.</summary>
    public class MainForm : Form
    {
        private static readonly KeyValuePair<string, string>[] Languages =
        {
            new KeyValuePair<string, string>("ukr+eng", "Українська + англійська"),
            new KeyValuePair<string, string>("ukr", "Українська"),
            new KeyValuePair<string, string>("eng", "Англійська"),
            new KeyValuePair<string, string>("rus", "Російська")
        };

        private readonly DocumentService _service;
        private readonly IOcrEngine _ocr;
        private readonly AppSettings _settings;
        private readonly SettingsRepository _settingsRepository;
        private readonly ExportService _export;

        private Bitmap _image;
        private Bitmap _preview;
        private string _imagePath;
        private DocumentRecord _document;
        private bool _dirty;
        private bool _busy;
        private bool _loadingText;

        // Елементи інтерфейсу
        private PictureBox _picture;
        private ComboBox _language;
        private CheckBox _grayscale, _binarize, _autoThreshold, _denoise, _upscale, _showProcessed;
        private CheckBox _hyphenation, _joinLines, _spaces, _mixedAlphabet;
        private NumericUpDown _threshold;
        private Button _recognizeButton;
        private TabControl _tabs;
        private RichTextBox _text, _rawText;
        private ListView _entities, _statistics;
        private ToolStripStatusLabel _status, _confidence;
        private ToolStripProgressBar _progress;
        private ToolStripItem _saveItem, _exportTxtItem, _exportRtfItem, _exportCsvItem;

        public MainForm(DocumentService service, IOcrEngine ocr, AppSettings settings,
            SettingsRepository settingsRepository, ExportService export)
        {
            _service = service;
            _ocr = ocr;
            _settings = settings;
            _settingsRepository = settingsRepository;
            _export = export;

            BuildInterface();
            SelectLanguage(settings.DefaultLanguage);
            UpdateState();
        }

        #region Побудова інтерфейсу

        private void BuildInterface()
        {
            Text = "ТекстСкан – розпізнавання та обробка тексту з документів";
            Font = new Font("Segoe UI", 9.5f);
            MinimumSize = new Size(1000, 640);
            Size = new Size(1280, 780);
            StartPosition = FormStartPosition.CenterScreen;
            KeyPreview = true;
            AllowDrop = true;

            var menu = new MenuStrip();
            var file = new ToolStripMenuItem("&Файл");
            file.DropDownItems.Add(Item("Відкрити зображення…", Keys.Control | Keys.O, (s, e) => OpenImage()));
            _saveItem = Item("Зберегти в історію", Keys.Control | Keys.S, (s, e) => SaveToHistory());
            file.DropDownItems.Add(_saveItem);
            file.DropDownItems.Add(new ToolStripSeparator());
            _exportTxtItem = Item("Експорт тексту (TXT)…", Keys.None, (s, e) => ExportText(false));
            _exportRtfItem = Item("Експорт тексту для Word (RTF)…", Keys.None, (s, e) => ExportText(true));
            _exportCsvItem = Item("Експорт знайдених даних (CSV)…", Keys.None, (s, e) => ExportEntities());
            file.DropDownItems.AddRange(new[] { _exportTxtItem, _exportRtfItem, _exportCsvItem });
            file.DropDownItems.Add(new ToolStripSeparator());
            file.DropDownItems.Add(Item("Вихід", Keys.Alt | Keys.F4, (s, e) => Close()));

            var edit = new ToolStripMenuItem("&Правка");
            edit.DropDownItems.Add(Item("Знайти і замінити…", Keys.Control | Keys.H, (s, e) => ShowFindReplace()));
            edit.DropDownItems.Add(Item("Копіювати весь текст", Keys.Control | Keys.Shift | Keys.C, (s, e) => CopyAll()));

            var processing = new ToolStripMenuItem("&Обробка");
            processing.DropDownItems.Add(Item("Розпізнати текст", Keys.F5, (s, e) => RecognizeAsync()));
            processing.DropDownItems.Add(Item("Очистити та проаналізувати текст", Keys.F6, (s, e) => CleanAndAnalyze()));
            processing.DropDownItems.Add(new ToolStripSeparator());
            processing.DropDownItems.Add(Item("Повернути ліворуч", Keys.Control | Keys.L, (s, e) => RotateImage(false)));
            processing.DropDownItems.Add(Item("Повернути праворуч", Keys.Control | Keys.R, (s, e) => RotateImage(true)));

            var tools = new ToolStripMenuItem("&Сервіс");
            tools.DropDownItems.Add(Item("Історія документів…", Keys.Control | Keys.J, (s, e) => ShowHistory()));
            tools.DropDownItems.Add(Item("Налаштування…", Keys.None, (s, e) => ShowSettings()));

            var help = new ToolStripMenuItem("&Довідка");
            help.DropDownItems.Add(Item("Довідка", Keys.F1, (s, e) => ShowHelp()));
            help.DropDownItems.Add(Item("Про програму", Keys.None, (s, e) => Dialogs.Info(this,
                "ТекстСкан 1.0\nПрограмна система розпізнавання та обробки тексту з документів.\n" +
                "Курсовий проєкт з дисципліни «Архітектура та проектування програмного забезпечення».")));

            menu.Items.AddRange(new ToolStripItem[] { file, edit, processing, tools, help });

            var toolbar = new ToolStrip { GripStyle = ToolStripGripStyle.Hidden, Padding = new Padding(6, 2, 6, 2) };
            toolbar.Items.Add(Tool("Відкрити", (s, e) => OpenImage()));
            toolbar.Items.Add(Tool("Розпізнати (F5)", (s, e) => RecognizeAsync()));
            toolbar.Items.Add(Tool("Очистити текст (F6)", (s, e) => CleanAndAnalyze()));
            toolbar.Items.Add(Tool("Зберегти", (s, e) => SaveToHistory()));
            toolbar.Items.Add(new ToolStripSeparator());
            toolbar.Items.Add(Tool("Історія", (s, e) => ShowHistory()));
            toolbar.Items.Add(Tool("Довідка (F1)", (s, e) => ShowHelp()));

            var statusBar = new StatusStrip();
            _status = new ToolStripStatusLabel("Відкрийте зображення документа (Ctrl+O) або перетягніть його у вікно.")
            {
                Spring = true,
                TextAlign = ContentAlignment.MiddleLeft
            };
            _progress = new ToolStripProgressBar { Style = ProgressBarStyle.Marquee, Visible = false, Width = 140 };
            _confidence = new ToolStripStatusLabel(string.Empty);
            statusBar.Items.AddRange(new ToolStripItem[] { _status, _progress, _confidence });

            var split = new SplitContainer { Dock = DockStyle.Fill, FixedPanel = FixedPanel.Panel1 };
            split.Panel1.Controls.Add(BuildImagePanel());
            split.Panel2.Controls.Add(BuildResultPanel());
            // Ширину лівої панелі можна задати лише після того, як контейнер отримав свій розмір.
            Load += (s, e) =>
            {
                split.Panel1MinSize = 420;
                split.Panel2MinSize = 360;
                split.SplitterDistance = 500;
            };

            Controls.Add(split);
            Controls.Add(toolbar);
            Controls.Add(menu);
            Controls.Add(statusBar);
            MainMenuStrip = menu;

            DragEnter += OnDragEnter;
            DragDrop += OnDragDrop;
            KeyDown += OnKeyDown;
            FormClosing += OnFormClosing;
        }

        private Control BuildImagePanel()
        {
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Padding = new Padding(6) };
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            var imageGroup = new GroupBox { Text = "Зображення документа", Dock = DockStyle.Fill };
            _picture = new PictureBox
            {
                Dock = DockStyle.Fill,
                SizeMode = PictureBoxSizeMode.Zoom,
                BackColor = Color.FromArgb(245, 246, 248),
                BorderStyle = BorderStyle.FixedSingle
            };
            imageGroup.Controls.Add(_picture);

            var options = new GroupBox { Text = "Параметри обробки", Dock = DockStyle.Fill, AutoSize = true };
            var grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, AutoSize = true };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));

            _language = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
            foreach (KeyValuePair<string, string> pair in Languages) _language.Items.Add(pair.Value);

            _grayscale = Check("Відтінки сірого", true);
            _binarize = Check("Бінаризація", true);
            _autoThreshold = Check("Автоматичний поріг", true);
            _threshold = new NumericUpDown { Minimum = 0, Maximum = 255, Value = 128, Width = 70, Enabled = false };
            _denoise = Check("Зменшення шуму", false);
            _upscale = Check("Збільшувати дрібні", true);
            _showProcessed = Check("Показати оброблене", false);
            _hyphenation = Check("Склеювати переноси", true);
            _joinLines = Check("Об'єднувати рядки", true);
            _spaces = Check("Прибирати зайві пробіли", true);
            _mixedAlphabet = Check("Виправляти змішані літери", true);

            _autoThreshold.CheckedChanged += (s, e) => { _threshold.Enabled = !_autoThreshold.Checked; RefreshPreview(); };
            _threshold.ValueChanged += (s, e) => RefreshPreview();
            foreach (CheckBox box in new[] { _grayscale, _binarize, _denoise, _upscale, _showProcessed })
                box.CheckedChanged += (s, e) => RefreshPreview();

            var thresholdRow = new FlowLayoutPanel { AutoSize = true, Margin = Padding.Empty };
            thresholdRow.Controls.Add(new Label { Text = "Поріг:", AutoSize = true, Margin = new Padding(3, 6, 3, 0) });
            thresholdRow.Controls.Add(_threshold);

            var rotateRow = new FlowLayoutPanel { AutoSize = true, Margin = Padding.Empty };
            rotateRow.Controls.Add(SmallButton("↺ Ліворуч", (s, e) => RotateImage(false)));
            rotateRow.Controls.Add(SmallButton("↻ Праворуч", (s, e) => RotateImage(true)));

            _recognizeButton = new Button
            {
                Text = "Розпізнати текст",
                Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top,
                Height = 36,
                Margin = new Padding(3, 10, 3, 3)
            };
            _recognizeButton.Click += (s, e) => RecognizeAsync();

            grid.Controls.Add(new Label { Text = "Мова документа:", AutoSize = true, Margin = new Padding(3, 7, 3, 0) }, 0, 0);
            grid.Controls.Add(_language, 1, 0);
            grid.Controls.Add(Header("Зображення"), 0, 1);
            grid.Controls.Add(Header("Текст"), 1, 1);
            grid.Controls.Add(_grayscale, 0, 2); grid.Controls.Add(_hyphenation, 1, 2);
            grid.Controls.Add(_binarize, 0, 3); grid.Controls.Add(_joinLines, 1, 3);
            grid.Controls.Add(_autoThreshold, 0, 4); grid.Controls.Add(_spaces, 1, 4);
            grid.Controls.Add(thresholdRow, 0, 5); grid.Controls.Add(_mixedAlphabet, 1, 5);
            grid.Controls.Add(_denoise, 0, 6); grid.Controls.Add(rotateRow, 1, 6);
            grid.Controls.Add(_upscale, 0, 7); grid.Controls.Add(_showProcessed, 1, 7);
            grid.Controls.Add(_recognizeButton, 0, 8);
            grid.SetColumnSpan(_recognizeButton, 2);
            options.Controls.Add(grid);

            layout.Controls.Add(imageGroup, 0, 0);
            layout.Controls.Add(options, 0, 1);
            return layout;
        }

        private Control BuildResultPanel()
        {
            _tabs = new TabControl { Dock = DockStyle.Fill, Padding = new Point(12, 5) };

            _text = new RichTextBox
            {
                Dock = DockStyle.Fill,
                Font = new Font("Times New Roman", 13f),
                BorderStyle = BorderStyle.None,
                AcceptsTab = false,
                DetectUrls = false
            };
            _text.TextChanged += (s, e) => { if (!_loadingText && _document != null) { _dirty = true; UpdateState(); } };

            _rawText = new RichTextBox
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                Font = new Font("Consolas", 10.5f),
                BorderStyle = BorderStyle.None,
                BackColor = Color.FromArgb(250, 250, 250)
            };

            _entities = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, GridLines = true };
            _entities.Columns.Add("Тип даних", 170);
            _entities.Columns.Add("Значення", 330);
            _entities.Columns.Add("Перевірка", 120);
            _entities.DoubleClick += (s, e) => HighlightSelectedEntity();
            _entities.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) HighlightSelectedEntity(); };

            _statistics = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, GridLines = true };
            _statistics.Columns.Add("Показник", 300);
            _statistics.Columns.Add("Значення", 160);

            _tabs.TabPages.Add(Page("Оброблений текст", _text));
            _tabs.TabPages.Add(Page("Результат OCR без обробки", _rawText));
            _tabs.TabPages.Add(Page("Знайдені дані", _entities));
            _tabs.TabPages.Add(Page("Статистика", _statistics));
            return _tabs;
        }

        private static ToolStripMenuItem Item(string text, Keys keys, EventHandler handler)
        {
            var item = new ToolStripMenuItem(text, null, handler);
            if (keys != Keys.None) item.ShortcutKeys = keys;
            return item;
        }

        private static ToolStripButton Tool(string text, EventHandler handler)
        {
            return new ToolStripButton(text, null, handler) { DisplayStyle = ToolStripItemDisplayStyle.Text };
        }

        private static CheckBox Check(string text, bool value)
        {
            return new CheckBox { Text = text, Checked = value, AutoSize = true };
        }

        private static Label Header(string text)
        {
            return new Label { Text = text, AutoSize = true, Font = new Font("Segoe UI", 9.5f, FontStyle.Bold), Margin = new Padding(3, 8, 3, 2) };
        }

        private static Button SmallButton(string text, EventHandler handler)
        {
            var button = new Button { Text = text, AutoSize = true };
            button.Click += handler;
            return button;
        }

        private static TabPage Page(string title, Control content)
        {
            var page = new TabPage(title) { Padding = new Padding(6) };
            page.Controls.Add(content);
            return page;
        }

        #endregion

        #region Робота із зображенням

        private void OpenImage()
        {
            if (_busy || !ConfirmDiscard()) return;
            using (var dialog = new OpenFileDialog())
            {
                dialog.Title = "Оберіть зображення документа";
                dialog.Filter = "Зображення (*.png;*.jpg;*.jpeg;*.bmp;*.tif;*.tiff;*.gif)|*.png;*.jpg;*.jpeg;*.bmp;*.tif;*.tiff;*.gif";
                if (dialog.ShowDialog(this) == DialogResult.OK) LoadImageFile(dialog.FileName);
            }
        }

        private void LoadImageFile(string path)
        {
            try
            {
                Bitmap image = _service.LoadImage(path);
                ReplaceImage(image);
                _imagePath = path;
                ClearResult();
                SetStatus(string.Format(CultureInfo.CurrentCulture, "Відкрито «{0}» ({1}×{2} пікселів). Натисніть F5 для розпізнавання.",
                    Path.GetFileName(path), image.Width, image.Height));
            }
            catch (OcrException ex)
            {
                Dialogs.Warning(this, ex.Message);
            }
        }

        private void ReplaceImage(Bitmap image)
        {
            _picture.Image = null;
            if (_image != null && !ReferenceEquals(_image, image)) _image.Dispose();
            _image = image;
            RefreshPreview();
            UpdateState();
        }

        private void RotateImage(bool clockwise)
        {
            if (_image == null || _busy) return;
            ReplaceImage(ImagePreprocessor.Rotate(_image, clockwise));
        }

        /// <summary>Показує або вихідне зображення, або результат попередньої обробки з поточними параметрами.</summary>
        private void RefreshPreview()
        {
            if (_preview != null)
            {
                _picture.Image = null;
                _preview.Dispose();
                _preview = null;
            }
            if (_image == null)
            {
                _picture.Image = null;
                return;
            }
            if (_showProcessed.Checked)
            {
                Cursor = Cursors.WaitCursor;
                try { _preview = _service.Preprocess(_image, ReadOptions()); }
                finally { Cursor = Cursors.Default; }
                _picture.Image = _preview;
            }
            else
            {
                _picture.Image = _image;
            }
        }

        private void OnDragEnter(object sender, DragEventArgs e)
        {
            var files = e.Data.GetData(DataFormats.FileDrop) as string[];
            e.Effect = files != null && files.Length == 1 && DocumentService.IsSupportedFile(files[0]) && !_busy
                ? DragDropEffects.Copy
                : DragDropEffects.None;
        }

        private void OnDragDrop(object sender, DragEventArgs e)
        {
            var files = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (files != null && files.Length == 1 && ConfirmDiscard()) LoadImageFile(files[0]);
        }

        #endregion

        #region Розпізнавання та обробка

        private ProcessingOptions ReadOptions()
        {
            return new ProcessingOptions
            {
                Language = Languages[Math.Max(0, _language.SelectedIndex)].Key,
                Grayscale = _grayscale.Checked,
                Binarize = _binarize.Checked,
                Threshold = _autoThreshold.Checked ? -1 : (int)_threshold.Value,
                Denoise = _denoise.Checked,
                UpscaleSmall = _upscale.Checked,
                RemoveHyphenation = _hyphenation.Checked,
                JoinLines = _joinLines.Checked,
                NormalizeSpaces = _spaces.Checked,
                FixMixedAlphabet = _mixedAlphabet.Checked
            };
        }

        private async void RecognizeAsync()
        {
            if (_busy) return;
            if (_image == null)
            {
                Dialogs.Info(this, "Спочатку відкрийте зображення документа (Файл → Відкрити зображення).");
                return;
            }
            if (!ConfirmDiscard()) return;

            ProcessingOptions options = ReadOptions();
            var copy = new Bitmap(_image);           // окрема копія для фонового потоку
            var progress = new Progress<string>(SetStatus);
            SetBusy(true);

            try
            {
                DocumentRecord document = await Task.Run(() => _service.Recognize(copy, _imagePath, options, progress));
                ShowDocument(document);

                if (string.IsNullOrWhiteSpace(document.ProcessedText))
                {
                    SetStatus("Текст на зображенні не знайдено.");
                    Dialogs.Info(this, "Текст на зображенні не знайдено. Спробуйте змінити мову, поріг бінаризації " +
                                       "або повернути зображення.");
                    return;
                }

                // Стан «зайнято» знімається до автозбереження, інакше SaveToHistory не виконається.
                SetBusy(false);
                if (_settings.AutoSaveToHistory) SaveToHistory();
                SetStatus(string.Format(CultureInfo.CurrentCulture,
                    "Розпізнано {0} слів за {1:0.0} с. Знайдено даних: {2}.",
                    document.WordCount, document.ProcessingMs / 1000.0, document.Entities.Count));
            }
            catch (OcrException ex)
            {
                SetStatus("Розпізнавання не виконано.");
                Dialogs.Error(this, ex.Message);
            }
            finally
            {
                copy.Dispose();
                SetBusy(false);
            }
        }

        /// <summary>Застосовує правила очищення до тексту у вікні та заново шукає дані (після ручних правок).</summary>
        private void CleanAndAnalyze()
        {
            if (_document == null || _busy) return;
            string cleaned = _service.Clean(_text.Text, ReadOptions());
            _service.Reanalyze(_document, cleaned);
            SetText(cleaned);
            _dirty = true;
            FillEntities();
            FillStatistics();
            UpdateState();
            SetStatus("Текст очищено. Знайдено даних: " + _document.Entities.Count + ".");
        }

        private void ShowDocument(DocumentRecord document)
        {
            _document = document;
            _rawText.Text = document.RawText ?? string.Empty;
            SetText(document.ProcessedText ?? string.Empty);
            _dirty = !document.IsSaved;
            _confidence.Text = string.Format(CultureInfo.CurrentCulture, "Точність OCR: {0:0.0}%", document.AverageConfidence);
            FillEntities();
            FillStatistics();
            _tabs.SelectedIndex = 0;
            UpdateState();
        }

        private void SetText(string text)
        {
            _loadingText = true;
            _text.Text = text;
            _loadingText = false;
        }

        private void FillEntities()
        {
            _entities.BeginUpdate();
            _entities.Items.Clear();
            if (_document != null)
            {
                foreach (ExtractedEntity entity in _document.Entities)
                {
                    var item = new ListViewItem(EntityExtractor.GetTypeName(entity.Type)) { Tag = entity };
                    item.SubItems.Add(entity.Value);
                    item.SubItems.Add(entity.IsValid ? "коректне" : "сумнівне");
                    if (!entity.IsValid) item.ForeColor = Color.FromArgb(180, 60, 20);
                    _entities.Items.Add(item);
                }
            }
            _entities.EndUpdate();
            _tabs.TabPages[2].Text = "Знайдені дані (" + _entities.Items.Count + ")";
        }

        private void FillStatistics()
        {
            TextStatistics stats = TextPostProcessor.GetStatistics(_text.Text);
            var rows = new List<string[]>
            {
                new[] { "Символів усього", stats.Characters.ToString(CultureInfo.CurrentCulture) },
                new[] { "Символів без пробілів", stats.CharactersNoSpaces.ToString(CultureInfo.CurrentCulture) },
                new[] { "Слів", stats.Words.ToString(CultureInfo.CurrentCulture) },
                new[] { "Речень", stats.Sentences.ToString(CultureInfo.CurrentCulture) },
                new[] { "Абзаців", stats.Paragraphs.ToString(CultureInfo.CurrentCulture) },
                new[] { "Рядків", stats.Lines.ToString(CultureInfo.CurrentCulture) },
                new[] { "Кириличних літер", stats.CyrillicLetters.ToString(CultureInfo.CurrentCulture) },
                new[] { "Латинських літер", stats.LatinLetters.ToString(CultureInfo.CurrentCulture) },
                new[] { "Цифр", stats.Digits.ToString(CultureInfo.CurrentCulture) }
            };
            if (_document != null)
            {
                rows.Add(new[] { "Середня впевненість OCR, %", _document.AverageConfidence.ToString("0.0", CultureInfo.CurrentCulture) });
                rows.Add(new[] { "Час розпізнавання, с", (_document.ProcessingMs / 1000.0).ToString("0.00", CultureInfo.CurrentCulture) });
                rows.Add(new[] { "Мова розпізнавання", LanguageName(_document.Language) });
            }

            _statistics.BeginUpdate();
            _statistics.Items.Clear();
            foreach (string[] row in rows) _statistics.Items.Add(new ListViewItem(row));
            _statistics.EndUpdate();
        }

        private void HighlightSelectedEntity()
        {
            if (_entities.SelectedItems.Count == 0) return;
            var entity = (ExtractedEntity)_entities.SelectedItems[0].Tag;
            int index = _text.Text.IndexOf(entity.Value, StringComparison.Ordinal);
            if (index < 0) return;
            _tabs.SelectedIndex = 0;
            _text.Focus();
            _text.Select(index, entity.Value.Length);
            _text.ScrollToCaret();
        }

        #endregion

        #region Збереження, експорт, історія

        private void SaveToHistory()
        {
            if (_document == null || _busy) return;
            try
            {
                _document.ProcessedText = _text.Text;
                _document.WordCount = TextPostProcessor.CountWords(_text.Text);
                _service.Save(_document);
                _dirty = false;
                UpdateState();
                SetStatus("Документ збережено в історії.");
            }
            catch (Exception ex) when (ex is System.Data.Common.DbException || ex is IOException)
            {
                Dialogs.Error(this, "Не вдалося зберегти документ в історії. Перевірте, чи є вільне місце на диску.");
            }
        }

        private void ExportText(bool rtf)
        {
            if (_document == null) return;
            using (var dialog = new SaveFileDialog())
            {
                dialog.Title = "Експорт тексту";
                dialog.Filter = rtf ? "Документ RTF (*.rtf)|*.rtf" : "Текстовий файл (*.txt)|*.txt";
                dialog.FileName = Path.GetFileNameWithoutExtension(_document.FileName) + (rtf ? ".rtf" : ".txt");
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    if (rtf) _export.SaveRtf(dialog.FileName, _document.FileName, _text.Text);
                    else _export.SaveText(dialog.FileName, _text.Text);
                    SetStatus("Текст збережено у файл «" + Path.GetFileName(dialog.FileName) + "».");
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    Dialogs.Error(this, "Не вдалося записати файл. Можливо, він відкритий в іншій програмі.");
                }
            }
        }

        private void ExportEntities()
        {
            if (_document == null || _document.Entities.Count == 0)
            {
                Dialogs.Info(this, "У тексті не знайдено даних для експорту.");
                return;
            }
            using (var dialog = new SaveFileDialog())
            {
                dialog.Title = "Експорт знайдених даних";
                dialog.Filter = "Таблиця CSV (*.csv)|*.csv";
                dialog.FileName = Path.GetFileNameWithoutExtension(_document.FileName) + "_дані.csv";
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    _export.SaveEntitiesCsv(dialog.FileName, _document.Entities);
                    SetStatus("Дані збережено у файл «" + Path.GetFileName(dialog.FileName) + "».");
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    Dialogs.Error(this, "Не вдалося записати файл. Можливо, він відкритий в іншій програмі.");
                }
            }
        }

        private void ShowHistory()
        {
            if (_busy || !ConfirmDiscard()) return;
            using (var form = new HistoryForm(_service))
            {
                if (form.ShowDialog(this) != DialogResult.OK || form.SelectedId <= 0) return;
                DocumentRecord document = _service.Open(form.SelectedId);
                if (document == null)
                {
                    Dialogs.Warning(this, "Документ не знайдено. Можливо, його було видалено.");
                    return;
                }
                ReplaceImage(TryLoadSource(document.SourcePath));
                _imagePath = document.SourcePath;
                ShowDocument(document);
                SetStatus("Відкрито документ з історії: «" + document.FileName + "».");
            }
        }

        private Bitmap TryLoadSource(string path)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
            try { return _service.LoadImage(path); }
            catch (OcrException) { return null; }
        }

        private void ShowSettings()
        {
            using (var form = new SettingsForm(_settings, _ocr, Languages))
            {
                if (form.ShowDialog(this) != DialogResult.OK) return;
                _settingsRepository.Save(_settings);
                SelectLanguage(_settings.DefaultLanguage);
                SetStatus("Налаштування збережено.");
            }
        }

        private void ShowFindReplace()
        {
            if (_document == null) return;
            _tabs.SelectedIndex = 0;
            using (var form = new FindReplaceForm(_text)) form.ShowDialog(this);
        }

        private void ShowHelp()
        {
            using (var form = new HelpForm()) form.ShowDialog(this);
        }

        private void CopyAll()
        {
            if (string.IsNullOrEmpty(_text.Text)) return;
            Clipboard.SetText(_text.Text);
            SetStatus("Текст скопійовано в буфер обміну.");
        }

        #endregion

        #region Стан вікна

        private bool ConfirmDiscard()
        {
            if (!_dirty || _document == null) return true;
            DialogResult answer = Dialogs.AskSave(this, "Поточний результат не збережено в історії. Зберегти його?");
            if (answer == DialogResult.Cancel) return false;
            if (answer == DialogResult.Yes) SaveToHistory();
            return true;
        }

        private void ClearResult()
        {
            _document = null;
            _dirty = false;
            _rawText.Clear();
            SetText(string.Empty);
            _confidence.Text = string.Empty;
            FillEntities();
            _statistics.Items.Clear();
            UpdateState();
        }

        private void SetBusy(bool busy)
        {
            _busy = busy;
            _progress.Visible = busy;
            UseWaitCursor = busy;
            UpdateState();
        }

        private void UpdateState()
        {
            bool hasDocument = _document != null;
            _recognizeButton.Enabled = _image != null && !_busy;
            _text.ReadOnly = _busy || !hasDocument;
            _saveItem.Enabled = hasDocument && _dirty && !_busy;
            _exportTxtItem.Enabled = _exportRtfItem.Enabled = hasDocument && !_busy;
            _exportCsvItem.Enabled = hasDocument && !_busy && _document.Entities.Count > 0;
            string name = hasDocument ? _document.FileName : (_imagePath != null ? Path.GetFileName(_imagePath) : null);
            Text = "ТекстСкан" + (name != null ? " – " + name + (_dirty ? " *" : string.Empty) : string.Empty);
        }

        private void SetStatus(string text)
        {
            _status.Text = text;
        }

        private void SelectLanguage(string code)
        {
            int index = Array.FindIndex(Languages, l => l.Key == code);
            _language.SelectedIndex = index >= 0 ? index : 0;
        }

        private static string LanguageName(string code)
        {
            KeyValuePair<string, string> found = Languages.FirstOrDefault(l => l.Key == code);
            return found.Value ?? code;
        }

        private void OnKeyDown(object sender, KeyEventArgs e)
        {
            // Esc повертає до вихідного зображення, якщо ввімкнено перегляд обробленого.
            if (e.KeyCode == Keys.Escape && _showProcessed.Checked)
            {
                _showProcessed.Checked = false;
                e.Handled = true;
            }
        }

        private void OnFormClosing(object sender, FormClosingEventArgs e)
        {
            if (_busy)
            {
                Dialogs.Info(this, "Зачекайте завершення розпізнавання.");
                e.Cancel = true;
                return;
            }
            if (!ConfirmDiscard()) e.Cancel = true;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_preview != null) _preview.Dispose();
                if (_image != null) _image.Dispose();
            }
            base.Dispose(disposing);
        }

        #endregion
    }
}
