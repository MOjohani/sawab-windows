using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Sawab
{
    internal sealed class TrayContext : ApplicationContext
    {
        private const string HotkeyLabel = "Ctrl + Alt + Space";
        private const ushort HotkeyVk = Native.VK_SPACE;

        private readonly NotifyIcon _tray;
        private readonly HotkeyWindow _hotkey;
        private readonly bool _packaged;
        private readonly ToolStripMenuItem _autoSwitchItem;
        private readonly ToolStripMenuItem _startupItem;
        private bool _busy;

        public TrayContext()
        {
            _packaged = Native.IsPackaged();

            var menu = new ContextMenuStrip { RightToLeft = RightToLeft.Yes };
            menu.Items.Add(new ToolStripMenuItem("صواب سواب — " + HotkeyLabel) { Enabled = false });
            menu.Items.Add(new ToolStripSeparator());

            _autoSwitchItem = new ToolStripMenuItem("تبديل لغة لوحة المفاتيح تلقائيًا بعد التحويل")
            {
                Checked = Settings.AutoSwitchLayout,
                CheckOnClick = true
            };
            _autoSwitchItem.CheckedChanged += (s, e) => Settings.AutoSwitchLayout = _autoSwitchItem.Checked;
            menu.Items.Add(_autoSwitchItem);

            if (_packaged)
            {
                _startupItem = new ToolStripMenuItem("التشغيل مع بدء ويندوز…");
                _startupItem.Click += (s, e) => OpenStartupSettings();
            }
            else
            {
                _startupItem = new ToolStripMenuItem("التشغيل مع بدء ويندوز") { Checked = Startup.IsEnabled, CheckOnClick = true };
                _startupItem.CheckedChanged += (s, e) => Startup.SetEnabled(_startupItem.Checked);
            }
            menu.Items.Add(_startupItem);

            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("طريقة الاستخدام", null, (s, e) => ShowHelp());
            menu.Items.Add("عن صواب سواب", null, (s, e) => ShowAbout());
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("خروج", null, (s, e) => ExitThread());

            _tray = new NotifyIcon
            {
                Icon = LoadIcon(),
                Text = "صواب سواب — " + HotkeyLabel,
                ContextMenuStrip = menu,
                Visible = true
            };
            _tray.DoubleClick += (s, e) => ShowHelp();

            _hotkey = new HotkeyWindow(Native.MOD_CONTROL | Native.MOD_ALT, HotkeyVk);
            _hotkey.Pressed += OnHotkey;

            if (!_hotkey.Registered)
            {
                _tray.ShowBalloonTip(8000, "تعذّر تفعيل الاختصار",
                    "الاختصار " + HotkeyLabel + " مستخدم من برنامج آخر. أغلق ذلك البرنامج ثم أعد تشغيل صواب سواب.",
                    ToolTipIcon.Warning);
            }
            else if (Settings.IsFirstRun)
            {
                if (!_packaged) Startup.SetEnabled(true);
                if (_startupItem.CheckOnClick) _startupItem.Checked = Startup.IsEnabled;
                _tray.ShowBalloonTip(8000, "صواب سواب يعمل الآن",
                    "حدّد نصًّا كُتب بلغة غير مقصودة، ثم اضغط " + HotkeyLabel + ".",
                    ToolTipIcon.Info);
                Settings.IsFirstRun = false;
            }
        }

        private void OnHotkey()
        {
            if (_busy) return;
            _busy = true;
            try
            {
                TextSwapper.Run(Settings.AutoSwitchLayout, HotkeyVk);
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
            }
            finally
            {
                _busy = false;
            }
        }

        private static Icon LoadIcon()
        {
            using (var stream = typeof(TrayContext).Assembly.GetManifestResourceStream("Sawab.sawab.ico"))
            {
                return stream != null ? new Icon(stream) : SystemIcons.Application;
            }
        }

        private static void OpenStartupSettings()
        {
            try { Process.Start("ms-settings:startupapps"); } catch { }
        }

        private static void ShowHelp()
        {
            Show("طريقة الاستخدام",
                "١. حدّد النص الذي كُتب بلغة غير مقصودة.\n" +
                "٢. اضغط " + HotkeyLabel + ".\n\n" +
                "يُستبدل النص بلغته الصحيحة، وتتبدّل لغة لوحة المفاتيح تلقائيًا.\n" +
                "إن لم تحدّد نصًّا، يُحوَّل السطر من بدايته حتى موضع المؤشر.\n\n" +
                "يعمل صواب سواب في الاتجاهين: من الإنجليزية إلى العربية، ومن العربية إلى الإنجليزية.");
        }

        private static void ShowAbout()
        {
            Version v = typeof(TrayContext).Assembly.GetName().Version;
            Show("عن صواب سواب",
                "صواب سواب — الإصدار " + v.ToString(3) + "\n\n" +
                "يُعيد صواب سواب نصّك إلى لغته الصحيحة بضغطة واحدة، في أي برنامج.\n\n" +
                "الخصوصية: يعمل صواب سواب على جهازك فقط، ولا يتصل بالإنترنت، ولا يراقب ما تكتبه. " +
                "لا يعمل إلا حين تضغط الاختصار، ولا يحفظ أي نص.");
        }

        private static void Show(string title, string text) =>
            MessageBox.Show(text, title, MessageBoxButtons.OK, MessageBoxIcon.Information,
                MessageBoxDefaultButton.Button1, MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign);

        protected override void ExitThreadCore()
        {
            _hotkey.Dispose();
            _tray.Visible = false;
            _tray.Dispose();
            base.ExitThreadCore();
        }
    }

    internal sealed class HotkeyWindow : NativeWindow, IDisposable
    {
        private const int HotkeyId = 0x5A5A;
        public event Action Pressed;
        public bool Registered { get; }

        public HotkeyWindow(uint modifiers, uint vk)
        {
            CreateHandle(new CreateParams { Parent = new IntPtr(-3) }); // message-only window
            Registered = Native.RegisterHotKey(Handle, HotkeyId, modifiers | Native.MOD_NOREPEAT, vk);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Native.WM_HOTKEY && m.WParam.ToInt32() == HotkeyId)
            {
                Pressed?.Invoke();
                return;
            }
            base.WndProc(ref m);
        }

        public void Dispose()
        {
            if (Registered) Native.UnregisterHotKey(Handle, HotkeyId);
            DestroyHandle();
        }
    }

    internal static class Settings
    {
        private const string KeyPath = @"Software\Sawab";

        public static bool AutoSwitchLayout
        {
            get => Get("AutoSwitchLayout", 1) == 1;
            set => Set("AutoSwitchLayout", value ? 1 : 0);
        }

        public static bool IsFirstRun
        {
            get => Get("FirstRunDone", 0) == 0;
            set => Set("FirstRunDone", value ? 0 : 1);
        }

        private static int Get(string name, int fallback)
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(KeyPath))
                    return key?.GetValue(name) is int i ? i : fallback;
            }
            catch { return fallback; }
        }

        private static void Set(string name, int value)
        {
            try
            {
                using (var key = Registry.CurrentUser.CreateSubKey(KeyPath))
                    key?.SetValue(name, value, RegistryValueKind.DWord);
            }
            catch { }
        }
    }

    /// <summary>Start-with-Windows for the standalone .exe. The Store (MSIX) version uses a manifest StartupTask instead.</summary>
    internal static class Startup
    {
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string ValueName = "Sawab";

        public static bool IsEnabled
        {
            get
            {
                try
                {
                    using (var key = Registry.CurrentUser.OpenSubKey(RunKey))
                        return key?.GetValue(ValueName) != null;
                }
                catch { return false; }
            }
        }

        public static void SetEnabled(bool enabled)
        {
            try
            {
                using (var key = Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    if (key == null) return;
                    if (enabled) key.SetValue(ValueName, "\"" + Application.ExecutablePath + "\"");
                    else key.DeleteValue(ValueName, false);
                }
            }
            catch { }
        }
    }
}
