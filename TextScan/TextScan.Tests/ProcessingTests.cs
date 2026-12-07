using System.Linq;
using TextScan.Models;
using TextScan.Services;
using Xunit;

namespace TextScan.Tests
{
    public class EntityExtractorTests
    {
        [Theory]
        [InlineData("UA74 3052 9900 0002 6007 2335 6600 1", true)]
        [InlineData("UA74 3052 9900 0002 6007 2335 6600 7", false)]
        public void Iban_IsCheckedByModulo97(string iban, bool expected)
        {
            Assert.Equal(expected, EntityExtractor.IsValidIban(iban));
        }

        [Theory]
        [InlineData("14360570", true)]
        [InlineData("00032129", true)]
        [InlineData("14360571", false)]
        [InlineData("1436057", false)]
        public void Edrpou_ControlDigitIsChecked(string code, bool expected)
        {
            Assert.Equal(expected, EntityExtractor.IsValidEdrpou(code));
        }

        [Fact]
        public void Extract_FindsDatesAmountsAndPhones()
        {
            var entities = new EntityExtractor().Extract("Дата 31.02.2025 та 29.02.2024, сума 1 200 грн, тел. 067 123 45 67");

            Assert.False(entities.First(e => e.Value == "31.02.2025").IsValid);
            Assert.True(entities.First(e => e.Value == "29.02.2024").IsValid);
            Assert.Equal("1 200 грн", entities.First(e => e.Type == EntityType.Amount).Value);
            Assert.Equal("067 123 45 67", entities.First(e => e.Type == EntityType.Phone).Value);
        }

        [Fact]
        public void Extract_FindsTextualDate()
        {
            var entities = new EntityExtractor().Extract("договір від 3 березня 2025 року");
            Assert.Contains(entities, e => e.Type == EntityType.Date && e.IsValid);
        }
    }

    public class TextPostProcessorTests
    {
        [Fact]
        public void Hyphenation_IsRemoved()
        {
            Assert.Equal("документів", TextPostProcessor.RemoveHyphenation("доку-\nментів"));
        }

        [Theory]
        [InlineData("paхунок", "рахунок")]
        [InlineData("office", "office")]
        public void MixedAlphabet_IsFixedOnlyInCyrillicWords(string input, string expected)
        {
            Assert.Equal(expected, TextPostProcessor.FixMixedAlphabet(input));
        }

        [Theory]
        [InlineData("Ме 147", "№ 147")]
        [InlineData("2О25", "2025")]
        [InlineData("З березня", "3 березня")]
        [InlineData("Зоя", "Зоя")]
        public void DigitConfusions_AreFixedByContext(string input, string expected)
        {
            Assert.Equal(expected, TextPostProcessor.FixDigitConfusions(input));
        }

        [Fact]
        public void Lines_AreJoinedInsideParagraph_ButNotForFormLabels()
        {
            Assert.Equal("Перший рядок другий.\nТретій", TextPostProcessor.JoinBrokenLines("Перший рядок\nдругий.\nТретій"));
            Assert.Equal("Покупець ТОВ\nАдреса: Київ", TextPostProcessor.JoinBrokenLines("Покупець ТОВ\nАдреса: Київ"));
        }

        [Fact]
        public void Spaces_AreNormalized()
        {
            Assert.Equal("Так, звісно.", TextPostProcessor.NormalizeSpaces("Так ,  звісно ."));
        }
    }

    public class OcrParsingTests
    {
        [Fact]
        public void Tsv_RestoresLinesParagraphsAndConfidence()
        {
            const string tsv =
                "level\tpage_num\tblock_num\tpar_num\tline_num\tword_num\tleft\ttop\twidth\theight\tconf\ttext\n" +
                "5\t1\t1\t1\t1\t1\t0\t0\t1\t1\t90\tПривіт\n" +
                "5\t1\t1\t1\t1\t2\t0\t0\t1\t1\t80\tсвіт\n" +
                "5\t1\t1\t1\t2\t1\t0\t0\t1\t1\t70\tдругий\n" +
                "5\t1\t2\t1\t1\t1\t0\t0\t1\t1\t60\tабзац";

            OcrResult result = TesseractOcrEngine.ParseTsv(tsv);

            Assert.Equal("Привіт світ\nдругий\n\nабзац", result.Text);
            Assert.Equal(75.0, result.AverageConfidence);
            Assert.Equal(4, result.Words.Count);
        }

        [Fact]
        public void Otsu_ChoosesThresholdBetweenTwoClasses()
            {
                var gray = new byte[200];   
            for (int i = 0; i < gray.Length; i++) gray[i] = (byte)(i < 120 ? 40 : 210);

            int threshold = ImagePreprocessor.OtsuThreshold(gray);

            Assert.InRange(threshold, 40, 209);
        }
    }
}
