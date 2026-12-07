using System.Windows.Forms;

namespace TextScan.UI
{
    /// <summary>Єдине місце для показу повідомлень користувачеві, щоб усі вони мали однаковий вигляд.</summary>
    internal static class Dialogs
    {
        private const string Caption = "ТекстСкан";

        public static void Info(IWin32Window owner, string text)
        {
            MessageBox.Show(owner, text, Caption, MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        public static void Warning(IWin32Window owner, string text)
        {
            MessageBox.Show(owner, text, Caption, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        public static void Error(IWin32Window owner, string text)
        {
            MessageBox.Show(owner, text, Caption, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }

        public static bool Confirm(IWin32Window owner, string text)
        {
            return MessageBox.Show(owner, text, Caption, MessageBoxButtons.YesNo, MessageBoxIcon.Question,
                       MessageBoxDefaultButton.Button2) == DialogResult.Yes;
        }

        /// <summary>Повертає Yes – зберегти, No – не зберігати, Cancel – залишитися.</summary>
        public static DialogResult AskSave(IWin32Window owner, string text)
        {
            return MessageBox.Show(owner, text, Caption, MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
        }
    }
}
