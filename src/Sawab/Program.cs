using System;
using System.Threading;
using System.Windows.Forms;

namespace Sawab
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            using (var mutex = new Mutex(true, @"Local\Sawab.SingleInstance", out bool isFirstInstance))
            {
                if (!isFirstInstance)
                    return;

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new TrayContext(Array.IndexOf(args, "--show-menu") >= 0));
                GC.KeepAlive(mutex);
            }
        }
    }
}
