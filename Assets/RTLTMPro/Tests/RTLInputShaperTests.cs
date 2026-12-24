using NUnit.Framework;

namespace RTLTMPro.Tests
{
    public class RTLInputShaperTests
    {
        private const string End = "\u200B"; // added by TMP_InputField for its caret

        private static string Shape(string text, bool farsiNumbers = true)
        {
            return new RTLInputShaper().Shape(text, AramaicScript.Persian, farsiNumbers, true);
        }

        [TestCase("سلام")]
        [TestCase("می\u200Cخواهم")]
        [TestCase("مُحَمَّد")]
        [TestCase("سطح 12 (Player One)")]
        [TestCase("لا لا\nلا")]
        [TestCase("خوب 😀 است")]
        public void Shape_KeepsTheNumberOfCharacters(string text)
        {
            Assert.AreEqual(text.Length + 1, Shape(text + End).Length);
        }

        [Test]
        public void Shape_JoinsLettersInTypingOrder()
        {
            Assert.AreEqual("\uFECB\uFEE0\uFBFD" + End, Shape("علی" + End));
        }

        [Test]
        public void Shape_DrawsLamAlefAsOneGlyph_AndKeepsItsSecondCharacter()
        {
            Assert.AreEqual("\uFEB3\uFEFC\u200B\uFEE1" + End, Shape("سلام" + End));
        }

        [Test]
        public void Shape_JoinsLettersAcrossMarks()
        {
            Assert.AreEqual("\uFEE3\u200B\uFEA2" + End, Shape("مُح" + End));
        }

        [Test]
        public void Shape_ReversesLatinWordsInPlace_AndMapsThem()
        {
            var shaper = new RTLInputShaper();
            string shown = shaper.Shape("ا abc" + End, AramaicScript.Persian, true, true);

            Assert.AreEqual("\uFE8D cba" + End, shown);
            Assert.AreEqual(6, shaper.MappedLength);
            Assert.AreEqual(0, shaper.PlaceOf(0));
            Assert.AreEqual(4, shaper.PlaceOf(2));
            Assert.AreEqual(3, shaper.PlaceOf(3));
            Assert.AreEqual(2, shaper.PlaceOf(4));
        }

        [Test]
        public void Shape_ShowsPersianDigits_OnlyOutsideLatinWords()
        {
            Assert.AreEqual("\uFE8D ۲۱ 1a" + End, Shape("ا 12 a1" + End));
            Assert.AreEqual("\uFE8D 21" + End, Shape("ا 12" + End, false));
        }

        [Test]
        public void Shape_KeepsSeparateNumbersApart_ButNotTheirSigns()
        {
            Assert.AreEqual("\uFE8D ۲۱ ۴۳" + End, Shape("ا 12 34" + End));
            Assert.AreEqual("\uFE8D ۰۵۲,۱" + End, Shape("ا 1,250" + End));
        }

        [Test]
        public void Shape_MirrorsBrackets()
        {
            Assert.AreEqual("\uFE8D )ab(" + End, Shape("ا (ba)" + End));
        }

        [Test]
        public void Shape_LeavesTagsInPlace()
        {
            Assert.AreEqual("\uFE8D <u>ab</u>" + End, Shape("ا <u>ab</u>" + End));
        }
    }
}
