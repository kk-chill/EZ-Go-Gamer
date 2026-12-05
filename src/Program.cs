using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace EZGoGamer
{
    internal static class Program
    {
        private const string RuntimeVersion = "1.0.4370.26";

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool SetDllDirectory(string lpPathName);

        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [DllImport("user32.dll")]
        private static extern bool SetProcessDpiAwarenessContext(IntPtr dpiFlag);

        private static readonly IntPtr DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2 = new IntPtr(-4);
        private static string _runtimeDir;

        [STAThread]
        private static void Main(string[] args)
        {
            try
            {
                if (!SetProcessDpiAwarenessContext(DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2))
                {
                    SetProcessDPIAware();
                }
            }
            catch
            {
                try { SetProcessDPIAware(); } catch { }
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            try
            {
                EnsureEmbeddedRuntime();
                AppDomain.CurrentDomain.AssemblyResolve += OnAssemblyResolve;
                LauncherApp.Run(args);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "启动器初始化失败：\n" + ex.Message + "\n\n" + ex.StackTrace,
                    "EZ-Go Gamer",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error
                );
            }
        }

        private static void EnsureEmbeddedRuntime()
        {
            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            _runtimeDir = Path.Combine(localAppData, "EZGoGamer", "runtime", RuntimeVersion);
            Directory.CreateDirectory(_runtimeDir);

            ExtractResourceIfMissing("Microsoft.Web.WebView2.Core.dll", Path.Combine(_runtimeDir, "Microsoft.Web.WebView2.Core.dll"));
            ExtractResourceIfMissing("Microsoft.Web.WebView2.WinForms.dll", Path.Combine(_runtimeDir, "Microsoft.Web.WebView2.WinForms.dll"));
            ExtractResourceIfMissing("WebView2Loader.dll", Path.Combine(_runtimeDir, "WebView2Loader.dll"));

            SetDllDirectory(_runtimeDir);
        }

        private static void ExtractResourceIfMissing(string resourceName, string targetPath)
        {
            if (File.Exists(targetPath) && new FileInfo(targetPath).Length > 0)
            {
                return;
            }

            Assembly asm = Assembly.GetExecutingAssembly();
            using (Stream s = asm.GetManifestResourceStream(resourceName))
            {
                if (s == null)
                {
                    throw new FileNotFoundException("Embedded runtime resource not found: " + resourceName);
                }

                string tempPath = targetPath + ".tmp";
                using (FileStream fs = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    s.CopyTo(fs);
                }
                if (File.Exists(targetPath))
                {
                    File.Delete(targetPath);
                }
                File.Move(tempPath, targetPath);
            }
        }

        private static Assembly OnAssemblyResolve(object sender, ResolveEventArgs args)
        {
            try
            {
                string simpleName = new AssemblyName(args.Name).Name;
                string candidate = Path.Combine(_runtimeDir, simpleName + ".dll");
                if (File.Exists(candidate))
                {
                    return Assembly.LoadFrom(candidate);
                }
            }
            catch { }
            return null;
        }
    }

    internal static class LauncherApp
    {
        public static void Run(string[] args)
        {
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            if (args != null && args.Length > 0 && Directory.Exists(args[0]))
            {
                baseDir = args[0];
            }
            Application.Run(new LauncherForm(baseDir));
        }
    }
}

