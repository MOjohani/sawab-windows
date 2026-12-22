using System.Collections.Generic;
using System.Text;

namespace Sawab
{
    public enum Direction
    {
        None,
        ToArabic,
        ToEnglish
    }

    /// <summary>
    /// Converts text typed with the wrong keyboard layout (US English ⇄ Arabic 101).
    /// Pure logic, no Windows dependencies, so it can be unit-tested anywhere.
    /// </summary>
    public static class LayoutConverter
    {
        // English key → Arabic character(s) produced by the same physical key on the Arabic (101) layout.
        private static readonly string[] Pairs =
        {
            // Unshifted
            "`", "ذ", "q", "ض", "w", "ص", "e", "ث", "r", "ق", "t", "ف",
            "y", "غ", "u", "ع", "i", "ه", "o", "خ", "p", "ح", "[", "ج",
            "]", "د", "a", "ش", "s", "س", "d", "ي", "f", "ب", "g", "ل",
            "h", "ا", "j", "ت", "k", "ن", "l", "م", ";", "ك", "'", "ط",
            "z", "ئ", "x", "ء", "c", "ؤ", "v", "ر", "b", "لا", "n", "ى",
            "m", "ة", ",", "و", ".", "ز", "/", "ظ",
            // Shifted
            "~", "ّ", "Q", "َ", "W", "ً", "E", "ُ", "R", "ٌ", "T", "لإ",
            "Y", "إ", "I", "÷", "O", "×", "P", "؛", "A", "ِ", "S", "ٍ",
            "D", "]", "F", "[", "G", "لأ", "H", "أ", "J", "ـ", "K", "،",
            "L", "/", "Z", "~", "X", "ْ", "C", "}", "V", "{", "B", "لآ",
            "N", "آ", "?", "؟"
        };

        private static readonly Dictionary<char, string> EnToAr = new Dictionary<char, string>();
        private static readonly Dictionary<char, char> ArToEn = new Dictionary<char, char>();

        static LayoutConverter()
        {
            ResetToDefault();
        }

        /// <summary>Restores the built-in US-English ⇄ Arabic (101) table.</summary>
        public static void ResetToDefault()
        {
            var map = new List<KeyValuePair<char, string>>();
            for (int i = 0; i < Pairs.Length; i += 2)
                map.Add(new KeyValuePair<char, string>(Pairs[i][0], Pairs[i + 1]));
            UseMapping(map);
        }

        /// <summary>Replaces the table with one read from the user's installed keyboard layouts.</summary>
        public static void UseMapping(IEnumerable<KeyValuePair<char, string>> enToAr)
        {
            EnToAr.Clear();
            ArToEn.Clear();
            foreach (var pair in enToAr)
            {
                char en = pair.Key;
                string ar = pair.Value;
                if (string.IsNullOrEmpty(ar) || EnToAr.ContainsKey(en)) continue;
                EnToAr[en] = ar;

                // Reverse only single, non-ASCII characters (ligatures like «لا» are two
                // characters and reverse naturally letter by letter).
                if (ar.Length == 1 && ar[0] > 127 && !ArToEn.ContainsKey(ar[0]))
                    ArToEn[ar[0]] = en;
            }

            // Persian/Urdu look-alikes that sometimes appear in Arabic text.
            if (!ArToEn.ContainsKey('ی') && ArToEn.TryGetValue('ي', out char ya)) ArToEn['ی'] = ya;
            if (!ArToEn.ContainsKey('ک') && ArToEn.TryGetValue('ك', out char kaf)) ArToEn['ک'] = kaf;
        }

        public static int MappingCount => EnToAr.Count;

        public static bool IsArabicChar(char c) => c >= '؀' && c <= 'ۿ';

        private static bool IsLatinLetter(char c) => (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z');

        /// <summary>Decides which way the text should be converted.</summary>
        public static Direction Detect(string text)
        {
            if (string.IsNullOrEmpty(text))
                return Direction.None;

            int arabic = 0, latin = 0, mappable = 0;
            foreach (char c in text)
            {
                if (IsArabicChar(c)) arabic++;
                else if (IsLatinLetter(c)) latin++;
                if (EnToAr.ContainsKey(c)) mappable++;
            }

            if (arabic > latin) return Direction.ToEnglish;
            if (latin > 0 || mappable > 0) return Direction.ToArabic;
            return Direction.None;
        }

        public static string Convert(string text, Direction direction)
        {
            if (string.IsNullOrEmpty(text) || direction == Direction.None)
                return text;

            var sb = new StringBuilder(text.Length + 8);
            foreach (char c in text)
            {
                if (direction == Direction.ToArabic && EnToAr.TryGetValue(c, out string ar))
                    sb.Append(ar);
                else if (direction == Direction.ToEnglish && ArToEn.TryGetValue(c, out char en))
                    sb.Append(en);
                else
                    sb.Append(c);
            }
            return sb.ToString();
        }

        public static string AutoConvert(string text, out Direction direction)
        {
            direction = Detect(text);
            return Convert(text, direction);
        }
    }
}
