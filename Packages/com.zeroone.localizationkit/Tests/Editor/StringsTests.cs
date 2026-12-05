using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore;

namespace ZeroOne.LocalizationKit.Tests
{
    public class CommandLineTests
    {
        [TestCase(new[] { "Game.exe", "--lang=ar" }, "ar")]
        [TestCase(new[] { "Game.exe", "-lang=ar" }, "ar")]
        [TestCase(new[] { "Game.exe", "--LANG=\"ar\"" }, "ar")]
        [TestCase(new[] { "Game.exe", "--language=ar" }, "")]
        [TestCase(new[] { "Game.exe", "lang=ar" }, "")]
        [TestCase(new[] { "Game.exe", "---lang=ar" }, "")]
        [TestCase(new[] { "Game.exe" }, "")]
        public void Get_ReadsOnlyTheExactKey(string[] args, string expected) =>
            Assert.That(CommandLine.Get(args, "lang"), Is.EqualTo(expected));

        [TestCase("ar", "ar")]
        [TestCase("AR", "ar")]
        [TestCase("ar-SA", "ar")]
        [TestCase("arabic", "ar")]
        [TestCase("en", "en")]
        [TestCase("fr", "en")]
        [TestCase("", "en")]
        [TestCase(null, "en")]
        [TestCase("are", "en")]
        public void Normalize_OnlyArabicCodesAreArabic(string code, string expected) =>
            Assert.That(GameLanguage.Normalize(code), Is.EqualTo(expected));
    }

    public class SheetTests
    {
        [Test]
        public void Csv_QuotesCommasLineBreaksAndBom()
        {
            var rows = CsvReader.Parse("﻿a,\"b, c\",\"line1\r\nline2\",\"say \"\"hi\"\"\"\r\n\r\nx,y\n");
            Assert.That(rows.Count, Is.EqualTo(2));
            Assert.That(rows[0], Is.EqualTo(new[] { "a", "b, c", "line1\nline2", "say \"hi\"" }));
            Assert.That(rows[1], Is.EqualTo(new[] { "x", "y" }));
        }

        [Test]
        public void Table_FindsColumnsByHeader_InAnyOrder()
        {
            StringTable table = StringTable.Parse("Arabic,Context,textID,English\nالعب,Menu,menu_play,PLAY\n");
            Assert.That(table.HasHeader, Is.True);
            Assert.That(table.TryGet("menu_play", out StringTable.Row row), Is.True);
            Assert.That(row.English, Is.EqualTo("PLAY"));
            Assert.That(row.Arabic, Is.EqualTo("العب"));
            Assert.That(row.Context, Is.EqualTo("Menu"));
            Assert.That(row.Number, Is.EqualTo(2));
        }

        [Test]
        public void Table_ErrorCellsAreEmptyAndFlagged()
        {
            StringTable table = StringTable.Parse("textID,English,Arabic\nchips,+ 60 CHIPS,#NAME?\n");
            table.TryGet("chips", out StringTable.Row row);
            Assert.That(row.Arabic, Is.Empty);
            Assert.That(row.ArabicWasErrorCell, Is.True);
            Assert.That(row.EnglishWasErrorCell, Is.False);
        }

        [Test]
        public void Table_DuplicateKey_FirstWins_BothListed()
        {
            StringTable table = StringTable.Parse("textID,English,Arabic\nk,One,\nk,Two,\n");
            table.TryGet("k", out StringTable.Row row);
            Assert.That(row.English, Is.EqualTo("One"));
            Assert.That(table.Rows.Count, Is.EqualTo(2));
            Assert.That(table.Count, Is.EqualTo(1));
        }
    }

    public class LocTests
    {
        private const string Sheet =
            "textID,English,Arabic,Status,Context,Notes\n" +
            "menu_play,PLAY,العب,approved,,\n" +
            "results_score,Score: {0},النتيجة: {0},approved,,\n" +
            "untranslated,Only English,,new,,\n" +
            "brand,WRO 2026 {0},WRO 2026 {0},approved,,\n";

        [SetUp]
        public void SetUp()
        {
            Loc.Load(Sheet);
            GameLanguage.Set(false);
        }

        [TearDown]
        public void TearDown() => GameLanguage.Set(false);

        [Test]
        public void Get_EnglishThenArabic()
        {
            Assert.That(Loc.Get("menu_play"), Is.EqualTo("PLAY"));
            GameLanguage.Set(true);
            Assert.That(Loc.Get("menu_play"), Is.EqualTo("العب"));
        }

        [Test]
        public void Get_EmptyArabic_FallsBackToEnglish()
        {
            GameLanguage.Set(true);
            Assert.That(Loc.Get("untranslated"), Is.EqualTo("Only English"));
        }

        [Test]
        public void Get_UnknownKey_ShowsTheKey()
        {
            UnityEngine.TestTools.LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("Unknown key 'nope'"));
            Assert.That(Loc.Get("nope"), Is.EqualTo("nope"));
        }

