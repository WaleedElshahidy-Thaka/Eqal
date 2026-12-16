using NUnit.Framework;
using ZeroOne.LocalizationKit.Editor;

namespace ZeroOne.LocalizationKit.Tests
{
    public class SheetCheckTests
    {
        private const string Header = "textID,English,Arabic,Status,Context,Notes\n";

        [Test]
        public void CleanSheet_NoErrors()
        {
            var report = SheetCheck.Check(Header + "menu_play,PLAY,العب,approved,Menu,\nscore,Score: {0},النتيجة: {0},approved,,\n");
            Assert.That(report.Errors, Is.Empty);
            Assert.That(report.MissingArabic, Is.Empty);
            Assert.That(report.Keys, Is.EqualTo(2));
        }

        [Test]
        public void FindsEveryProblem()
        {
            var report = SheetCheck.Check(Header +
                "dup,One,واحد,,,\n" +
                "dup,Two,اثنان,,,\n" +
                "Bad Key,Text,نص,,,\n" +
                "empty_english,,نص,,,\n" +
                "chips,+ 60 CHIPS,#NAME?,,,\n" +
                "score,Score: {0},النتيجة,,,\n" +
                "todo,Later,,,,\n");

            Assert.That(report.Errors, Has.Some.Contains("duplicate key"));
            Assert.That(report.Errors, Has.Some.Contains("lower_snake_case"));
            Assert.That(report.Errors, Has.Some.Contains("empty English"));
            Assert.That(report.Errors, Has.Some.Contains("error cell"));
            Assert.That(report.Errors, Has.Some.Contains("placeholders differ"));
            Assert.That(report.MissingArabic, Is.EqualTo(new[] { "todo" }));
        }

        [Test]
        public void NoHeader_IsAnError() =>
            Assert.That(SheetCheck.Check("menu_play,PLAY,العب\n").Errors, Has.Some.Contains("No header"));

        [Test]
        public void PlaceholderFormats_CountAsTheSamePlaceholder() =>
            Assert.That(SheetCheck.Check(Header + "score,Score: {0:N0},النتيجة: {0},,,\n").Errors, Is.Empty);
    }
}
