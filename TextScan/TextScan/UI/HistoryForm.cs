using System;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using TextScan.Models;
using TextScan.Services;

namespace TextScan.UI
{
    /// <summary>Перегляд, пошук, відкриття та видалення раніше розпізнаних документів.</summary>
    public class HistoryForm : Form
    {
        private readonly DocumentService _service;
        private readonly TextBox _search;
        private readonly ListView _list;
        private readonly Button _open, _delete;
        private readonly Label _count;
        private readonly Timer _searchDelay;

        public long SelectedId { get; private set; }

        public HistoryForm(DocumentService service)
        {
            _service = service;

            Text = "Історія документів";
            Font = new Font("Segoe UI", 9.5f);
            Size = new Size(860, 520);
            MinimumSize = new Size(640, 360);
            StartPosition = FormStartPosition.CenterParent;
            KeyPreview = true;
            ShowInTaskbar = false;

            var top = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 40, Padding = new Padding(8, 8, 8, 0) };
            top.Controls.Add(new Label { Text = "Пошук за назвою або текстом:", AutoSize = true, Margin = new Padding(0, 5, 6, 0) });
            _search = new TextBox { Width = 360 };
            top.Controls.Add(_search);

            _list = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, GridLines = true, MultiSelect = false };
            _list.Columns.Add("Дата", 140);
            _list.Columns.Add("Файл", 260);
            _list.Columns.Add("Мова", 90);
            _list.Columns.Add("Слів", 70, HorizontalAlignment.Right);
            _list.Columns.Add("Точність, %", 100, HorizontalAlignment.Right);
            _list.SelectedIndexChanged += (s, e) => UpdateButtons();
            _list.DoubleClick += (s, e) => OpenSelected();

            var bottom = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 46, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(8) };
            var close = new Button { Text = "Закрити", AutoSize = true, DialogResult = DialogResult.Cancel };
            _open = new Button { Text = "Відкрити", AutoSize = true };
            _delete = new Button { Text = "Видалити", AutoSize = true };
            _count = new Label { AutoSize = true, Margin = new Padding(0, 8, 20, 0) };
            _open.Click += (s, e) => OpenSelected();
            _delete.Click += (s, e) => DeleteSelected();
            bottom.Controls.AddRange(new Control[] { close, _open, _delete, _count });

            Controls.Add(_list);
            Controls.Add(top);
            Controls.Add(bottom);
            CancelButton = close;

            // Пошук запускається через 300 мс після останнього натискання, щоб не звертатися до бази на кожну літеру.
            _searchDelay = new Timer { Interval = 300 };
            _searchDelay.Tick += (s, e) => { _searchDelay.Stop(); LoadList(); };
            _search.TextChanged += (s, e) => { _searchDelay.Stop(); _searchDelay.Start(); };

            KeyDown += OnKeyDown;
            Load += (s, e) => LoadList();
        }

        private void LoadList()
        {
            _list.BeginUpdate();
            _list.Items.Clear();
            foreach (DocumentRecord doc in _service.History(_search.Text))
            {
                var item = new ListViewItem(doc.CreatedAt.ToString("dd.MM.yyyy HH:mm", CultureInfo.CurrentCulture)) { Tag = doc.Id };
                item.SubItems.Add(doc.FileName);
                item.SubItems.Add(doc.Language);
                item.SubItems.Add(doc.WordCount.ToString(CultureInfo.CurrentCulture));
                item.SubItems.Add(doc.AverageConfidence.ToString("0.0", CultureInfo.CurrentCulture));
                _list.Items.Add(item);
            }
            _list.EndUpdate();
            if (_list.Items.Count > 0) _list.Items[0].Selected = true;
            _count.Text = "Документів: " + _list.Items.Count;
            UpdateButtons();
        }

        private void UpdateButtons()
        {
            _open.Enabled = _delete.Enabled = _list.SelectedItems.Count == 1;
        }

        private void OpenSelected()
        {
            if (_list.SelectedItems.Count != 1) return;
            SelectedId = (long)_list.SelectedItems[0].Tag;
            DialogResult = DialogResult.OK;
        }

        private void DeleteSelected()
        {
            if (_list.SelectedItems.Count != 1) return;
            string name = _list.SelectedItems[0].SubItems[1].Text;
            if (!Dialogs.Confirm(this, "Видалити документ «" + name + "» з історії? Цю дію неможливо скасувати.")) return;
            _service.Delete((long)_list.SelectedItems[0].Tag);
            LoadList();
        }

        private void OnKeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter && _list.Focused) { OpenSelected(); e.Handled = true; }
            else if (e.KeyCode == Keys.Delete && _list.Focused) { DeleteSelected(); e.Handled = true; }
            else if (e.KeyCode == Keys.F && e.Control) { _search.Focus(); e.Handled = true; }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _searchDelay.Dispose();
            base.Dispose(disposing);
        }
    }
}
