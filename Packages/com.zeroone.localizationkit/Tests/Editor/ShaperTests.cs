using System.Linq;
using NUnit.Framework;


namespace ZeroOne.LocalizationKit.Tests
{
    /// <summary>
    /// Pins how Shaper + the RTLTMPro 4.0.0 core order Arabic text, digits and Latin.
    /// If an RTLTMPro upgrade changes number handling, these fail before players see wrong prices.
    /// Assertions use the VISUAL order: TMP in RTL mode draws the shaped string reversed.
    /// </summary>
    public class ShaperTests
    {
        private Shaper _shaper;

        [SetUp]
        public void SetUp() => _shaper = new Shaper();

        private string Visual(string logical)
        {
            string shaped = _shaper.Shape(logical);
            return Shaper.ContainsArabicLetter(logical) ? new string(shaped.Reverse().ToArray()) : shaped;
        }

        // What TMP shows for each line, with the colour each visible character gets from the tags in stored order:
        // "{#C586C0}from {#4EC9B0}hub". Lines are joined with " / ".
        private string VisualWithColors(string logical)
        {
            string shaped = _shaper.Shape(logical);
            bool rtl = Shaper.ContainsArabicLetter(logical);
            var lines = new System.Collections.Generic.List<string>();
            foreach (string line in shaped.Split('\n'))
            {
                var drawn = new System.Collections.Generic.List<(char c, string color)>();
                var colors = new System.Collections.Generic.Stack<string>();
                for (int i = 0; i < line.Length; i++)
                {
                    int end = line[i] == '<' ? line.IndexOf('>', i) : -1;
                    if (end > 0)
                    {
                        string tag = line.Substring(i, end - i + 1);
                        if (tag.StartsWith("<color=")) colors.Push(tag.Substring(7, tag.Length - 8));
                        else if (tag == "</color>") colors.Pop();
                        i = end;
                        continue;
                    }
                    drawn.Add((line[i], colors.Count > 0 ? colors.Peek() : ""));
                }
                if (rtl) drawn.Reverse();
                var sb = new System.Text.StringBuilder();
                string current = "";
                foreach (var (c, color) in drawn)
                {
                    if (c != ' ' && color != current) { if (color != "") sb.Append('{').Append(color).Append('}'); current = color; }
                    sb.Append(c);
                }
                lines.Add(sb.ToString());
            }
            return string.Join(" / ", lines);
        }

        [Test]
        public void ColoredCodeLine_InArabicText_KeepsWordOrderAndColors() =>
            Assert.That(VisualWithColors("شرح.\n<color=#C586C0>from</color> <color=#4EC9B0>hub</color> <color=#C586C0>import</color> port"),
                Does.EndWith("{#C586C0}from {#4EC9B0}hub {#C586C0}import port"));

        [TestCase(null)]
        [TestCase("")]
        [TestCase("WRO")]
        [TestCase("١٢٣")]
        public void TextWithoutArabicLetters_IsLeftUntouched(string input)
        {
            string shaped = _shaper.Shape(input);
            Assert.That(Shaper.ContainsArabicLetter(input), Is.False);
            Assert.That(shaped, Is.EqualTo(input ?? string.Empty));
        }

        [Test]
        public void TextStartingWithLatin_IsStillShaped()
        {
            Assert.That(Shaper.ContainsArabicLetter("WRO 2025 تحدي"), Is.True);
        }

        [Test]
        public void JoiningLetters_UseContextualForms()
        {
            // تدريب: Teh initial (FE97) ... Beh final (FE90).
            string shaped = _shaper.Shape("تدريب");
            Assert.That(shaped, Does.Contain("ﺗ"));
            Assert.That(shaped, Does.Contain("ﺐ"));
        }

