namespace QueryLab.Core.Tests;

public sealed class MarkerSectionTests
{
    private const string Document = "# Title\n\nIntro.\n\n## Medición\n\n<!-- measured:start -->\nold text\nmore old text\n<!-- measured:end -->\n\nAfter.\n";

    [Fact]
    public void Replace_PutsTheContentOnItsOwnLinesBetweenTheMarkers()
    {
        var result = MarkerSection.Replace(Document, "measured", "| a | b |\n|---|---|");

        Assert.Equal("# Title\n\nIntro.\n\n## Medición\n\n<!-- measured:start -->\n| a | b |\n|---|---|\n<!-- measured:end -->\n\nAfter.\n", result);
    }

    [Fact]
    public void Replace_ContentWithSurroundingLineBreaks_DoesNotAddBlankLines()
    {
        var result = MarkerSection.Replace(Document, "measured", "\nnew\n\n");

        Assert.Contains("<!-- measured:start -->\nnew\n<!-- measured:end -->", result);
    }

    [Fact]
    public void Replace_Twice_GivesTheSameText()
    {
        var once = MarkerSection.Replace(Document, "measured", "new");

        Assert.Equal(once, MarkerSection.Replace(once, "measured", "new"));
    }

    [Fact]
    public void Replace_EmptyMarkers_AreFilled()
    {
        var empty = "x\n<!-- results:start -->\n<!-- results:end -->\ny\n";

        Assert.Equal("x\n<!-- results:start -->\ntable\n<!-- results:end -->\ny\n", MarkerSection.Replace(empty, "results", "table"));
    }

    [Fact]
    public void Replace_EmptyContent_LeavesTheMarkersTogether()
    {
        Assert.Equal("x\n<!-- a:start -->\n<!-- a:end -->\ny\n", MarkerSection.Replace("x\n<!-- a:start -->\nold\n<!-- a:end -->\ny\n", "a", string.Empty));
    }

    [Fact]
    public void Replace_OnlyTouchesTheNamedSection()
    {
        var text = "<!-- a:start -->\none\n<!-- a:end -->\n<!-- b:start -->\ntwo\n<!-- b:end -->\n";

        var result = MarkerSection.Replace(text, "b", "TWO");

        Assert.Equal("<!-- a:start -->\none\n<!-- a:end -->\n<!-- b:start -->\nTWO\n<!-- b:end -->\n", result);
    }

    [Fact]
    public void Replace_ContentThatLooksLikeAMarker_IsKeptAsIs()
    {
        var result = MarkerSection.Replace(Document, "measured", "a $1 and {0}");

        Assert.Contains("a $1 and {0}", result);
    }

    [Theory]
    [InlineData("no markers here", "measured:start")]
    [InlineData("<!-- measured:start -->\nonly start\n", "measured:end")]
    [InlineData("only end\n<!-- measured:end -->\n", "measured:start")]
    public void Replace_MissingMarker_SaysWhichOne(string text, string missing)
    {
        var exception = Assert.Throws<InvalidOperationException>(() => MarkerSection.Replace(text, "measured", "x"));

        Assert.Contains(missing, exception.Message);
        Assert.Contains("missing", exception.Message);
    }

    [Theory]
    [InlineData("<!-- measured:start -->\n<!-- measured:start -->\n<!-- measured:end -->\n", "measured:start")]
    [InlineData("<!-- measured:start -->\n<!-- measured:end -->\n<!-- measured:end -->\n", "measured:end")]
    public void Replace_RepeatedMarker_SaysWhichOne(string text, string repeated)
    {
        var exception = Assert.Throws<InvalidOperationException>(() => MarkerSection.Replace(text, "measured", "x"));

        Assert.Contains(repeated, exception.Message);
        Assert.Contains("more than once", exception.Message);
    }

    [Fact]
    public void Replace_EndBeforeStart_Throws()
    {
        var exception = Assert.Throws<InvalidOperationException>(
            () => MarkerSection.Replace("<!-- measured:end -->\n<!-- measured:start -->\n", "measured", "x"));

        Assert.Contains("before", exception.Message);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void Replace_BlankName_Throws(string name)
    {
        Assert.Throws<ArgumentException>(() => MarkerSection.Replace(Document, name, "x"));
    }
}
