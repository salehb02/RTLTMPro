using UnityEngine;

namespace RTLTMPro
{
    /// <summary>
    ///     Joins right-to-left letters without adding, removing or reordering characters, for text that TMP itself lays
    ///     out from the right (<c>isRightToLeftText</c>). Every shown character stays at the index of the typed one,
    ///     which is what an input field needs. Left-to-right words and numbers are reversed in place, so they still read
    ///     from the left.
    /// </summary>
    public class RTLInputShaper
    {
        private readonly FastStringBuilder letters = new FastStringBuilder(64);
        private readonly FastStringBuilder shaped = new FastStringBuilder(64);
        private readonly FastStringBuilder shown = new FastStringBuilder(64);
        private int[] mirror = new int[64];

        /// <summary>
        ///     Number of characters (code points) <see cref="PlaceOf"/> is valid for. 0 when the text has rich text tags.
        /// </summary>
        public int MappedLength { get; private set; }

        /// <summary>
        ///     Index of the place where the character is shown: another one inside a left-to-right run, itself elsewhere.
        /// </summary>
        public int PlaceOf(int index)
        {
            return mirror[index];
        }

        public void Clear()
        {
            MappedLength = 0;
        }

        /// <param name="text">Text as typed</param>
        /// <param name="aramaicScript"></param>
        /// <param name="farsiNumbers">Show English digits that are not part of a Latin word as Persian ones</param>
        /// <param name="keepTags">Leave text with rich text tags in place, only joining its letters</param>
        /// <param name="zeroWidth">Character without a width, shown for everything that must not be seen</param>
        public string Shape(string text, AramaicScript aramaicScript, bool farsiNumbers, bool keepTags, int zeroWidth = 0x200B)
        {
            MappedLength = 0;
            shown.SetValue(text);
            int length = shown.Length;
            // Shape without the marks between letters, so that letters on both sides of a mark still join.
            letters.Clear();
            for (int i = 0; i < length; i++)
            {
                if (!IsMark(shown.Get(i)))
                    letters.Append(shown.Get(i));
            }
            GlyphFixer.Fix(letters, shaped, true, aramaicScript, false);

            // Nothing may be removed, so what must not be seen (marks, ZWNJ, the alef drawn by a lam-alef) gets no width.
            if (mirror.Length < length)
                System.Array.Resize(ref mirror, Mathf.NextPowerOfTwo(length));
            for (int i = 0, letter = 0; i < length; i++)
            {
                mirror[i] = i;
                int c = IsMark(shown.Get(i)) ? 0xFFFF : shaped.Get(letter++);
                bool last = i == length - 1; // the zero-width space the input field adds for its caret
                shown.Set(i, c == 0xFFFF || (!last && IsInvisible(c)) ? zeroWidth : c);
            }

            // Real tags (rich text, input method underline) must reach TMP unchanged.
            int open = text.IndexOf('<');
            if (keepTags && open >= 0 && text.IndexOf('>', open) > 0)
                return shown.ToString();

            for (int i = 0; i < length;)
            {
                int c = shown.Get(i);
                if (!IsLeftToRight(c))
                {
                    shown.Set(i, Mirrored(c));
                    i++;
                    continue;
                }
                int end = FindRunEnd(i, length, out bool hasLetter);
                for (int k = i; k <= end; k++)
                {
                    mirror[k] = i + end - k;
                    int digit = shown.Get(k);
                    if (farsiNumbers && !hasLetter && digit >= '0' && digit <= '9')
                        shown.Set(k, digit - '0' + (int)FarsiNumbers.Zero);
                }
                shown.Reverse(i, end - i + 1);
                i = end + 1;
            }
            MappedLength = length;
            return shown.ToString();
        }

        // A run is Latin words with the spaces and signs between them, or one number ("1,250", "2.5").
        private int FindRunEnd(int start, int length, out bool hasLetter)
        {
            int end = start;
            hasLetter = !IsDigit(shown.Get(start));
            for (int i = start + 1; i < length; i++)
            {
                int c = shown.Get(i);
                if (IsLeftToRight(c))
                {
                    if (i > end + 1 && !hasLetter && !(i == end + 2 && IsDigit(c) && IsNumberSign(shown.Get(i - 1))))
                        break;
                    hasLetter |= !IsDigit(c);
                    end = i;
                }
                else if (c == '\n' || c == '\r' || c > 0xFFFF || (c < 0x10000 && TextUtils.IsRTLCharacter((char)c)) || IsInvisible(c))
                    break;
            }
            return end;
        }

        private static bool IsMark(int c) => (c >= 0x064B && c <= 0x065F) || c == 0x0670;

        internal static bool IsInvisible(int c) => (c >= 0x200B && c <= 0x200F) || c == 0x061C || c == 0x2060 || c == 0xFEFF;

        private static bool IsDigit(int c) => (c >= '0' && c <= '9') || (c >= 0x0660 && c <= 0x0669) || (c >= 0x06F0 && c <= 0x06F9);

        private static bool IsNumberSign(int c) => c == '.' || c == ',' || c == ':' || c == '/' || c == 0x066B || c == 0x066C;

        internal static bool IsLeftToRight(int c) => IsDigit(c) || (c < 0x10000 && char.IsLetter((char)c) && !TextUtils.IsRTLCharacter((char)c));

        private static int Mirrored(int c)
        {
            switch (c)
            {
                case '(': return ')';
                case ')': return '(';
                case '[': return ']';
                case ']': return '[';
                case '{': return '}';
                case '}': return '{';
                case '«': return '»';
                case '»': return '«';
                default: return c;
            }
        }
    }
}
