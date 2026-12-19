using System;
using System.Windows.Forms;

namespace Rynix
{
    // WinForms entry point (replaces the old console test driver).
    static class EntryPoint
    {
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }
}