        [Test]
        public void Format_InvariantInEnglish_ArabicDigitsInArabic()
        {
            Assert.That(Loc.Format("results_score", 1234.5), Is.EqualTo("Score: 1234.5"));
            GameLanguage.Set(true);
            Assert.That(Loc.Format("results_score", 1234.5), Is.EqualTo("النتيجة: ١٢٣٤٫٥"));
        }

        [Test]
        public void Format_DigitsWrittenInTheText_StayWestern()
        {
            GameLanguage.Set(true);
            Assert.That(Loc.Format("brand", 3), Is.EqualTo("WRO 2026 ٣"));
        }

        [Test]
        public void Format_KeepsFormatSpecifiers()
        {
            GameLanguage.Set(true);
            Assert.That(Loc.FormatText("{0:N0}", 12000), Is.EqualTo("١٢٬٠٠٠"));
            Assert.That(Loc.FormatText("{0:0.00}%", 5), Is.EqualTo("٥٫٠٠%"));
        }

        [Test]
        public void Format_NonNumbersUnchanged()
        {
            GameLanguage.Set(true);
            Assert.That(Loc.FormatText("{0}", "EV3"), Is.EqualTo("EV3"));
        }
    }

    public class ArabicNumbersTests
    {
        [TestCase("0123456789", "٠١٢٣٤٥٦٧٨٩")]
        [TestCase("30.99", "٣٠٫٩٩")]
        [TestCase("1,200", "١٬٢٠٠")]
        [TestCase("50%", "٥٠٪")]
        [TestCase("v.", "v.")]
        [TestCase("", "")]
        public void ToArabicDigits(string western, string arabic) =>
            Assert.That(ArabicNumbers.ToArabicDigits(western), Is.EqualTo(arabic));
    }

    public class ServerTextTests
    {
        [TestCase("Hello", "مرحبا", true, "مرحبا")]
        [TestCase("Hello", "مرحبا", false, "Hello")]
        [TestCase("Hello", "", true, "Hello")]
        [TestCase("Hello", "  ", true, "Hello")]
        [TestCase("Hello", null, true, "Hello")]
        public void Pick(string english, string arabic, bool arabicLanguage, string expected) =>
            Assert.That(ServerText.Pick(english, arabic, arabicLanguage), Is.EqualTo(expected));
    }

    public class ArabicTextTests
    {
        private GameObject _go;

        [TearDown]
        public void TearDown()
        {
            if (_go != null) Object.DestroyImmediate(_go);
        }

        private TextMeshProUGUI Label()
        {
            _go = new GameObject("Label", typeof(RectTransform));
            return _go.AddComponent<TextMeshProUGUI>();
        }

        [Test]
        public void Arabic_IsShaped_RightToLeft_KerningOff()
        {
            TextMeshProUGUI label = Label();
            ArabicText.Set(label, "تدريب");
            Assert.That(label.isRightToLeftText, Is.True);
            Assert.That(label.text, Is.Not.EqualTo("تدريب"));
            Assert.That(label.fontFeatures.Contains(OTL_FeatureTag.kern), Is.False);
        }

        [Test]
        public void English_IsUnchanged_LeftToRight_KerningOn()
        {
            TextMeshProUGUI label = Label();
            ArabicText.Set(label, "تدريب");
            ArabicText.Set(label, "Play");
            Assert.That(label.isRightToLeftText, Is.False);
            Assert.That(label.text, Is.EqualTo("Play"));
            Assert.That(label.fontFeatures.Contains(OTL_FeatureTag.kern), Is.True);
        }

        [TestCase("WRO 2026 تحدي", true)]
        [TestCase("١٢٣", false)]
        [TestCase("Score 5", false)]
        [TestCase(null, false)]
        public void HasArabicLetter(string text, bool expected) =>
            Assert.That(ArabicText.HasArabicLetter(text), Is.EqualTo(expected));
    }

    /// <summary>Pins when Arabic art counts as the same shape as the English art (else it keeps its proportions).</summary>
    public class LocalizedImageTests
    {
        private static Sprite SpriteOf(int width, int height) =>
            Sprite.Create(new Texture2D(width, height), new Rect(0, 0, width, height), Vector2.one * 0.5f);

        [Test]
        public void SameCanvas_IsSameShape() => Assert.IsTrue(LocalizedImage.SameProportions(SpriteOf(450, 350), SpriteOf(450, 350)));

        [Test]
        public void SmallerExportOfTheSameShape_IsSameShape() =>
            Assert.IsTrue(LocalizedImage.SameProportions(SpriteOf(450, 350), SpriteOf(385, 299)));

        [Test]
        public void NarrowerArt_IsAnotherShape() =>
            Assert.IsFalse(LocalizedImage.SameProportions(SpriteOf(492, 232), SpriteOf(422, 232)));

        [Test]
        public void MissingSprite_CountsAsSameShape() => Assert.IsTrue(LocalizedImage.SameProportions(null, SpriteOf(10, 10)));
    }
}
