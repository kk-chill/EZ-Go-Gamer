using System;
using System.IO;
using System.Windows.Forms;

namespace EZGoGamer
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            try
            {
                string baseDir = AppDomain.CurrentDomain.BaseDirectory;
                if (args != null && args.Length > 0 && Directory.Exists(args[0]))
                {
                    baseDir = args[0];
                }
                Application.Run(new LauncherForm(baseDir));
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "EZ-Go Gamer 启动失败：\n" + ex.Message,
                    "EZ-Go Gamer",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error
                );
            }
        }
    }
}
