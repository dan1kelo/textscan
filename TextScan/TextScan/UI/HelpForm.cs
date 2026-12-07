using System.Drawing;
using System.Windows.Forms;

namespace TextScan.UI
{
    /// <summary>Вікно довідки (F1).</summary>
    public class HelpForm : Form
    {
        private const string HelpText =
@"ПОРЯДОК РОБОТИ

1. Відкрийте зображення документа: меню «Файл → Відкрити зображення» (Ctrl+O) або перетягніть файл у вікно програми. Підтримуються формати PNG, JPG, BMP, TIFF і GIF.
2. Оберіть мову документа. Для українських документів з латиницею (адреси сайтів, e-mail) рекомендовано «Українська + англійська».
3. За потреби змініть параметри обробки зображення. Позначка «Показати оброблене» дозволяє одразу побачити, яким зображення надійде на розпізнавання. Клавіша Esc повертає вихідне зображення.
4. Натисніть «Розпізнати текст» (F5). Результат з'явиться на вкладці «Оброблений текст».
5. Відредагуйте текст, якщо потрібно, і натисніть F6 – програма повторно очистить текст і знайде в ньому дати, суми, телефони, e-mail, IBAN та коди ЄДРПОУ.
6. Збережіть результат в історії (Ctrl+S) або експортуйте його у файл через меню «Файл».

ПОРАДИ ДЛЯ КРАЩОГО РЕЗУЛЬТАТУ

– Використовуйте скани з роздільною здатністю не менше 300 dpi.
– Якщо текст на фото блідий або фон нерівномірний, вимкніть «Автоматичний поріг» і підберіть поріг вручну.
– Якщо документ розташований боком, поверніть його кнопками «Ліворуч» / «Праворуч» (Ctrl+L / Ctrl+R).
– Значення «сумнівне» у вкладці «Знайдені дані» означає, що номер рахунку, код або дата не пройшли перевірку і, ймовірно, розпізнані з помилкою.

КЛАВІШІ

F1 – довідка;  F5 – розпізнати;  F6 – очистити та проаналізувати текст;
Ctrl+O – відкрити;  Ctrl+S – зберегти в історії;  Ctrl+H – знайти і замінити;
Ctrl+J – історія документів;  Enter – підтвердити;  Esc – скасувати або закрити вікно;
Tab / Shift+Tab – перехід між полями.";

        public HelpForm()
        {
            Text = "Довідка";
            Font = new Font("Segoe UI", 10f);
            Size = new Size(720, 620);
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            MinimizeBox = false;

            var text = new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                BackColor = Color.White,
                Text = HelpText.Replace("\r\n", "\n").Replace("\n", "\r\n")
            };
            var close = new Button { Text = "Закрити", Dock = DockStyle.Bottom, Height = 36, DialogResult = DialogResult.Cancel };
            Controls.Add(text);
            Controls.Add(close);
            CancelButton = close;
            Shown += (s, e) => { text.SelectionLength = 0; close.Focus(); };
        }
    }
}
