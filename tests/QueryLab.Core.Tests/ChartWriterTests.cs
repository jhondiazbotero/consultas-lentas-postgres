using System.Globalization;
using System.Xml.Linq;

namespace QueryLab.Core.Tests;

public sealed class ChartWriterTests
{
    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";

    private static LabReport TwoCases() => TestReports.Report(TestReports.Good(), TestReports.NoFix());

    private static XElement Root(LabReport report) => XDocument.Parse(ChartWriter.ToSvg(report)).Root!;

    private static double Number(XElement element, string attribute) => double.Parse(element.Attribute(attribute)!.Value, CultureInfo.InvariantCulture);

    private static List<XElement> Bars(XElement root, string color)
        => root.Descendants(Svg + "rect").Where(rect => (string?)rect.Attribute("fill") == color && (string?)rect.Attribute("height") == "15").ToList();

    private static CaseResult WithMedians(double slow, double fast) => TestReports.Good() with
    {
        Slow = TestReports.Measurement(slow, 1, 0),
        Fast = TestReports.Measurement(fast, 1, 0),
    };

    [Fact]
    public void ToSvg_FixedReport_MatchesTheGoldenFile()
    {
        var golden = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "TestData", "chart-golden.svg")).ReplaceLineEndings("\n");

        Assert.Equal(golden, ChartWriter.ToSvg(TwoCases()));
    }

    [Fact]
    public void ToSvg_IsValidXmlWithTheSvgNamespaceAndWidth900()
    {
        var root = Root(TwoCases());

        Assert.Equal(Svg + "svg", root.Name);
        Assert.Equal("900", (string?)root.Attribute("width"));
        Assert.Equal("img", (string?)root.Attribute("role"));
    }

    [Fact]
    public void ToSvg_HasASpanishTitleAndDescription()
    {
        var root = Root(TwoCases());

        Assert.Equal("Mediana de tiempo por consulta (escala logarítmica)", root.Element(Svg + "title")!.Value);
        var description = root.Element(Svg + "desc")!.Value;
        Assert.Contains("2 casos", description);
        Assert.Contains("lenta", description);
        Assert.Contains("rápida", description);
        Assert.Contains("2026-11-26", description);
    }

    [Fact]
    public void ToSvg_IsSelfContainedAndUsesTheSystemFont()
    {
        var svg = ChartWriter.ToSvg(TwoCases());

        Assert.Contains("font-family=\"system-ui, sans-serif\"", svg);
        Assert.DoesNotContain("@import", svg);
        Assert.DoesNotContain("url(", svg);
        Assert.DoesNotContain("<image", svg);
        Assert.DoesNotContain("<script", svg);
        Assert.DoesNotContain("href", svg);
        Assert.Equal(1, svg.Split("http").Length - 1);
    }

    [Fact]
    public void ToSvg_HasOneGreyAndOneGreenBarPerCaseAndTheLegend()
    {
        var root = Root(TwoCases());
        var texts = root.Descendants(Svg + "text").Select(text => text.Value).ToList();

        Assert.Equal(2, Bars(root, "#9aa0a6").Count);
        Assert.Equal(2, Bars(root, "#1e8e3e").Count);
        Assert.Contains("Lenta", texts);
        Assert.Contains("Rápida", texts);
        Assert.Contains("Mediana de tiempo por consulta (escala logarítmica)", texts);
    }

    [Fact]
    public void ToSvg_LabelsEachCaseAndEachBar()
    {
        var texts = Root(TestReports.Report(TestReports.Good(), TestReports.NoFix(), TestReports.TwoIndexes()))
            .Descendants(Svg + "text").Select(text => text.Value).ToList();

        Assert.Contains("01 · Llave foránea sin índice", texts);
        Assert.Contains("05 · Paginación profunda con OFFSET", texts);
        Assert.Contains("12.50 ms", texts);
        Assert.Contains("0.050 ms", texts);
        Assert.Contains("393.34 ms", texts);
        Assert.Contains("1,462.49 ms", texts);
    }

    [Fact]
    public void ToSvg_MarksTheAxisAtEveryPowerOfTen()
    {
        var texts = Root(TwoCases()).Descendants(Svg + "text").Select(text => text.Value).ToList();

        foreach (var mark in new[] { "0.01 ms", "0.1 ms", "1 ms", "10 ms", "100 ms", "1000 ms" })
        {
            Assert.Contains(mark, texts);
        }
    }

    [Fact]
    public void ToSvg_TheScaleIsLogarithmic_TenTimesMoreIsAFifthOfTheAxisWider()
    {
        var root = Root(TestReports.Report(WithMedians(slow: 100, fast: 10)));

        var slow = Number(Bars(root, "#9aa0a6").Single(), "width");
        var fast = Number(Bars(root, "#1e8e3e").Single(), "width");

        Assert.Equal(450.0 / 5, slow - fast, precision: 1);
        Assert.Equal(4 * 450.0 / 5, slow, precision: 1);
    }

    [Fact]
    public void ToSvg_ValuesOutsideTheAxis_AreKeptInsideIt()
    {
        var root = Root(TestReports.Report(WithMedians(slow: 5000, fast: 0)));

        Assert.Equal(450.0, Number(Bars(root, "#9aa0a6").Single(), "width"), precision: 1);
        Assert.Equal(1.0, Number(Bars(root, "#1e8e3e").Single(), "width"), precision: 1);
    }

    [Fact]
    public void ToSvg_TitlesWithSpecialCharacters_StayValidXml()
    {
        var odd = TestReports.Good() with { Title = "A & B <c> \"d\" 'e'" };

        var texts = Root(TestReports.Report(odd)).Descendants(Svg + "text").Select(text => text.Value).ToList();

        Assert.Contains("01 · A & B <c> \"d\" 'e'", texts);
    }

    [Fact]
    public void ToSvg_VeryLongTitle_IsCutWithAnEllipsisSoItFitsTheLabelColumn()
    {
        var long_ = TestReports.Good() with { Title = new string('x', 80) };

        var label = Root(TestReports.Report(long_)).Descendants(Svg + "text").Select(text => text.Value).Single(text => text.StartsWith("01 · x", StringComparison.Ordinal));

        Assert.EndsWith("…", label);
        Assert.True(label.Length <= 48, label);
    }

    [Fact]
    public void ToSvg_NoCases_IsStillValidXml()
    {
        var root = Root(TestReports.Report());

        Assert.Empty(Bars(root, "#9aa0a6"));
        Assert.NotNull(root.Element(Svg + "title"));
    }

    [Fact]
    public void ToSvg_SameReport_GivesTheSameFileEndingInALineFeed()
    {
        var first = ChartWriter.ToSvg(TwoCases());

        Assert.Equal(first, ChartWriter.ToSvg(TwoCases()));
        Assert.EndsWith("</svg>\n", first);
        Assert.DoesNotContain("\r", first);
    }
}
