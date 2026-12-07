using System;
using System.Drawing;
using System.Windows.Forms;

namespace TextScan.UI
{
    /// <summary>Пошук і заміна фрагментів у розпізнаному тексті.</summary>
    public class FindReplaceForm : Form
    {
        private readonly RichTextBox _target;
        private readonly TextBox _find, _replace;
        private readonly CheckBox _matchCase;
        private readonly Label _result;

        public FindReplaceForm(RichTextBox target)
        {
            _target = target;

            Text = "Знайти і замінити";
            Font = new Font("Segoe UI", 9.5f);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(480, 170);

            var grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, Padding = new Padding(10) };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            _find = new TextBox { Dock = DockStyle.Fill, Text = target.SelectedText };
            _replace = new TextBox { Dock = DockStyle.Fill };
            _matchCase = new CheckBox { Text = "Враховувати регістр", AutoSize = true };
            _result = new Label { AutoSize = true, ForeColor = Color.DimGray, Margin = new Padding(3, 6, 3, 0) };

            var findNext = new Button { Text = "Знайти далі", Width = 130 };
            var replaceOne = new Button { Text = "Замінити", Width = 130 };
            var replaceAll = new Button { Text = "Замінити все", Width = 130 };
            findNext.Click += (s, e) => FindNext();
            replaceOne.Click += (s, e) => ReplaceOne();
            replaceAll.Click += (s, e) => ReplaceAll();

            grid.Controls.Add(new Label { Text = "Знайти:", AutoSize = true, Margin = new Padding(3, 6, 6, 0) }, 0, 0);
            grid.Controls.Add(_find, 1, 0);
            grid.Controls.Add(findNext, 2, 0);
            grid.Controls.Add(new Label { Text = "Замінити на:", AutoSize = true, Margin = new Padding(3, 6, 6, 0) }, 0, 1);
            grid.Controls.Add(_replace, 1, 1);
            grid.Controls.Add(replaceOne, 2, 1);
            grid.Controls.Add(_matchCase, 1, 2);
            grid.Controls.Add(replaceAll, 2, 2);
            grid.Controls.Add(_result, 1, 3);
            Controls.Add(grid);

            var cancel = new Button { DialogResult = DialogResult.Cancel, Size = Size.Empty };
            Controls.Add(cancel);
            AcceptButton = findNext;
            CancelButton = cancel;
        }

        private StringComparison Comparison
        {
            get { return _matchCase.Checked ? StringComparison.Ordinal : StringComparison.CurrentCultureIgnoreCase; }
        }

        private bool FindNext()
        {
            string what = _find.Text;
            if (what.Length == 0) return false;

            int start = _target.SelectionStart + _target.SelectionLength;
            int index = start < _target.TextLength ? _target.Text.IndexOf(what, start, Comparison) : -1;
            if (index < 0) index = _target.Text.IndexOf(what, 0, Comparison);   // пошук з початку тексту
            if (index < 0)
            {
                _result.Text = "Збігів не знайдено.";
                return false;
            }
            _target.Select(index, what.Length);
            _target.ScrollToCaret();
            _result.Text = string.Empty;
            return true;
        }

        private void ReplaceOne()
        {
            if (_target.ReadOnly) return;
            if (string.Equals(_target.SelectedText, _find.Text, Comparison) && _find.Text.Length > 0)
                _target.SelectedText = _replace.Text;
            FindNext();
        }

        private void ReplaceAll()
        {
            if (_target.ReadOnly || _find.Text.Length == 0) return;
            string text = _target.Text;
            int count = 0, index = 0;
            var builder = new System.Text.StringBuilder();
            while (true)
            {
                int found = text.IndexOf(_find.Text, index, Comparison);
                if (found < 0) break;
                builder.Append(text, index, found - index).Append(_replace.Text);
                index = found + _find.Text.Length;
                count++;
            }
            if (count == 0)
            {
                _result.Text = "Збігів не знайдено.";
                return;
            }
            builder.Append(text, index, text.Length - index);
            _target.Text = builder.ToString();
            _result.Text = "Виконано замін: " + count + ".";
        }
    }
}