        [Test]
        public void IsolatedForms_AreMappedToBaseLetters()
        {
            // Tajawal has no isolated presentation forms; the base letter is drawn with the same glyph.
            string shaped = _shaper.Shape("السعر ر ا");
            Assert.That(shaped.Any(IsIsolatedForm), Is.False, Hex(shaped));
            Assert.That(shaped, Does.Contain("ا")); // alef
            Assert.That(shaped, Does.Contain("ر")); // reh
        }

        // Isolated forms sit at FE80, FE81, FE83, ... FEF1 (the first slot of each letter's 2- or 4-form group).
        private static bool IsIsolatedForm(char c) => "ﺀﺁﺃﺅﺇﺉﺍﺏﺓﺕﺙﺝﺡﺥﺩﺫﺭﺯﺱﺵﺹﺽﻁﻅﻉﻍﻑﻕﻙﻝﻡﻥﻩﻭﻯﻱ".IndexOf(c) >= 0;

        private static string Hex(string s) => string.Join(" ", s.Select(c => ((int)c).ToString("X4")));

        [Test]
        public void Yeh_UsesArabicForms_NotFarsi()
        {
            // Arabic Yeh presentation forms are FEF1-FEF4; Farsi Yeh would be FBFC-FBFF.
            string shaped = _shaper.Shape("في");
            Assert.That(shaped, Does.Contain("ﻲ"));
            Assert.That(shaped.Any(c => c >= 'ﯼ' && c <= 'ﯿ'), Is.False);
        }

        [TestCase("المرحلة ١٢٣", "١٢٣")]
        [TestCase("السعر ٣٠٫٩٩ ر.س", "٣٠٫٩٩")]
        [TestCase("١٬٢٠٠ عملة", "١٬٢٠٠")]
        [TestCase("١٢,٠٠٠ عملة", "١٢,٠٠٠")]
        [TestCase("السعر ١,٢٣٤,٥٦٧٫٨٩ ر.س", "١,٢٣٤,٥٦٧٫٨٩")]
        [TestCase("١٦ أكتوبر ٢٠٢٦", "٢٠٢٦")]
        [TestCase("من ٢٥/١١/٢٠٢٦", "٢٥/١١/٢٠٢٦")]
        [TestCase("من: ١٦-١٠-٢٠٢٥", "١٦-١٠-٢٠٢٥")]
        [TestCase("٠٤:٢٧ م إلى ٠٣:٢٧ م", "٠٤:٢٧")]
        public void ArabicIndicNumbers_KeepTheirDigitOrder(string input, string number)
        {
            Assert.That(Visual(input), Does.Contain(number));
        }

        [TestCase("WRO 2025 تحدي", "WRO 2025")]
        [TestCase("مرحبا 123", "123")]
        [TestCase("نظام Python", "Python")]
        [TestCase("انضم إلى World Robot Olympiad الآن", "World Robot Olympiad")]
        // Punctuation inside a Latin run used to split it and reverse the parts (LatinRuns).
        [TestCase("نص a, b نص", "a, b")]
        [TestCase("نص port: int نص", "port: int")]
        [TestCase("أدر المحرك.\nmotor.run(port.A, 1000)", "motor.run(port.A, 1000)")]
        [TestCase("أدر المحرك.\nrun_for_degrees(port_num: int, degrees: int) → Awaitable", "run_for_degrees(port_num: int, degrees: int) → Awaitable")]
        public void LatinAndWesternDigits_AreNotConvertedOrReversed(string input, string latin)
        {
            Assert.That(Visual(input), Does.Contain(latin));
        }

        [Test]
        public void DateReadsRightToLeft_DayRightmost()
        {
            string visual = Visual("١٦ أكتوبر ٢٠٢٦");
            Assert.That(visual.IndexOf("٢٠٢٦"), Is.LessThan(visual.IndexOf("١٦")));
        }

        [Test]
        public void RichTextTags_StayParseable()
        {
            string shaped = _shaper.Shape("<b>تدريب</b>");
            Assert.That(shaped, Does.Contain("<b>"));
            Assert.That(shaped, Does.Contain("</b>"));
        }
    }
}
