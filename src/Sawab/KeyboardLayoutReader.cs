using System;
using System.Collections.Generic;
using System.Text;

namespace Sawab
{
    /// <summary>
    /// Builds the English ⇄ Arabic table from the keyboard layouts installed on this PC,
    /// by asking Windows what each physical key types in each layout (works for Arabic 101,
    /// 102, 102 AZERTY and any English layout). Falls back to the built-in table.
    /// </summary>
    internal static class KeyboardLayoutReader
    {
        // Virtual keys that type characters: letters and the OEM punctuation keys.
        private static readonly ushort[] Keys = BuildKeyList();

        private static ushort[] BuildKeyList()
        {
            var keys = new List<ushort>();
            for (ushort vk = 0x41; vk <= 0x5A; vk++) keys.Add(vk);                    // A–Z
            keys.AddRange(new ushort[] { 0xBA, 0xBB, 0xBC, 0xBD, 0xBE, 0xBF, 0xC0,  // ;= ,- ./ `
                                         0xDB, 0xDC, 0xDD, 0xDE, 0xE2 });           // [ \ ] ' <>
            return keys.ToArray();
        }

        public static void Apply()
        {
            try
            {
                IntPtr arabic = FindLayout(0x01);
                IntPtr english = FindLayout(0x09);
                if (arabic == IntPtr.Zero || english == IntPtr.Zero)
                {
                    LayoutConverter.ResetToDefault();
                    return;
                }

                var map = new List<KeyValuePair<char, string>>();
                foreach (bool shift in new[] { false, true })
                {
                    foreach (ushort vk in Keys)
                    {
                        string en = Translate(vk, shift, english);
                        string ar = Translate(vk, shift, arabic);
                        if (en == null || ar == null || en.Length != 1) continue;
                        char e = en[0];
                        if (e < 0x21 || e > 0x7E || char.IsDigit(e)) continue;   // printable ASCII, not digits
                        if (ar == en) continue;
                        map.Add(new KeyValuePair<char, string>(e, ar));
                    }
                }

                if (map.Count >= 20) LayoutConverter.UseMapping(map);
                else LayoutConverter.ResetToDefault();
            }
            catch
            {
                LayoutConverter.ResetToDefault();
            }
        }

        private static IntPtr FindLayout(int primaryLanguage)
        {
            int count = Native.GetKeyboardLayoutList(0, null);
            if (count <= 0) return IntPtr.Zero;
            var layouts = new IntPtr[count];
            Native.GetKeyboardLayoutList(count, layouts);
            foreach (IntPtr hkl in layouts)
            {
                int langId = (int)((long)hkl & 0xFFFF);
                if ((langId & 0x3FF) == primaryLanguage) return hkl;
            }
            return IntPtr.Zero;
        }

        private static string Translate(ushort vk, bool shift, IntPtr hkl)
        {
            var state = new byte[256];
            if (shift) state[Native.VK_SHIFT] = 0x80;
            uint scan = Native.MapVirtualKeyEx(vk, 0 /* MAPVK_VK_TO_VSC */, hkl);
            var buffer = new StringBuilder(8);
            // Flag 4: do not change the keyboard state (Windows 10 1607+).
            int n = Native.ToUnicodeEx(vk, scan, state, buffer, buffer.Capacity, 4, hkl);
            if (n < 0)
            {
                // Dead key: clear it and ignore this key.
                Native.ToUnicodeEx(vk, scan, state, buffer, buffer.Capacity, 4, hkl);
                return null;
            }
            if (n == 0) return null;
            string s = buffer.ToString(0, Math.Min(n, buffer.Length));
            foreach (char c in s) if (char.IsControl(c)) return null;
            return s;
        }
    }
}
