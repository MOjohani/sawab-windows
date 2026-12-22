using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace Sawab
{
    /// <summary>
    /// Copies the current selection, converts it, pastes it back and restores the clipboard.
    /// Runs only when the user presses the hotkey. Nothing is stored or sent anywhere.
    /// </summary>
    internal static class TextSwapper
    {
        public static void Run(bool switchLayout, ushort hotkeyVk)
        {
            IntPtr target = Native.GetForegroundWindow();
            WaitForKeysReleased(hotkeyVk, 1500);

            ClipboardBackup backup = ClipboardBackup.Capture();
            Direction direction = Direction.None;
            bool pasted = false;
            try
            {
                string text = CopySelection();
                if (string.IsNullOrEmpty(text))
                {
                    // Nothing selected: select from the start of the line to the cursor.
                    Keyboard.ShiftHome();
                    Thread.Sleep(40);
                    text = CopySelection();
                }
                if (string.IsNullOrEmpty(text))
                    return;

                KeyboardLayoutReader.Apply();
                string result = LayoutConverter.AutoConvert(text, out direction);
                if (direction == Direction.None || result == text)
                    return;

                SetClipboardText(result);
                Keyboard.Ctrl(Native.VK_V);
                pasted = true;
            }
            finally
            {
                // Give slower apps (Teams, Outlook) time to read the clipboard before restoring it.
                Thread.Sleep(pasted ? 350 : 50);
                backup.Restore();
            }

            if (switchLayout)
                KeyboardLayouts.SwitchTo(target, direction == Direction.ToArabic ? 0x01 : 0x09);
        }

        private static void WaitForKeysReleased(ushort hotkeyVk, int timeoutMs)
        {
            ushort[] keys = { Native.VK_CONTROL, Native.VK_MENU, Native.VK_SHIFT, Native.VK_LWIN, Native.VK_RWIN, hotkeyVk };
            var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < timeoutMs)
            {
                bool anyDown = false;
                foreach (ushort k in keys)
                {
                    if ((Native.GetAsyncKeyState(k) & 0x8000) != 0) { anyDown = true; break; }
                }
                if (!anyDown) return;
                Thread.Sleep(15);
            }
        }

        private static string CopySelection()
        {
            uint before = Native.GetClipboardSequenceNumber();
            Keyboard.Ctrl(Native.VK_C);

            var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < 600)
            {
                Thread.Sleep(20);
                if (Native.GetClipboardSequenceNumber() != before)
                {
                    Thread.Sleep(30);
                    return TryGetText();
                }
            }
            return null;
        }

        private static string TryGetText()
        {
            for (int i = 0; i < 6; i++)
            {
                try
                {
                    return Clipboard.ContainsText() ? Clipboard.GetText() : null;
                }
                catch (ExternalException)
                {
                    Thread.Sleep(30);
                }
            }
            return null;
        }

        private static void SetClipboardText(string text)
        {
            var data = new DataObject();
            data.SetData(DataFormats.UnicodeText, text);
            // Keep the temporary text out of Windows clipboard history (Win+V) and cloud sync.
            data.SetData("CanIncludeInClipboardHistory", false, new MemoryStream(BitConverter.GetBytes(0)));
            data.SetData("CanUploadToCloudClipboard", false, new MemoryStream(BitConverter.GetBytes(0)));
            Clipboard.SetDataObject(data, true, 8, 40);
        }
    }

    internal sealed class ClipboardBackup
    {
        private DataObject _data;

        public static ClipboardBackup Capture()
        {
            var backup = new ClipboardBackup();
            try
            {
                IDataObject source = Clipboard.GetDataObject();
                if (source != null)
                {
                    var copy = new DataObject();
                    foreach (string format in source.GetFormats(false))
                    {
                        try
                        {
                            object value = source.GetData(format, false);
                            if (value != null) copy.SetData(format, false, value);
                        }
                        catch
                        {
                            // Some formats cannot be copied; skip them.
                        }
                    }
                    backup._data = copy;
                }
            }
            catch
            {
                // Clipboard busy: nothing to restore.
            }
            return backup;
        }

        public void Restore()
        {
            try
            {
                if (_data != null && _data.GetFormats().Length > 0)
                    Clipboard.SetDataObject(_data, true, 8, 40);
                else
                    Clipboard.Clear();
            }
            catch
            {
                // Best effort.
            }
        }
    }

    internal static class Keyboard
    {
        public static void Ctrl(ushort vk) =>
            Send(Key(Native.VK_CONTROL, false), Key(vk, false), Key(vk, true), Key(Native.VK_CONTROL, true));

        public static void ShiftHome() =>
            Send(Key(Native.VK_SHIFT, false), Key(Native.VK_HOME, false, true), Key(Native.VK_HOME, true, true), Key(Native.VK_SHIFT, true));

        private static Native.INPUT Key(ushort vk, bool up, bool extended = false)
        {
            uint flags = (up ? Native.KEYEVENTF_KEYUP : 0) | (extended ? Native.KEYEVENTF_EXTENDEDKEY : 0);
            return new Native.INPUT
            {
                type = Native.INPUT_KEYBOARD,
                U = new Native.InputUnion { ki = new Native.KEYBDINPUT { wVk = vk, dwFlags = flags } }
            };
        }

        private static void Send(params Native.INPUT[] inputs) =>
            Native.SendInput((uint)inputs.Length, inputs, Marshal.SizeOf(typeof(Native.INPUT)));
    }

    internal static class KeyboardLayouts
    {
        /// <summary>Switches the target window to the first installed layout of the given primary language
        /// (0x01 = Arabic, 0x09 = English). Does nothing if that language isn't installed.</summary>
        public static void SwitchTo(IntPtr window, int primaryLanguage)
        {
            if (window == IntPtr.Zero) return;

            int count = Native.GetKeyboardLayoutList(0, null);
            if (count <= 0) return;
            var layouts = new IntPtr[count];
            Native.GetKeyboardLayoutList(count, layouts);

            foreach (IntPtr hkl in layouts)
            {
                int langId = (int)((long)hkl & 0xFFFF);
                if ((langId & 0x3FF) == primaryLanguage)
                {
                    Native.PostMessage(window, Native.WM_INPUTLANGCHANGEREQUEST, IntPtr.Zero, hkl);
                    return;
                }
            }
        }
    }
}
